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

        public void ShowTray()
        {
            tray.gameObject.SetActive(true);
            foreach (var item in remaining)
                Place(item, tray, TrayPosition(item.trayIndex));
        }

        public void HideTray() => tray.gameObject.SetActive(false);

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
                Debug.LogWarning($"[IngredientCabinet] 재료 {item.id}의 배치 부모가 없어 배치를 건너뜁니다.");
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
