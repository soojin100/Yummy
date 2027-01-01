using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace Oisiku
{
    public sealed partial class IngredientCabinet
    {
        // 추가: 서랍에서 고르는 동안은 모델만 옮기고 마지막 재료까지 담아야 재고를 차감한다.
        public bool TryOpen(RiceCakeTable.Row recipe, out string error)
        {
            error = "한 판에 필요한 재료 자리 또는 모델을 확인하세요";
            if (IsPicking || HasTray) return false;

            if (!kitchen) kitchen = FindFirstObjectByType<Oisiku.Boxes.StoreKitchen>();
            if (!playerView) playerView = Camera.main;
            if (!playerView)
            {
                error = "플레이어 카메라가 연결되지 않았습니다";
                Debug.LogError("[IngredientCabinet] playerView가 없어 재료 선택을 열 수 없습니다.");
                return false;
            }
            if (!drawer || !tray || !pickingPanel || !cameraAnchor)
            {
                error = "재료 선택 UI 또는 서랍 참조가 연결되지 않았습니다";
                Debug.LogError("[IngredientCabinet] drawer/tray/pickingPanel/cameraAnchor 중 누락된 참조가 있습니다.");
                return false;
            }

            if (!PrepareMenu(recipe)) return false;
            pendingMenuChanges = 0;
            // 체크리스트는 이름과 재고색을 먼저 갱신한 뒤 숨김 상태를 적용한다.
            // 기존 순서(숨김 -> RefreshChecklist)는 RefreshChecklist가 모든 이름표를
            // 다시 켜서 요리모드 진입 직후 레거시 이름표가 한 프레임 노출되는 원인이었다.
            originalPosition = playerView.transform.position;
            originalRotation = playerView.transform.rotation;
            openFraction = 0f;
            closing = false;
            error = null;
            RefreshChecklist();
            // 레시피 카드와 단계 띠를 유지한다. Ingredient Selection 루트는
            // 월드 재료 이름표만 호스트하고, 과거 중앙 안내·체크리스트는 숨긴다.
            ConfigureHoverLabels();
            if (pickingPanel) pickingPanel.gameObject.SetActive(true);
            return true;
        }

        private bool PrepareMenu(RiceCakeTable.Row recipe)
        {
            if (recipe.GramsPerTray.Count > slots.Length) return false;
            var table = TableManager.Instance.GetTable<RiceIngredientTable>();
            // 일부 프리팹 인스턴스는 모델이 런타임에 연결되어 Awake의 캐시보다
            // 늦게 준비된다. 선택을 열기 직전에 원래 월드 상태를 한 번만
            // 확보해 ESC 복귀가 재료 부모 유무에 의존하지 않게 한다.
            foreach (var candidate in ingredients)
            {
                if (candidate == null || !candidate.model || candidate.hasWorldRestore) continue;
                candidate.shelf ??= candidate.model.parent;
                candidate.restoreWorldPosition = candidate.model.position;
                candidate.restoreWorldRotation = candidate.model.rotation;
                candidate.restoreWorldScale = candidate.model.lossyScale;
                candidate.hasWorldRestore = true;
            }
            foreach (var entry in recipe.GramsPerTray)
            {
                var item = System.Array.Find(ingredients, candidate => candidate.id == entry.Key);
                if (item == null || !item.model) return false;
                item.label = table.GetData(entry.Key).Name;
            }

            pickingRecipe = recipe;
            total = recipe.GramsPerTray.Count;
            return true;
        }

        // 추가: 매장의 Q 순서를 공유하고, 새 메뉴에 쓸 수 있는 재료만 쟁반에 남긴다.
        private void ChangeMenu()
        {
            if (!kitchen) { CloseDrawer(false); return; }
            while (pendingMenuChanges > 0)
            {
                kitchen.Cycle();
                pendingMenuChanges--;
            }

            if (!PrepareMenu(kitchen.Current))
            {
                CloseDrawer(false);
                return;
            }

            for (int i = remaining.Count - 1; i >= 0; i--)
            {
                Ingredient item = remaining[i];
                if (pickingRecipe.GramsPerTray.TryGetValue(item.id, out int grams) &&
                    pantry.GetGrams(item.id) >= grams) continue;

                Place(item, item.shelf, Vector3.zero);
                remaining.RemoveAt(i);
            }

            for (int i = 0; i < remaining.Count; i++)
                remaining[i].trayIndex = i;
            ShowTray();
            RefreshChecklist();
        }

        public void TickPicking(float deltaTime, Vector2 pointer, bool clicked, bool cancel, bool confirm)
        {
            if (cancel && !closing) CloseDrawer(false);
            openFraction = Mathf.MoveTowards(openFraction, closing ? 0f : 1f, deltaTime / travelSeconds);
            float t = Mathf.SmoothStep(0f, 1f, openFraction);
            drawer.localPosition = drawerRest + Vector3.forward * (0.28f * t);
            playerView.transform.SetPositionAndRotation(
                Vector3.Lerp(originalPosition, cameraAnchor.position, t),
                Quaternion.Slerp(originalRotation, cameraAnchor.rotation, t));

            if (closing)
            {
                if (openFraction <= 0f)
                {
                    if (finishOnClose) FinishBatch();
                    finishOnClose = false;
                    playerView.transform.SetPositionAndRotation(originalPosition, originalRotation);
                    pickingRecipe = null;
                }
                return;
            }
            // 이동 애니메이션이 끝나면 그동안 누른 V 횟수만큼 전환한다.
            if (kitchen && Keyboard.current?.vKey.wasPressedThisFrame == true)
                pendingMenuChanges++;

            if (openFraction < 1f) return;
            if (pantry == null) return; // 창고 미연결 시 픽킹 비활성(NRE 방지)

            // 재료 선택은 월드 재료 클릭으로 처리한다. 중앙 안내 패널은 비활성화되어 있다.
            if (!tray.gameObject.activeSelf) tray.gameObject.SetActive(true);
            if (displayedRevision != pantry.Revision) RefreshChecklist();
            PositionCaptions();
            ShowOnlyCaption(PointedIngredient(pointer, true) ?? PointedIngredient(pointer));
            if (movingItem != null)
            {
                MoveIngredient(deltaTime);
                return;
            }
            if (pendingMenuChanges > 0)
            {
                ChangeMenu();
                return;
            }
            if (confirm && remaining.Count == total)
            {
                ConfirmTray();
                return;
            }
            if (!clicked) return;

            var onTray = PointedIngredient(pointer);
            if (onTray != null)
            {
                BeginTransfer(onTray, true);
                return;
            }

            var item = PointedIngredient(pointer, true);
            if (item == null) return;
            if (!pickingRecipe.GramsPerTray.TryGetValue(item.id, out int grams))
            {
                instruction.text = "이번 설기에 필요하지 않은 재료입니다   ·   ESC 취소";
                return;
            }
            if (pantry.GetGrams(item.id) < grams)
            {
                instruction.text = $"{item.label} 필요   ·   ESC 취소";
                return;
            }

            BeginTransfer(item, false);
        }

        // 추가: 빈 자리만 채워서 중간 재료를 빼도 다른 재료가 순간 이동하지 않는다.
        private void BeginTransfer(Ingredient item, bool toShelf)
        {
            movingItem = item;
            returning = toShelf;
            transferTime = 0f;
            transferStart = item.model.position;
            transferScale = item.model.lossyScale;
            transferRotation = item.model.rotation;
            item.model.SetParent(transform, true);
            if (item.caption && item.caption.transform.parent)
                item.caption.transform.parent.gameObject.SetActive(false);
            if (!returning)
            {
                int free = 0;
                while (remaining.Exists(other => other.trayIndex == free)) free++;
                item.trayIndex = free;
            }
            instruction.text = item.label + (returning ? "   ·   돌려놓는 중" : "   ·   담는 중");
        }

        private Vector3 TrayPosition(int index)
        {
            int columns = Mathf.CeilToInt(total / 2f);
            float x = (index % columns - (columns - 1) * 0.5f) * 0.23f;
            return new Vector3(x, 0.02f, index < columns ? 0.115f : -0.115f);
        }

        private void MoveIngredient(float deltaTime)
        {
            transferTime += deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, transferTime / transferSeconds);
            Transform destination = returning ? movingItem.shelf : tray;
            Vector3 local = returning ? Vector3.zero : TrayPosition(movingItem.trayIndex);
            if (destination == null)
            {
                Place(movingItem, null, Vector3.zero);
                if (returning) remaining.Remove(movingItem);
                else remaining.Add(movingItem);
                movingItem = null;
                RefreshChecklist();
                return;
            }
            Vector3 end = destination.TransformPoint(local);
            Vector3 arc = Vector3.up * (0.16f * 4f * t * (1f - t));
            var model = movingItem.model;
            model.SetPositionAndRotation(Vector3.Lerp(transferStart, end, t) + arc,
                Quaternion.Slerp(transferRotation, destination.rotation, t));
            model.localScale = Vector3.Lerp(transferScale, destination.lossyScale, t);
            if (t < 1f) return;

            Place(movingItem, destination, local);
            if (returning) remaining.Remove(movingItem);
            else remaining.Add(movingItem);
            movingItem = null;
            RefreshChecklist();
        }

        private void ConfirmTray()
        {
            if (pantry == null || pickingRecipe == null)
            {
                Debug.LogError("[IngredientCabinet] 재료 선택을 확정할 수 없습니다. Pantry 또는 레시피가 연결되지 않았습니다.", this);
                if (instruction) instruction.text = "재료 데이터 연결 오류 · ESC로 취소하세요";
                return;
            }
            if (!pantry.TryConsumeTray(pickingRecipe, out string shortage))
            {
                FinishBatch();
                ShowTray();
                RefreshChecklist();
                instruction.text = shortage + "   ·   다시 선택하거나 ESC로 취소하세요";
                return;
            }

            mixCount = remaining.FindAll(selected => !selected.topping).Count;
            mixed = setAside = 0;
            CloseDrawer(true);
        }

        private void RefreshChecklist()
        {
            if (pantry == null || pickingRecipe == null)
            {
                if (instruction) instruction.text = "재료 데이터 연결 오류 · ESC로 취소하세요";
                return;
            }
            displayedRevision = pantry.Revision;
            var table = TableManager.Instance != null ? TableManager.Instance.GetTable<RiceIngredientTable>() : null;
            if (table == null)
            {
                Debug.LogError("[IngredientCabinet] RiceIngredientTable이 없어 재료 목록을 갱신할 수 없습니다.", this);
                return;
            }
            foreach (var item in ingredients)
            {
                if (item == null || !item.caption) continue;
                StyleIngredientCaption(item.caption);
                var row = table.GetData(item.id);
                if (row == null)
                {
                    item.caption.text = "재료 정보 없음";
                    item.caption.color = new Color32(255, 119, 119, 255);
                    continue;
                }
                item.caption.text = row.Name;
                bool needed = pickingRecipe.GramsPerTray.TryGetValue(item.id, out int grams);
                bool picked = remaining.Contains(item);
                bool shortOnStock = pantry.GetGrams(item.id) < grams;
                item.caption.color = !needed ? new Color32(188, 201, 194, 255) : shortOnStock
                    ? new Color32(255, 119, 119, 255) : new Color32(255, 227, 160, 255);
                // 재료 선택 중에는 월드 이름표를 일괄 노출하지 않는다.
                // 이름표는 TickPicking의 단일 호버 경로(ShowOnlyCaption)만 켜야
                // 진입 순간의 레거시 플래시와 여러 이름표 동시 노출을 막을 수 있다.
                if (item.caption.transform.parent)
                    item.caption.transform.parent.gameObject.SetActive(!picked && !IsPicking);
            }
            if (checklist) checklist.text = kitchen ? $"{pickingRecipe.Name}   ·   V 메뉴 변경" : pickingRecipe.Name;
            string action = remaining.Count == total ? "E 다음 단계" : "클릭해 담기";
            if (instruction) instruction.text = $"{remaining.Count}/{total}   ·   {action}   ·   ESC";
        }

        // 재료 이름표는 Ingredient Selection 프리팹의 구형 크림색 사각 배경을
        // 그대로 쓰지 않고, 현재 HUD와 같은 검은 반투명 라운드 칩으로 통일한다.
        private static void StyleIngredientCaption(TextMeshProUGUI caption)
        {
            if (!caption || !caption.transform.parent) return;
            var image = caption.transform.parent.GetComponent<Image>();
            if (!image) return;
            var rounded = Oisiku.Boxes.BoxBarUI.RoundedSprite();
            if (rounded)
            {
                image.sprite = rounded;
                image.type = Image.Type.Sliced;
            }
            image.color = new Color(0.045f, 0.05f, 0.06f, 0.90f);
            image.raycastTarget = false;
        }

        private void PositionCaptions()
        {
            foreach (var item in ingredients)
            {
                if (item == null || !item.caption || !item.caption.transform.parent) continue;
                var tag = (RectTransform)item.caption.transform.parent;
                if (!item.model || !item.model.gameObject.activeInHierarchy || !playerView || !pickingPanel) continue;
                Vector3 top = item.shelf.position + transform.up * 0.316f;
                Vector3 screen = playerView.WorldToScreenPoint(top);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(pickingPanel, screen, null, out var point);
                tag.anchoredPosition = point;
                float spacing = pickingPanel.rect.height * 0.143f;
                tag.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(98f, spacing));
            }
        }

        private void ConfigureHoverLabels()
        {
            if (!pickingPanel) return;
            foreach (Transform child in pickingPanel)
            {
                if (child.name == "Selection Guide" || child.name == "Recipe Checklist")
                    child.gameObject.SetActive(false);
            }
            if (checklist) checklist.gameObject.SetActive(false);
            if (instruction) instruction.gameObject.SetActive(false);
            HideAllCaptions();
        }

        private void HideAllCaptions()
        {
            foreach (var item in ingredients)
            {
                var tag = item.caption ? item.caption.transform.parent : null;
                if (tag) tag.gameObject.SetActive(false);
            }
        }

        private void ShowOnlyCaption(Ingredient hovered)
        {
            HideAllCaptions();
            foreach (var item in ingredients)
            {
                var tag = item.caption ? item.caption.transform.parent : null;
                if (tag) tag.gameObject.SetActive(item == hovered && item.model.gameObject.activeInHierarchy);
            }
        }

        private void CloseDrawer(bool keepTray)
        {
            movingItem = null;
            finishOnClose |= !keepTray;
            if (pickingPanel) pickingPanel.gameObject.SetActive(false);
            closing = true;
        }

        public void InterruptPicking()
        {
            if (!IsPicking) return;
            // ESC도 진입과 같은 시간축으로 서랍·카메라를 부드럽게 닫는다.
            // 실제 재료 정리는 카메라가 원위치에 도착한 뒤 수행한다.
            if (!closing) CloseDrawer(false);
        }

        // 프리팹의 렌더러 범위만 검사해 작업대나 플레이어의 충돌 레이어에 영향을 주지 않는다.
        private Ingredient PointedIngredient(Vector2 screenPosition, bool fromShelf = false)
        {
            Ray ray = playerView.ScreenPointToRay(screenPosition);
            float nearest = float.MaxValue;
            Ingredient result = null;
            IEnumerable<Ingredient> candidates = fromShelf ? ingredients : remaining;
            foreach (var item in candidates)
            {
                if (item == null || !item.model || item.parts == null) continue;
                if (fromShelf)
                {
                    if (item.model.parent != item.shelf) continue;
                    // 작은 재료는 이름표를 눌러도 선택할 수 있다.
                    var tag = item.caption ? item.caption.transform.parent as RectTransform : null;
                    if (tag && RectTransformUtility.RectangleContainsScreenPoint(tag, screenPosition)) return item;
                }
                if (!item.model.gameObject.activeInHierarchy) continue;
                foreach (var part in item.parts)
                {
                    if (!part) continue;
                    if (!part.bounds.IntersectRay(ray, out float distance) || distance >= nearest) continue;
                    nearest = distance;
                    result = item;
                }
            }
            return result;
        }
    }
}
