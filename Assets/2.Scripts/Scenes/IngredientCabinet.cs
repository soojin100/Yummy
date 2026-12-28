using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace RainbowBridge
{
    // 추가: 씬에 배치된 재료를 서랍장, 운반 쟁반, 다라이 사이에서 옮긴다.
    public sealed class IngredientCabinet : MonoBehaviour
    {
        [System.Serializable]
        private sealed class Ingredient
        {
            public int id;
            public Transform model;
            public bool topping;
            public TextMeshProUGUI caption;

            [System.NonSerialized] public Transform shelf;
            [System.NonSerialized] public Renderer[] parts;
            [System.NonSerialized] public string label;
            [System.NonSerialized] public int trayIndex;
        }

        [Header("재료 서랍장")]
        [SerializeField] private Ingredient[] ingredients;
        [SerializeField] private Transform drawer;
        [SerializeField] private Transform tray;
        [SerializeField] private Camera playerView;
        [Header("서랍장 재료 선택")]
        [SerializeField] private Oisiku.Boxes.StoreKitchen kitchen;
        private int pendingMenuChanges;
        [SerializeField] private Transform cameraAnchor;
        [SerializeField] private RectTransform pickingPanel;
        [SerializeField] private GameObject storeHud;
        [SerializeField] private TextMeshProUGUI checklist;
        [SerializeField] private TextMeshProUGUI instruction;
        [SerializeField, Min(0.1f)] private float travelSeconds = 0.45f;
        [Header("다라이")]
        [SerializeField] private Transform[] slots;
        [SerializeField] private Transform bowl;
        [SerializeField] private Transform flour;
        [SerializeField] private GameObject swirl;
        [SerializeField] private GameObject spatula;
        [SerializeField] private Transform portion;
        [SerializeField] private Transform toppingShelf;
        [SerializeField, Min(0.2f)] private float pourSeconds = 0.85f;

        private readonly List<Ingredient> remaining = new();
        private Ingredient pouring;
        private Vector3 start;
        private Vector3 drawerRest;
        private Vector3 flourScale;
        private float elapsed;
        private RiceCakeTable.Row pickingRecipe;
        private Vector3 originalPosition;
        private Quaternion originalRotation;
        [SerializeField, Min(0.1f)] private float transferSeconds = 0.48f;
        private Ingredient movingItem;
        private bool returning;
        private float transferTime;
        private Vector3 transferStart;
        private Vector3 transferScale;
        private Quaternion transferRotation;
        private float openFraction;
        private bool closing;
        private int displayedRevision;
        public bool IsPicking => pickingRecipe != null;
        private int total;
        private int mixed;
        private int mixCount;
        private int setAside;
        private RicePantry pantry;
        private int shelfRevision = -1;

        public void ConnectPantry(RicePantry stock) => pantry = stock;
        public void EmptyBowl() => SetBowlReady(false);

        // 추가: 꺼내 놓은 분량은 남은 재고와 무관하게 작업대에 계속 표시한다.
        private void LateUpdate()
        {
            if (pantry == null || pantry.Revision == shelfRevision) return;
            shelfRevision = pantry.Revision;
            foreach (var item in ingredients)
            {
                if (item.model.parent == item.shelf)
                    item.model.gameObject.SetActive(pantry.GetGrams(item.id) > 0);
            }
        }

        // 추가: 서랍 안에서 고르는 중인 재료는 Enter로 확정하기 전까지 조리 시작으로 보지 않는다.
        public bool HasTray => remaining.Count > 0 && (!IsPicking || closing);
        public string Progress => $"재료   {total - remaining.Count} / {total}";

        private void Awake()
        {
            pickingPanel.gameObject.SetActive(false);
            if (checklist) checklist.text = "";       // 씬 저작 그람 placeholder 제거
            if (instruction) instruction.text = "";
            drawerRest = drawer.localPosition;
            flourScale = flour.localScale;
            foreach (var item in ingredients)
            {
                item.shelf = item.model.parent;
                item.parts = item.model.GetComponentsInChildren<Renderer>(true);
            }
            HideTray();
            SetBowlReady(false);
        }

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
            // 이동 애니메이션이 끝나면 그동안 누른 Q 횟수만큼 전환한다.
            if (kitchen && Keyboard.current?.qKey.wasPressedThisFrame == true)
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
            checklist.text = kitchen ? $"{pickingRecipe.Name}   ·   Q 메뉴 변경" : pickingRecipe.Name;
            string action = remaining.Count == total ? "Enter 출발" : "클릭해 담기";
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
            pickingPanel.gameObject.SetActive(false);
            closing = true;
        }

        public void InterruptPicking()
        {
            if (!IsPicking) return;
            if (!closing) CloseDrawer(false);
            storeHud.SetActive(true);
            drawer.localPosition = drawerRest;
            playerView.transform.SetPositionAndRotation(originalPosition, originalRotation);
            pickingRecipe = null;
        }

        public void ShowTray()
        {
            tray.gameObject.SetActive(true);
            foreach (var item in remaining)
                Place(item, tray, TrayPosition(item.trayIndex));
        }

        public void HideTray() => tray.gameObject.SetActive(false);

        private void Place(Ingredient item, Transform parent, Vector3 position)
        {
            item.model.SetParent(parent, false);
            item.model.gameObject.SetActive(parent != item.shelf || pantry.GetGrams(item.id) > 0);
            item.model.SetLocalPositionAndRotation(position, Quaternion.identity);
            item.model.localScale = Vector3.one;
        }

        // 추가: 출발 때 이미 차감한 한 판에서 현재 반죽 몫만 계량한다.
        public void MeasureDough(RiceCakeTable.Row recipe, int index)
        {
            var table = TableManager.Instance.GetTable<RiceIngredientTable>();
            remaining.Clear();
            foreach (var entry in recipe.GramsPerTray)
            {
                int grams = recipe.GramsForDough(entry.Key, index);
                if (grams == 0) continue;
                var item = System.Array.Find(ingredients, candidate => candidate.id == entry.Key);
                item.label = table.GetData(item.id).Name;
                remaining.Add(item);
            }
            total = mixCount = remaining.Count;
            mixed = 0;
        }

        // 추가: 한 판분에서 미리 덜어 둔 팥과 설탕은 가스레인지에서만 사용한다.
        public Transform TakeFilling(int id)
        {
            var item = remaining.Find(candidate => candidate.id == id);
            remaining.Remove(item);
            total--;
            mixCount--;
            return item.model;
        }

        public void ArrangeAtBasin()
        {
            for (int i = 0; i < remaining.Count; i++)
                Place(remaining[i], slots[i], Vector3.zero);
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

        public bool TickPour(float deltaTime, Vector2 pointer, bool clicked, out string hint)
        {
            if (pouring == null)
            {
                var target = PointedIngredient(pointer);
                hint = target == null ? "다라이 양옆의 재료를 하나씩 클릭하세요"
                    : target.label + (target.topping ? "   ·   찜기용으로 따로 두기" : "   ·   다라이에 넣기");
                if (!clicked || target == null) return false;

                pouring = target;
                start = target.model.position;
                elapsed = 0f;
            }

            elapsed += deltaTime;
            float t = Mathf.Clamp01(elapsed / pourSeconds);
            hint = pouring.label + (pouring.topping ? "   ·   토핑 준비 중" : "   ·   넣는 중");
            if (pouring.topping) MoveTopping(t);
            else PourIntoBowl(t);
            if (t < 1f) return false;

            if (pouring.topping)
            {
                Place(pouring, toppingShelf, ToppingPosition());
                setAside++;
            }
            else
            {
                mixed++;
                Place(pouring, pouring.shelf, Vector3.zero);
                portion.gameObject.SetActive(false);
            }

            remaining.Remove(pouring);
            pouring = null;
            if (HasTray) return false;
            SetBowlReady(true);
            return true;
        }

        private Vector3 ToppingPosition() => new Vector3(0f, 0f, (setAside - 1.5f) * 0.24f);

        private void MoveTopping(float t)
        {
            Vector3 end = toppingShelf.TransformPoint(ToppingPosition());
            pouring.model.position = Vector3.Lerp(start, end, t) + Vector3.up * (0.28f * Mathf.Sin(t * Mathf.PI));
        }

        // 포장은 그릇 위에서 기울이고 내용물만 떨어뜨린다.
        private void PourIntoBowl(float t)
        {
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / 0.33f);
            float side = Mathf.Sign(bowl.InverseTransformPoint(start).x);
            Vector3 end = bowl.TransformPoint(new Vector3(side * 0.14f, 0.24f, 0f));
            pouring.model.position = Vector3.Lerp(start, end, lift);
            pouring.model.rotation = bowl.rotation * Quaternion.Euler(0f, 0f, side * 115f * lift);

            float fill = Mathf.InverseLerp(0.33f, 0.7f, t);
            portion.gameObject.SetActive(fill > 0f && fill < 1f);
            float fraction = (mixed + fill) / mixCount;
            flour.gameObject.SetActive(fraction > 0f);
            flour.localScale = flourScale * Mathf.Sqrt(fraction);
        }

        private void SetBowlReady(bool ready)
        {
            flour.localScale = flourScale;
            flour.gameObject.SetActive(ready);
            spatula.SetActive(ready);
            swirl.SetActive(ready);
            portion.gameObject.SetActive(false);
        }

        public void FinishBatch()
        {
            foreach (var item in ingredients) Place(item, item.shelf, Vector3.zero);
            remaining.Clear();
            HideTray();
            SetBowlReady(false);
        }
    }
}
