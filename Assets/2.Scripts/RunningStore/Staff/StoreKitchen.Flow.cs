using UnityEngine;
using Step = Oisiku.SeolgiCooking.Step;
using Recipe = Oisiku.RiceCakeTable.Row;

namespace Oisiku.Boxes
{
    public sealed partial class StoreKitchen
    {
        internal Recipe RecipeAt(int index)=>menu != null && index >= 0 && index < menu.Length ? menu[index] : null;
        internal bool SelectRecipe(int index)
        {
            if(menu == null || Started || Busy || index<0 || index>=menu.Length) return false;
            selected=index;
            return true;
        }
        internal void Cycle()
        {
            if (!Started && menu != null && menu.Length > 0) selected = (selected + 1) % menu.Length;
        }

        internal int Required => !Started ? 6 : Station(cooking.NextStep(Current));
        // 추가: 과제3 — 하단 조리 단계 HUD가 현재 단계를 강조 표시하기 위한 조회 전용 접근자.
        internal Step CurrentStep => cooking.NextStep(Current);
        internal static int Station(Step step) => step switch
        {
            Step.FillSteamer => 1,
            Step.StackSugar => 1,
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
            Step.TopPizza => 7,
            Step.Bake => 7,
            _ => 1
        };

        ShopFixture focus;
        internal bool Linked(ShopFixture f)
        {
            if (!f || !f.IsKitchen || stations == null) return false;
            int index = f.id - ShopFixture.FirstStation;
            return index >= 0 && index < stations.Length && stations[index] == f.worktop;
        }
        internal bool StationBusy(ShopFixture f)
        {
            if(!Linked(f)) return false;
            int index=f.id-ShopFixture.FirstStation;
            return (index==6 && cooking.Cabinet.IsPicking) || (index==1 && cooking.IsSteaming) ||
                ((Started || cooking.IsCooking) && index==Required);
        }
        internal ShopFixture AimedStation()=>Focus()>=0?focus:null;

        internal ShopFixture AimedCookingStation()
        {
            if(!cooking || !input || !input.view) return null;
            var ray=new Ray(input.view.transform.position,input.view.transform.forward);
            var renderers=cooking.GetComponentsInChildren<Renderer>(true);
            var visible=false;
            for(int i=0;i<renderers.Length;i++)
                if(renderers[i] && renderers[i].enabled && renderers[i].bounds.IntersectRay(ray,out var t) && t>=0f && t<=input.distance)
                { visible=true; break; }
            if(!visible) return null;
            ShopFixture nearest=null;
            float best=float.MaxValue;
            foreach(var unit in ShopFixture.Stations)
            {
                if(!unit || !unit.worktop || !unit.worktop.gameObject.activeInHierarchy) continue;
                float distance=(unit.worktop.position-cooking.transform.position).sqrMagnitude;
                if(distance<best){best=distance;nearest=unit;}
            }
            return nearest;
        }

