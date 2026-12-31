using UnityEngine;
using UnityEngine.InputSystem;

namespace Oisiku
{
    public sealed partial class SeolgiCooking
    {
        // 추가: 믹서기에서 간 딸기를 손질대에서 섞고, 틀 채우기부터 장식까지 한 번에 진행한다.
        private enum CakePhase { Mix, Beans, Cream, Lift, Wrap, Top, Complete }
        private CakePhase cakePhase;
        private bool IsCakeStep => HasCurrentStep && IsCakeStage(CurrentStep);
        private static bool IsCakeStage(Step step) => step is Step.MixBerryCream or Step.AssembleCake;
        private Transform cakeWork, cakeBowl, cakeSpoon, cakePuree, cakeMold, cakeSlice;
        private Transform beanDish, creamDish, cakeBerry, cakeSheet;
        private Vector3 berryHome;
        private Vector2 lastStir;
        private float creamAngle, cakeTime;
        private int cakeMisses, cakeInput;
        private bool movingBerry;
        private readonly int[] foldKeys = new int[8];
        private static readonly string[] FoldSymbols = { "←", "→", "↑", "↓" };

        private Transform CakeProp(string asset, Vector3 position, float size)
        {
            Transform model = Instantiate(Resources.Load<GameObject>("ChapssalCake/" + asset), cakeWork, false).transform;
            model.localPosition = position;
            model.localScale = Vector3.one * size;
            return model;
        }

        private void BeginCake()
        {
            cakeTime = creamAngle = 0;
            cakeMisses = cakeInput = 0;
            movingBerry = false;
            lastStir = Vector2.zero;
            bool mix = CurrentStep == Step.MixBerryCream;
            cakeWork = new GameObject("Chapssal cake station").transform;
            cakeWork.SetParent(mix ? stage.WrapperStation(false) : chapssal.CakeBoard.parent, false);
            cakeWork.localPosition = mix ? Vector3.zero : chapssal.CakeBoard.localPosition;
            chapssal.HideCakeFilling();
            if (mix)
            {
                cakePhase = CakePhase.Mix;
                cakeBowl = CakeProp("CreamBowl", Vector3.zero, 1.25f);
                cakeSpoon = cakeBowl.Find("Spoon");
                cakePuree = cakeBowl.Find("Puree");
                title.text = "딸기 크림치즈   ·   볼 안을 누른 채 시계 방향으로 두 바퀴 저으세요";
                liveRating.text = "시계 방향 ↻   0%";
                return;
            }

            cakePhase = CakePhase.Beans;
            cakeSlice = CakeProp("CakeSlice", Vector3.zero, 1f);
            cakeMold = CakeProp("SliceMold", Vector3.zero, 1f);
            foreach (Transform part in cakeSlice) part.gameObject.SetActive(false);
            cakeSheet = cakeSlice.Find("Wrapper");
            cakeBerry = cakeSlice.Find("Strawberry");
            berryHome = cakeBerry.localPosition;
            beanDish = FillingDish(-.34f, new Color(.36f, .095f, .12f));
            creamDish = FillingDish(.34f, new Color(1f, .58f, .68f));
            title.text = "왼쪽 팥앙금 볼을 눌러 삼각 틀 바닥을 채우세요";
            liveRating.text = "아래층   ·   팥앙금";
        }

        private Transform FillingDish(float x, Color color)
        {
            Transform dish = CakeProp("CreamBowl", new Vector3(x, 0, 0), .45f);
            dish.Find("Spoon").gameObject.SetActive(false);
            dish.Find("Puree").gameObject.SetActive(false);
            DyeCream(dish.Find("Cream"), color);
            return dish;
        }

        private static void DyeCream(Transform surface, Color color)
        {
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_BaseColor", color);
            tint.SetColor("_Color", color);
            surface.GetComponent<Renderer>().SetPropertyBlock(tint);
        }

        private void TickCake(float dt, Vector2 pointer, bool clicked, bool held)
        {
            switch (cakePhase)
            {
                case CakePhase.Mix:
                    MixCream(pointer, held);
                    break;
                case CakePhase.Beans:
                case CakePhase.Cream:
                    bool bottom = cakePhase == CakePhase.Beans;
                    Transform dish = bottom ? beanDish : creamDish;
                    if (!clicked || !stage.WrapperHit(dish, pointer)) return;
                    dish.gameObject.SetActive(false);
                    cakeSlice.Find(bottom ? "RedBean" : "BerryCream").gameObject.SetActive(true);
                    cakePhase = bottom ? CakePhase.Cream : CakePhase.Lift;
                    title.text = bottom ? "오른쪽 볼을 눌러 팥앙금 위에 딸기 크림치즈를 얹으세요" : "틀의 테두리를 클릭해 들어 올리세요";
                    liveRating.text = bottom ? "위층   ·   딸기 크림치즈" : "틀 제거";
                    break;
                case CakePhase.Lift:
                    if (!clicked || !stage.WrapperHit(cakeMold, pointer)) return;
                    cakePhase = CakePhase.Wrap;
                    title.text = "왼쪽부터 순서대로 방향키를 눌러 찹쌀피로 속을 감싸세요";
                    PrepareFoldKeys();
                    break;
                case CakePhase.Wrap:
                    if (cakeMold.gameObject.activeSelf)
                    {
                        cakeTime += dt;
                        cakeMold.localPosition = Vector3.up * Mathf.SmoothStep(0, .27f, cakeTime / .32f);
                        if (cakeTime < .32f) return;
                        cakeMold.gameObject.SetActive(false);
                        ShowFoldKeys();
                        return;
                    }
                    FoldCake();
                    break;
                case CakePhase.Top:
                    TopCake(pointer, clicked, held);
                    break;
                case CakePhase.Complete:
                    if (!clicked) return;
                    EndSelection();
                    FinishStep(Mathf.Max(0, 4 - cakeMisses));
                    break;
            }
        }

