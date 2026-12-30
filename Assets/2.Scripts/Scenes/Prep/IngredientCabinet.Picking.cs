using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Oisiku
{
    public sealed partial class IngredientCabinet
    {
        // 추가: 서랍에서 고르는 동안은 모델만 옮기고 마지막 재료까지 담아야 재고를 차감한다.
        public bool TryOpen(RiceCakeTable.Row recipe, out string error)
        {
            error = "한 판에 필요한 재료 자리 또는 모델을 확인하세요";
            if (IsPicking || HasTray) return false;

            if (!PrepareMenu(recipe)) return false;
            pendingMenuChanges = 0;
            storeHud.SetActive(false);
            originalPosition = playerView.transform.position;
            originalRotation = playerView.transform.rotation;
            openFraction = 0f;
            closing = false;
            error = null;
            RefreshChecklist();
            return true;
        }

        private bool PrepareMenu(RiceCakeTable.Row recipe)
        {
            if (recipe.GramsPerTray.Count > slots.Length) return false;
            var table = TableManager.Instance.GetTable<RiceIngredientTable>();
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
                    storeHud.SetActive(true);
                    pickingRecipe = null;
                }
                return;
            }
            // 이동 애니메이션이 끝나면 그동안 누른 V 횟수만큼 전환한다.
            if (kitchen && Keyboard.current?.vKey.wasPressedThisFrame == true)
                pendingMenuChanges++;

            if (openFraction < 1f) return;
            if (pantry == null) return; // 창고 미연결 시 픽킹 비활성(NRE 방지)

            if (!pickingPanel.gameObject.activeSelf)
            {
                pickingPanel.gameObject.SetActive(true);
                tray.gameObject.SetActive(true);
            }
            if (displayedRevision != pantry.Revision) RefreshChecklist();
            PositionCaptions();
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
            displayedRevision = pantry.Revision;
            var table = TableManager.Instance.GetTable<RiceIngredientTable>();
            foreach (var item in ingredients)
            {
                item.caption.text = table.GetData(item.id).Name;
                bool needed = pickingRecipe.GramsPerTray.TryGetValue(item.id, out int grams);
                bool picked = remaining.Contains(item);
                bool shortOnStock = pantry.GetGrams(item.id) < grams;
                item.caption.color = !needed ? new Color32(188, 201, 194, 255) : shortOnStock
                    ? new Color32(255, 119, 119, 255) : new Color32(255, 227, 160, 255);
                item.caption.transform.parent.gameObject.SetActive(!picked);
            }
            checklist.text = kitchen ? $"{pickingRecipe.Name}   ·   V 메뉴 변경" : pickingRecipe.Name;
            string action = remaining.Count == total ? "Space 출발" : "클릭해 담기";
            instruction.text = $"{remaining.Count}/{total}   ·   {action}   ·   ESC";
        }

        private void PositionCaptions()
        {
            foreach (var item in ingredients)
            {
                var tag = (RectTransform)item.caption.transform.parent;
                if (!tag.gameObject.activeSelf) continue;
                Vector3 top = item.shelf.position + transform.up * 0.316f;
                Vector3 screen = playerView.WorldToScreenPoint(top);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(pickingPanel, screen, null, out var point);
                tag.anchoredPosition = point;
                float spacing = pickingPanel.rect.height * 0.143f;
                tag.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(98f, spacing));
            }
        }

        private void CloseDrawer(bool keepTray)
        {
            movingItem = null;
            if (!keepTray) FinishBatch();
            if (pickingPanel) pickingPanel.gameObject.SetActive(false);
            closing = true;
        }

        public void InterruptPicking()
        {
            if (!IsPicking) return;
            if (!closing) CloseDrawer(false);
            if (storeHud) storeHud.SetActive(true);
            if (drawer) drawer.localPosition = drawerRest;
            if (playerView) playerView.transform.SetPositionAndRotation(originalPosition, originalRotation);
            openFraction = 0f;
            closing = false;
            pickingRecipe = null;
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
                if (fromShelf)
                {
                    if (item.model.parent != item.shelf) continue;
                    // 작은 재료는 이름표를 눌러도 선택할 수 있다.
                    var tag = (RectTransform)item.caption.transform.parent;
                    if (RectTransformUtility.RectangleContainsScreenPoint(tag, screenPosition)) return item;
                }
                if (!item.model.gameObject.activeInHierarchy) continue;
                foreach (var part in item.parts)
                {
                    if (!part.bounds.IntersectRay(ray, out float distance) || distance >= nearest) continue;
                    nearest = distance;
                    result = item;
                }
            }
            return result;
        }
    }
}