        internal int Focus()
        {
            focus=null;
            if(!input || !input.view)
            {
                var fallback=Camera.main;
                if(fallback) input.view=fallback;
            }
            if(!input || !input.view) return -1;
            // Aim at the work surface, including the areas above the cabinet colliders.
            Transform eye = input.view.transform;
            float maxDistance=Mathf.Max(2.45f,input.distance);
            bool directHit=Physics.Raycast(eye.position,eye.forward,out var direct,maxDistance,input.targetMask,QueryTriggerInteraction.Ignore);
            if(!directHit)
                directHit=Physics.Raycast(eye.position,eye.forward,out direct,maxDistance,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            if(directHit)
            {
                var unit=direct.collider.GetComponentInParent<ShopFixture>();
                if(unit && unit.IsKitchen){focus=unit;return unit.id-ShopFixture.FirstStation;}
            }
            float best = .68f;
            int result = -1;
            foreach(var unit in ShopFixture.Stations)
            {
                int i=unit.id-ShopFixture.FirstStation;
                var station = unit.worktop;
                if (!station || !station.gameObject.activeInHierarchy) continue;
                Vector3 delta = station.position - eye.position;
                float along = Vector3.Dot(eye.forward, delta);
                if (along <= 0 || delta.magnitude > maxDistance) continue;
                float distance = (delta - eye.forward * along).magnitude;
                if (distance >= best) continue;
                if (Physics.Raycast(eye.position, eye.forward, out var hit, along - .08f, input.targetMask,
                    QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(unit.transform)) continue;
                focus=unit;
                result = i;
                best = distance;
            }
            // 작업면 중심점이 실제 화면의 조준선과 어긋나거나 장식 콜라이더가
            // 먼저 맞는 배치에서도, 작업면 자체의 렌더/콜라이더 bounds가
            // 레이에 걸리면 같은 주방 기구를 선택한다. 좌표를 하드코딩하지
            // 않고 씬에 연결된 worktop geometry만 사용한다.
            float geometryBest=float.MaxValue;
            foreach(var unit in ShopFixture.Stations)
            {
                if(!unit || !unit.worktop || !unit.worktop.gameObject.activeInHierarchy) continue;
                var boundsFound=false;
                var geometry=unit.worktop.GetComponentsInChildren<Collider>(true);
                foreach(var collider in geometry)
                {
                    if(collider && collider.enabled && collider.bounds.IntersectRay(new Ray(eye.position,eye.forward),out var t) && t>=0f && t<geometryBest)
                    { geometryBest=t; boundsFound=true; }
                }
                if(!boundsFound)
                {
                    foreach(var renderer in unit.worktop.GetComponentsInChildren<Renderer>(true))
                    {
                        if(renderer && renderer.enabled && renderer.bounds.IntersectRay(new Ray(eye.position,eye.forward),out var t) && t>=0f && t<geometryBest)
                        { geometryBest=t; boundsFound=true; }
                    }
                }
                if(boundsFound) focus=unit;
            }
            if(focus) return focus.id-ShopFixture.FirstStation;
            return result;
        }

        internal string Guide
        {
            get
            {
                if (cooking.IsSteaming) return $"{Current.Name}  찌는 중 {cooking.SecondsLeft}초";
                string next = $"{Current.Name}  →  {stationNames[Required]}";
                if (bag.Held && bag.Held.kind == BoxKind.Ingredient)
                    return bag.Held.ingredients && bag.Held.ingredients.Opened ? "재료 보관대 · 좌클릭 꾹 적재 / 우클릭 꾹 회수" : "E 상자 열기   ·   C 재고";
                if (Required==2 && !ReadyTray) return next+" · 빈 쟁반을 들고 절단대에서 E";
                int station = Focus();
                string action = station < 0 ? "주방은 시작 위치 뒤편" :
                    stationNames[station] + (station == Required ? "  E 작업" : "");
                return next + "   ·   " + action + (Started ? "" : "   V 메뉴") + "   C 재고";
            }
        }

        bool ReadyTray => bag.Held && bag.Held.tray!=null && bag.Held.Quantity==0 &&
            bag.Held.tray.Capacity>=Current.ProductionCount;

        internal bool CanStartAt(int station)
        {
            if (station != 2 || Required != 2) return true;
            return ReadyTray;
        }

        internal bool Work(int station)
        {
            // 재료 선택/조리 모달이 끝났는데 이전 프레임의 입력 잠금만
            // 남아 있으면 모든 기기의 E 상호작용이 영구적으로 거부된다.
            // 실제 모달이 닫힌 경우에만 stale lock을 풀고, 조리 중 잠금은 유지한다.
            if (input && input.blocked && cooking && cooking.Cabinet &&
                !cooking.Cabinet.IsPicking && !cooking.IsCooking && !viewing)
                Lock(false);
            if (Busy || input.blocked || bag.SelectedFurniture != null) return false;
            // 조리대에서 처음 E를 눌렀을 때도 조리 흐름에 진입한다.
            // 시작 전에는 재료 서랍 선택이 첫 단계이므로, 시선이 조리대
            // 콜라이더에 걸려도 씬에 연결된 서랍 스테이션으로 넘긴다.
            if (!Started && station != 6) station = 6;
            if (station < 0 || station >= stations.Length || !stations[station]) return false; // validated station link
            // BoxInput이 먼저 확정한 가구를 전달한 경우에도 Work 내부의
            // 교대/사용중 판정이 같은 대상을 보도록 focus를 동기화한다.
            if (!focus || focus.id != station + ShopFixture.FirstStation)
            {
                focus = null;
                foreach (var candidate in ShopFixture.Stations)
                    if (candidate && candidate.id == station + ShopFixture.FirstStation)
                    {
                        focus = candidate;
                        break;
                    }
            }
            if (station==2 && Required==2)
            {
                // 절단 단계는 이미 조리 배치가 작업대에 올라온 뒤 진행된다.
                // 빈 쟁반을 손에 들고 있지 않다는 이유로 절단대 E 진입 자체를
                // 막으면, 화면의 절단대에서 조리 단계가 영구적으로 멈춘다.
                // 다른 상자를 들고 있을 때만 거부하고, 손이 비어 있으면 배치를
                // 절단 미니게임으로 넘긴다.
                if (!ReadyTray && bag.Held != null)
                {
                    input.Say("들고 있는 물건을 내려놓고 절단대에서 E를 누르세요");
                    return false;
                }
            }
            else if (bag.Held) return false;
            if (focus && focus.id==station+ShopFixture.FirstStation && (station==6 && !Started || station==Required && !cooking.IsSteaming))
            {
                if(focus.cook){input.Say("직원이 사용 중입니다");return false;}
                var linked=stations[station].GetComponentInParent<ShopFixture>(true);
                if(linked && linked!=focus) focus.ExchangeWorktop(linked);
            }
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
            var grade = (BoxGrade)Mathf.Clamp(cooking.Grade, 0, 4);
            var result = bag.Held;
            // SeolgiCooking.CompleteWork()가 이미 완성 떡을 손에 배치한다.
            // 여기서 ClearHands()를 다시 호출하면 방금 생성된 떡까지 숨겨지고,
            // 슬롯이 비어 있는 예외 상황에서는 아래 표시 코드가 조리 루프를 중단시킨다.
            if (!result)
            {
                input.Say("완성된 떡을 인벤토리에서 확인하세요");
                return;
            }
            FillTray(Current, grade, result);
            string storageHint = result.storage == BoxStorage.Refrigerated ? "  냉장 진열대" :
                result.storage == BoxStorage.Frozen ? "  냉동 진열대" : "  진열대";
            input.Say(result.Label + (grade == BoxGrade.F ? "  폐기 필요" : storageHint));
        }
    }
}
