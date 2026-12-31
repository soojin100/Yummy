using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

namespace Oisiku
{
    // 추가: 씬에 배치된 재료를 서랍장, 운반 쟁반, 다라이 사이에서 옮긴다.
    public sealed partial class IngredientCabinet : MonoBehaviour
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
            [System.NonSerialized] public Vector3 restoreWorldPosition;
            [System.NonSerialized] public Quaternion restoreWorldRotation;
            [System.NonSerialized] public Vector3 restoreWorldScale;
            [System.NonSerialized] public bool hasWorldRestore;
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

        public void HideWorldCaptions()
        {
            HideAllCaptions();
        }
        private bool returning;
        private float transferTime;
        private Vector3 transferStart;
        private Vector3 transferScale;
        private Quaternion transferRotation;
        private float openFraction;
        private bool closing;
        private bool finishOnClose;
        private int displayedRevision;
        public bool IsPicking => pickingRecipe != null;
        private int total;
        private int mixed;
        private int mixCount;
        private int setAside;
        private RicePantry pantry;
        private int shelfRevision = -1;

        public void ConnectPantry(RicePantry stock) => pantry = stock;

        // 추가: 꺼내 놓은 분량은 남은 재고와 무관하게 작업대에 계속 표시한다.
        private void LateUpdate()
        {
            if (pantry == null || pantry.Revision == shelfRevision) return;
            shelfRevision = pantry.Revision;
            foreach (var item in ingredients)
            {
                if (item == null || !item.model) continue;
                if (item.model.parent == item.shelf)
                    item.model.gameObject.SetActive(pantry.GetGrams(item.id) > 0);
            }
        }

        // 추가: 서랍 안에서 고르는 중인 재료는 Enter로 확정하기 전까지 조리 시작으로 보지 않는다.
        public bool HasTray => remaining.Count > 0 && (!IsPicking || closing);
        public bool CanConfirmSelection => IsPicking && !closing && remaining.Count == total;
        public string Progress => $"재료   {total - remaining.Count} / {total}";

        public bool ConfirmSelectionFromHud()
        {
            if (!CanConfirmSelection) return false;
            ConfirmTray();
            return true;
        }

        private void Awake()
        {
            if (checklist) checklist.text = "";       // 씬 저작 그람 placeholder 제거
            if (instruction) instruction.text = "";
            if (ingredients == null) ingredients = System.Array.Empty<Ingredient>();
            if (pickingPanel) pickingPanel.gameObject.SetActive(false);
            if (!drawer || !tray || !flour)
                Debug.LogError("[IngredientCabinet] drawer/tray/flour 참조가 누락되었습니다.", this);
            drawerRest = drawer ? drawer.localPosition : Vector3.zero;
            flourScale = flour ? flour.localScale : Vector3.one;
            foreach (var item in ingredients)
            {
                if (item == null || !item.model)
                {
                    Debug.LogWarning("[IngredientCabinet] 재료 모델 참조가 누락되어 해당 재료를 제외합니다.", this);
                    continue;
                }
                item.shelf = item.model.parent;
                item.restoreWorldPosition = item.model.position;
                item.restoreWorldRotation = item.model.rotation;
                item.restoreWorldScale = item.model.lossyScale;
                item.hasWorldRestore = true;
                item.parts = item.model.GetComponentsInChildren<Renderer>(true);
            }
            HideTray();
            SetBowlReady(false);
        }

        public void ShowTray()
        {
            if (!tray) return;
            tray.gameObject.SetActive(true);
            foreach (var item in remaining)
                Place(item, tray, TrayPosition(item.trayIndex));
        }

        public void HideTray()
        {
            if (tray) tray.gameObject.SetActive(false);
        }

        private void Place(Ingredient item, Transform parent, Vector3 position)
        {
            // A drawer can be closed while an ingredient model is being
            // reloaded/destroyed. Do not let one malformed slot abort the whole
            // cooking loop or leave the player stuck in the cabinet state.
            if (item == null || item.model == null)
            {
                Debug.LogWarning("[IngredientCabinet] 재료 모델이 없어 배치를 건너뜁니다.");
                return;
            }
            if (parent == null) parent = item.shelf;
            if (parent == null)
            {
                // 루트에 직접 직렬화된 재료는 부모가 없을 수 있다. 캐시가
                // 늦게 준비된 경우에도 현재 월드 상태를 복원 기준으로 확정해
                // ESC에서 경고를 반복하거나 재료를 유실하지 않는다.
                if (!item.hasWorldRestore)
                {
                    item.restoreWorldPosition = item.model.position;
                    item.restoreWorldRotation = item.model.rotation;
                    item.restoreWorldScale = item.model.lossyScale;
                    item.hasWorldRestore = true;
                }
                item.model.SetParent(null, true);
                item.model.SetPositionAndRotation(item.restoreWorldPosition, item.restoreWorldRotation);
                item.model.localScale = item.restoreWorldScale;
                item.model.gameObject.SetActive(pantry == null || pantry.GetGrams(item.id) > 0);
                return;
            }
            item.model.SetParent(parent, false);
            item.model.gameObject.SetActive(parent != item.shelf || pantry == null || pantry.GetGrams(item.id) > 0);
            item.model.SetLocalPositionAndRotation(position, Quaternion.identity);
            item.model.localScale = Vector3.one;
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
