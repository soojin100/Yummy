using TMPro;
using UnityEngine;

namespace Oisiku
{
    // 추가: 찹쌀떡 전용 조리 동작. 작업대 진입과 최종 등급은 SeolgiCooking에서 관리한다.
    [System.Serializable]
    public sealed partial class ChapssalCooking
    {
        [Header("가스레인지")]
        [SerializeField] private Camera view;
        [SerializeField] private Transform burner;
        [SerializeField] private GameObject stationHint;
        [SerializeField] private Transform pot;
        [SerializeField] private Transform flame;
        [SerializeField] private Transform beans;
        [SerializeField] private Transform paste;
        [SerializeField] private Transform spoon;
        [SerializeField] private Transform[] ingredientSlots;
        [SerializeField] private GameObject carriedPaste;

        [Header("떡 빚기")]
        [SerializeField] private Transform board;
        [SerializeField] private Transform dough;
        [SerializeField] private Transform filling;
        [SerializeField] private Transform ring;
        [SerializeField] private GameObject face;

        private RiceCakeTable.Row recipe;
        private readonly Transform[] ingredients = new Transform[2];
        private TextMeshProUGUI guide;
        private TextMeshProUGUI rating;
        private Vector3 rackPosition;
        private float elapsed;

        // 추가: 한정선의 과일은 반죽에서 빼고 빚기 단계에 사용한다.
        private bool UsesYogurt => recipe.ID == 1008 || recipe.ID == 1009;

        public void ReserveFilling(RiceCakeTable.Row row, IngredientCabinet cabinet)
        {
            recipe = row;
            for (int i = 0; i < ingredients.Length; i++)
                ingredients[i] = cabinet.TakeFilling(row.FillingIDs[i]);
            // 추가: 딸기와 크림치즈는 오븐 반죽과 팥앙금에서 분리해 둔다.
            if (row.Steps[row.Steps.Length - 1] == SeolgiCooking.Step.AssembleCake)
            {
                cabinet.TakeFilling(5).gameObject.SetActive(false);
                cabinet.TakeFilling(15).gameObject.SetActive(false);
            }
            // 추가: 요거트와 과일은 빚을 때 그대로 쓰고 설탕은 찹쌀피에 넣는다.
            if (UsesYogurt)
                foreach (var item in ingredients) item.gameObject.SetActive(false);
        }

        public void ShowStoveHint(bool visible)
        {
            if (stationHint && stationHint.activeSelf != visible)
                stationHint.SetActive(visible);
        }

        private bool Picked(Transform model, Vector2 pointer)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            foreach (var part in model.GetComponentsInChildren<Renderer>())
                if (part.bounds.IntersectRay(ray)) return true;
            return false;
        }

        public void ResetStove()
        {
            // 씬 종료 시 재료나 작업대가 조리 컨트롤러보다 먼저 파괴될 수 있다.
            if (pot) pot.localPosition = rackPosition;
            if (beans)
            {
                beans.localScale = Vector3.one;
                beans.gameObject.SetActive(false);
            }
            if (paste) paste.gameObject.SetActive(false);
            if (spoon) spoon.gameObject.SetActive(false);
            if (flame) flame.gameObject.SetActive(false);
            foreach (var item in ingredients)
                if (item) item.gameObject.SetActive(false);
        }

        public void Release()
        {
            if (tapSound) Object.Destroy(tapSound);
        }
    }
}
