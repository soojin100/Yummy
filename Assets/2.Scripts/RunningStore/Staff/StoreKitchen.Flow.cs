using UnityEngine;
using Step = Oisiku.SeolgiCooking.Step;

namespace Oisiku.Boxes
{
    public sealed partial class StoreKitchen
    {
        internal void Cycle()
        {
            if (!Started) selected = (selected + 1) % menu.Length;
        }

        internal int Required => !Started ? 6 : Station(cooking.NextStep(Current));
        internal static int Station(Step step) => step switch
        {
            Step.GrindMugwort => 3,
            // 추가: 한정선의 찹쌀피 작업대 연결
            Step.MixWrapperDough => 4,
            Step.BakeWrapper => 7,
            Step.KneadAndFlattenWrapper => 4,
            Step.RemoveStems => 4,
            // 추가: 딸기 크림을 섞은 뒤 빈 쟁반을 들고 절단대에서 조립한다.
            Step.MixBerryCream => 4,
            Step.AssembleCake => 2,
            Step.BlendStrawberries => 5,
            Step.MixFlour => 0,
            Step.Slice or Step.ShapeRiceCake => 2,
            Step.MakeRedBeanPaste => 8,
            Step.Bake => 7,
            _ => 1
        };

        internal int Focus()
        {
            // Aim at the work surface, including the areas above the cabinet colliders.
            Transform eye = input.view.transform;
            float best = .68f;
            int result = -1;
            for (int i = 0; i < stations.Length; ++i)
            {
                var station = stations[i];
                if (!station || !station.gameObject.activeInHierarchy) continue;
                Vector3 delta = station.position - eye.position;
                float along = Vector3.Dot(eye.forward, delta);
                if (along <= 0 || delta.magnitude > 2.45f) continue;
                float distance = (delta - eye.forward * along).magnitude;
                if (distance >= best) continue;
                if (Physics.Raycast(eye.position, eye.forward, out var hit, along - .08f, input.targetMask,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(station)
                    && !((i == 3 || i == 5) && hit.transform.IsChildOf(station.parent))) continue;
                result = i;
                best = distance;
            }
            return result;
        }

        internal string Guide
        {
            get
            {
                if (cooking.IsSteaming) return $"{Current.Name}  찌는 중 {cooking.SecondsLeft}초";
                string next = $"{Current.Name}  →  {stationNames[Required]}";
                if (bag.Held && bag.Held.kind == BoxKind.Ingredient)
                    return bag.Held.ingredients && bag.Held.ingredients.Opened ? "벽면 재료칸 · 좌클릭 꾹 적재 / 우클릭 꾹 회수" : "E 상자 열기   ·   C 재고";
                if (Required==2 && !ReadyTray) return next+" · 빈 쟁반을 들고 절단대에서 E";
                int station = Focus();
                string action = station < 0 ? "주방은 시작 위치 뒤편" :
                    stationNames[station] + (station == Required ? "  E 작업" : "");
                return next + "   ·   " + action + (Started ? "" : "   V 메뉴") + "   C 재고";
            }
        }

        bool ReadyTray => bag.Held && bag.Held.tray!=null && bag.Held.Quantity==0 &&
            bag.Held.tray.Capacity>=Current.ProductionCount;

        internal bool Work(int station)
        {
            if (Busy || input.blocked || bag.SelectedFurniture != null) return false;
            if (station==2 && Required==2)
            {
                if (!ReadyTray) { input.Say("빈 쟁반을 들고 절단대에서 작업하세요"); return false; }
            }
            else if (bag.Held) return false;
            if (station == 6 && !Started)
            {
                if (!cooking.Cabinet.TryOpen(Current,out string error))
                {
                    input.Say(error);
                    return false;
                }
                Lock(true);
                cooking.EnableIngredientCursor();
                return true;
            }
            if (!Started || cooking.IsSteaming || station != Required)
            {
                input.Say(Guide);
                return false;
            }
            Lock(true);
            cooking.BeginWork(Current);
            return true;
        }

        internal void FinishStep()
        {
            Lock(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (cooking.HasBatch) return;
            cooking.ClearHands();
            var grade = (BoxGrade)Mathf.Clamp(cooking.Grade, 0, 4);
            var result = bag.Held;
            FillTray(Current, grade, result);
            input.Say(result.Label + (grade == BoxGrade.F ? "  폐기 필요" :
                result.storage == BoxStorage.Refrigerated ? "  냉장 진열" : "  상온 진열"));
        }
    }
}