        private void MixCream(Vector2 pointer, bool held)
        {
            Vector2 center = stage.WrapperPoint(cakeBowl.TransformPoint(Vector3.up * .13f));
            Vector2 offset = pointer - center;
            float radius = Vector2.Distance(center, stage.WrapperPoint(cakeBowl.TransformPoint(new Vector3(.27f, .13f, 0))));
            if (!held || offset.magnitude < radius * .16f || offset.magnitude > radius * 1.1f)
            {
                lastStir = Vector2.zero;
                return;
            }
            creamAngle = Mathf.Clamp(creamAngle - CookingMethods.TurnAngle(lastStir, offset), 0, CookingMethods.TwoTurns);
            lastStir = offset;
            float fraction = creamAngle / CookingMethods.TwoTurns;
            cakeSpoon.localRotation = Quaternion.Euler(0, creamAngle, 0);
            cakePuree.localScale = Vector3.Lerp(new Vector3(.25f, .024f, .205f), Vector3.zero, fraction);
            DyeCream(cakeBowl.Find("Cream"), Color.Lerp(Color.white, new Color(1f, .58f, .68f), fraction));
            liveRating.text = $"딸기 크림치즈   {fraction:P0}";
            if (fraction < 1) return;
            EndSelection();
            FinishStep(4);
        }

        // 추가: 네 방향을 두 번씩 섞고 틀리면 현재 화살표부터 다시 입력한다.
        private void PrepareFoldKeys()
        {
            for (int i = 0; i < foldKeys.Length; i++)
            {
                int j = Random.Range(0, i + 1);
                foldKeys[i] = foldKeys[j];
                foldKeys[j] = i % 4;
            }
        }

        private void ShowFoldKeys()
        {
            string line = string.Empty;
            for (int i = 0; i < foldKeys.Length; i++)
            {
                string symbol = FoldSymbols[foldKeys[i]];
                line += i < cakeInput ? "·   " : i == cakeInput ? $"[{symbol}]   " : symbol + "   ";
            }
            liveRating.text = line;
        }

        private void FoldCake()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            int key = keyboard.leftArrowKey.wasPressedThisFrame ? 0 : keyboard.rightArrowKey.wasPressedThisFrame ? 1 :
                keyboard.upArrowKey.wasPressedThisFrame ? 2 : keyboard.downArrowKey.wasPressedThisFrame ? 3 : -1;
            if (key < 0) return;
            if (key != foldKeys[cakeInput])
            {
                cakeMisses++;
                title.text = "방향이 달라요   ·   괄호 안의 방향키를 다시 누르세요";
                return;
            }
            cakeInput++;
            float progress = (float)cakeInput / foldKeys.Length;
            cakeSheet.gameObject.SetActive(true);
            cakeSheet.localScale = new Vector3(1f, 1f, progress);
            cakeSheet.localPosition = Vector3.forward * ((progress - 1f) * .2145f);
            title.text = $"찹쌀피로 속 감싸기   ·   {cakeInput} / {foldKeys.Length}";
            if (cakeInput < foldKeys.Length)
            {
                ShowFoldKeys();
                return;
            }
            foreach (Transform part in cakeSlice) part.gameObject.SetActive(true);
            cakeBerry.localPosition = new Vector3(.334f, .063f, -.07f);
            cakePhase = CakePhase.Top;
            title.text = "오른쪽 딸기를 케이크 위로 드래그해 올리세요";
            liveRating.text = "딸기 장식";
        }

        private void TopCake(Vector2 pointer, bool clicked, bool held)
        {
            if (clicked && stage.WrapperHit(cakeBerry, pointer)) movingBerry = true;
            if (!movingBerry) return;
            if (stage.CakePoint(cakeWork, pointer, berryHome.y, out var point)) cakeBerry.localPosition = point;
            if (held) return;
            movingBerry = false;
            Vector3 p = cakeBerry.localPosition;
            if (p.z < -.205f || p.z > .205f || Mathf.Abs(p.x) > (.215f - p.z) * .4f)
            {
                cakeBerry.localPosition = new Vector3(.334f, .063f, -.07f);
                return;
            }
            cakeBerry.localPosition = berryHome;
            cakePhase = CakePhase.Complete;
            title.text = "찹쌀조각 케이크 8조각 완성   ·   클릭해서 쟁반에 담으세요";
            liveRating.text = "딸기 장식 완료";
        }

        private void EndCake()
        {
            if (cakeWork) Destroy(cakeWork.gameObject);
            cakeWork = null;
        }
    }

    public sealed partial class SeolgiStage
    {
        // 추가: 장식용 딸기의 밑면이 피에 닿는 높이에서 마우스 위치를 구한다.
        internal bool CakePoint(Transform surface, Vector2 pointer, float height, out Vector3 point)
        {
            Ray ray = view.ScreenPointToRay(pointer);
            Plane plane = new Plane(surface.up, surface.TransformPoint(Vector3.up * height));
            bool hit = plane.Raycast(ray, out float distance);
            point = surface.InverseTransformPoint(ray.GetPoint(distance));
            return hit;
        }
    }

    public sealed partial class ChapssalCooking
    {
        // 추가: 기존 찹쌀떡 도마의 위치를 조각 케이크도 공유한다.
        internal Transform CakeBoard => board;
        internal void HideCakeFilling() => carriedPaste.SetActive(false);
    }
}
