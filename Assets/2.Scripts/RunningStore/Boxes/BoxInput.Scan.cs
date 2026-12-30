using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed partial class BoxInput
    {
        void Scan()
        {
            ScanTarget();
            ResolveFocus();
        }
        void ScanTarget()
        {
            floorMess=null;trayRack=null;rawShelf=null;fixture=null;Prompt="";shipment=null;table=null;piece=null;box=null;stand=null;slot=null;bin=null;counter=null;hitValid=false;
            scannedObject=null;
            scannedName="";
            if(!view) return;
            var ray = new Ray(view.transform.position, view.transform.forward);
            // Keep the authored interaction mask first. If a merged scene has a
            // fixture on a newly introduced layer, retry all layers so the HUD
            // does not silently lose the interaction explanation.
            var hits=Physics.RaycastAll(ray,distance,targetMask,QueryTriggerInteraction.Ignore);
            if(hits.Length==0) hits=Physics.RaycastAll(ray,distance,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            if(hits.Length==0) hits=Physics.RaycastAll(ray,distance,Physics.AllLayers,QueryTriggerInteraction.Collide);
            if(hits.Length==0)
            {
                if(TryFindDetachedInteraction(ray,out var noColliderTarget,out var noColliderName,out var noColliderPrompt))
                {
                    hitValid=true;
                    scannedObject=noColliderTarget;
                    scannedName=noColliderName;
                    Prompt=noColliderPrompt;
                    var bounds=noColliderTarget.GetComponentInChildren<Renderer>(true)?.bounds;
                    hitPoint=bounds.HasValue ? bounds.Value.center : noColliderTarget.position;
                }
                return;
            }
            RaycastHit hit=hits[0];
            float nearestHit=float.MaxValue;
            bool interactionHit=false;
            for(int i=0;i<hits.Length;i++)
            {
                var candidate=hits[i];
                if(candidate.distance<nearestHit && IsInteractionCollider(candidate.collider))
                {
                    hit=candidate;
                    nearestHit=candidate.distance;
                    interactionHit=true;
                }
            }
            if(!interactionHit)
            {
                nearestHit=float.MaxValue;
                for(int i=0;i<hits.Length;i++)
                    if(hits[i].distance<nearestHit){ hit=hits[i]; nearestHit=hits[i].distance; }
            }
            var c=hit.collider;
            // 아이콘은 조준점(화면 정중앙)이 아니라 대상 오브젝트 "윗면"에 띄운다(시야/조준점 가림 방지).
            hitValid=true; scannedObject=c.transform;
            hitPoint=new Vector3(hit.point.x, c.bounds.max.y, hit.point.z);
            if(staff && !bag.Occupied && !carriedMeal && hit.normal.y>.9f)
            {
                floorMess=staff.AtFloor(hit.point);
                if(floorMess!=null)
                {
                    hitPoint=floorMess.Position;
                    Prompt="Z 바닥 청소";
                    return;
                }
            }
            trayRack=c.GetComponentInParent<TrayRack>();
            if(trayRack)
            {
                if(trayRack.Driver){Prompt="직원이 운반대를 사용 중입니다";return;}
                stand=trayRack.Select(hit.point,bag.Held!=null);
                box=stand?stand.Occupant:null;
                string action=bag.Held ? bag.Held.tray==null?"쟁반 전용":stand?"좌클릭 넣기":"빈칸 없음" :
                    box?"좌클릭 "+box.Label+" 꺼내기":"사용 가능한 쟁반 없음";
                Prompt=(trayRack.mobile?"운반대":"쟁반 거치대")+" "+trayRack.Capacity+"칸 · "+action+(trayRack.mobile?" · 손잡이 뒤 E 밀기 / F 이동":" · F 이동");
                return;
            }
            fixture=c.GetComponentInParent<ShopFixture>();
            if(fixture)
            {
                if(fixture.IsBasket)
                {
                    if(!bag.Occupied) box=fixture.TopBasket();
                    Prompt="장바구니 "+fixture.GetComponentsInChildren<CarryBox>().Length+"개 · 좌클릭 "+(bag.Held?"반납":"꺼내기")+" · F 이동";
                }
                else if(fixture.IsShelf)
                {
                    stand=fixture.Select(hit.point,bag.Held && !bag.Held.single);
                    if(!bag.Held || bag.Held.single)
                    {
                        stand=AimedCarton(fixture);
                        if(stand) box=stand.Occupant;
                    }
                    string action=bag.Held?(stand?"좌클릭 쌓기":"빈칸 없음"):box?"좌클릭 "+box.Label+" 꺼내기":"빈 거치대";
                    Prompt=fixture.slots.Length+"칸 · "+action+" · F 이동";
                }
                else Prompt=FurnitureName(fixture.id)+" · E 작업 · F 이동";
                return;
            }
            shipment=c.GetComponentInParent<FurnitureParcel>();
            if(shipment){Prompt=bag.Held?"빈 슬롯을 선택하세요":"좌클릭  "+shipment.label+(shipment.Opened?" 가구 꺼내기":" 배송 상자 열기");return;}
            table=c.GetComponentInParent<DiningTable>();
            if(table){Prompt=table.Hint;return;}
            piece=c.GetComponentInParent<CheckoutPiece>();
            if(piece){Prompt="좌클릭  포장 봉투에 담기";return;}
            box=c.GetComponentInParent<CarryBox>();
            if(box && box.kind==BoxKind.Basket && shop && shop.returns && box.transform.parent==shop.returns)
            {
                box=shop.returns.GetChild(shop.returns.childCount-1).GetComponent<CarryBox>();
                Prompt=bag.Occupied?"빈 슬롯을 먼저 선택하세요":"좌클릭  장바구니 회수 · 입구 거치대에 반납";
                return;
            }
            if(box && box.ingredients){Prompt=box.Label+"  ·  E 열기 / 좌클릭 집기";return;}
            if(box){Prompt=bag.Held?"빈 슬롯을 먼저 선택하세요":"좌클릭   "+box.Label+"  가져오기"+(!box.single && box.CanDisplay?"   우클릭  한 개":"");return;}
            slot=c.GetComponentInParent<DisplaySlot>();
            rawShelf=slot?null:c.GetComponentInParent<IngredientContainer>();
            if(slot && bag.Held && bag.Held.kind==BoxKind.Ingredient)
            {
                Prompt="떡 전용 진열대 · 재료는 재료 보관대에 놓으세요";
                return;
            }
            if(rawShelf)
            {
                Prompt=rawShelf.Label+"   좌클릭 꾹 적재 / 우클릭 꾹 회수 · 빈 보관대 F 이동";
                return;
            }
            bin=c.GetComponentInParent<WasteBin>();
            counter=c.GetComponentInParent<TakeoutCounter>();
            stand=c.GetComponentInParent<BoxStand>();
            if(slot && !bag.Occupied && !Pending()) Prompt=slot.Label+"   우클릭  떡 하나 집기";
            else if(slot && bag.Held && bag.Held.single) Prompt=slot.Label+"   좌클릭  떡 한 개 진열";
            else if(slot) Prompt=!bag.Held && Pending()?"E  매장 주문 수령   "+slot.Label:slot.Label+"   좌클릭 꾹  진열   우클릭 꾹  회수";
            else if(bin) Prompt=bin.Accepts(bag.Held)?"E 꾹   "+bag.Held.Label+"  폐기":"버릴 상자를 선택하세요";
            else if(counter) Prompt=counter.Hint;
            else if(stand)
            {
                box=stand.Occupant;
                if(box) Prompt=bag.Held?"빈 슬롯을 먼저 선택하세요":"좌클릭   "+box.Label+"  가져오기";
                else if(bag.Held) Prompt="좌클릭   거치대에 놓기";
                else Prompt="빈 거치대";
            }
            if(string.IsNullOrEmpty(Prompt) && TryFindDetachedInteraction(ray,out var detachedTarget,out var detachedName,out var detachedPrompt))
            {
                scannedObject=detachedTarget;
                scannedName=detachedName;
                Prompt=detachedPrompt;
            }
            if(string.IsNullOrEmpty(Prompt) && TryFindGenericFurniture(c.transform,out var generic,out var genericName))
            {
                scannedObject=generic;
                scannedName=genericName;
                // 전용 상호작용 컴포넌트가 없는 가구는 이름과 외곽선만
                // 제공한다. 실제로 없는 E/F 동작을 허위로 표시하지 않는다.
                Prompt="가구 보기";
            }
        }

        static bool RayHits(Component component,Ray ray,float maxDistance,out float distance)
        {
            distance=float.MaxValue;
            if(!component) return false;
            bool found=false;
            foreach(var collider in component.GetComponentsInChildren<Collider>(true))
            {
                if(!collider || !collider.enabled || !collider.bounds.IntersectRay(ray,out var t) || t<0f || t>maxDistance) continue;
                if(t<distance){distance=t;found=true;}
            }
            if(found) return true;
            foreach(var renderer in component.GetComponentsInChildren<Renderer>(true))
            {
                if(!renderer || !renderer.enabled || !renderer.bounds.IntersectRay(ray,out var t) || t<0f || t>maxDistance) continue;
                if(t<distance){distance=t;found=true;}
            }
            return found;
        }

        static bool TryFindDetachedInteraction(Ray ray,out Transform target,out string name,out string prompt)
        {
            Transform selected=null;
            string selectedName="";
            string selectedPrompt="";
            float best=float.MaxValue;
            void Consider(Component component,string candidateName,string candidatePrompt)
            {
                if(!component || !RayHits(component,ray,3f,out var distance) || distance>=best) return;
                best=distance;
                selected=component.transform;
                selectedName=candidateName;
                selectedPrompt=candidatePrompt;
            }
            foreach(var value in FindObjectsByType<ShopFixture>(FindObjectsSortMode.None))
            {
                string n=value.IsBasket?"장바구니 거치대":value.IsKitchen?FurnitureName(value.id):"가구";
                Consider(value,n,value.IsKitchen?"E 작업 · F 이동":"F 이동");
            }
            foreach(var value in FindObjectsByType<CarryBox>(FindObjectsSortMode.None))
                Consider(value,value.Label,value.ingredients?"E 열기 / 좌클릭 집기":"좌클릭 가져오기");
            foreach(var value in FindObjectsByType<DisplaySlot>(FindObjectsSortMode.None))
                Consider(value,value.Label,"좌클릭 진열 · 우클릭 회수");
            foreach(var value in FindObjectsByType<IngredientContainer>(FindObjectsSortMode.None))
                Consider(value,value.Label,"좌클릭 적재 · 우클릭 회수");
            foreach(var value in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
                Consider(value,value.mobile?"쟁반 운반대":"쟁반 거치대","F 이동");
            foreach(var value in FindObjectsByType<TakeoutCounter>(FindObjectsSortMode.None))
                Consider(value,"계산대",value.Hint);
            foreach(var value in FindObjectsByType<WasteBin>(FindObjectsSortMode.None))
                Consider(value,"쓰레기통","E 폐기");
            foreach(var value in FindObjectsByType<BoxStand>(FindObjectsSortMode.None))
                Consider(value,"상자 거치대",value.Occupant?"좌클릭 가져오기":"거치대에 놓기");
            foreach(var value in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                Consider(value,"주문 식탁",value.Hint);
            foreach(var value in FindObjectsByType<CheckoutPiece>(FindObjectsSortMode.None))
                Consider(value,"포장할 떡","좌클릭 포장 봉투에 담기");
            foreach(var value in FindObjectsByType<FurnitureParcel>(FindObjectsSortMode.None))
                Consider(value,value.label+" 배송 상자",value.Opened?"좌클릭 가구 꺼내기":"좌클릭 배송 상자 열기");
            foreach(var value in FindObjectsByType<Oisiku.IngredientCabinet>(FindObjectsSortMode.None))
                Consider(value,"재료 서랍장","E 재료 선택");
            foreach(var value in FindObjectsByType<Oisiku.SeolgiCooking>(FindObjectsSortMode.None))
                Consider(value,"조리대","E 조리 시작");
            target=selected;
            name=selectedName;
            prompt=selectedPrompt;
            return target;
        }

        static string FurnitureName(int id)
        {
            try
            {
                var rows=FurnitureTable.Data.Rows;
                return id>=0 && id<rows.Length && rows[id]!=null ? rows[id].Name : "조리대";
            }
            catch { return "조리대"; }
        }

        static bool IsEnvironmentPart(Transform node)
        {
            if(!node) return true;
            for(var p=node;p!=null;p=p.parent)
            {
                var n=p.name.ToLowerInvariant();
                if(n=="environment" || n=="floor" || n.StartsWith("wall") ||
                   n.Contains("sky") || n.Contains("ground")) return true;
                if(n=="store" || n=="kitchen") return false;
            }
            return true;
        }

        static string PrettyFurnitureName(string value)
        {
            if(string.IsNullOrWhiteSpace(value)) return "가구";
            value=value.Replace("(Clone)","").Replace("_"," ").Replace("-"," ").Trim();
            return value.Length==0?"가구":value;
        }

        static bool TryFindGenericFurniture(Transform hit,out Transform target,out string displayName)
        {
            target=null; displayName="";
            if(!hit || IsEnvironmentPart(hit)) return false;
            Transform candidate=null;
            for(var p=hit;p!=null;p=p.parent)
            {
                var n=p.name.ToLowerInvariant();
                if(n=="store" || n=="kitchen") break;
                // Do not promote a grouping parent merely because it contains
                // renderers. That would outline every sibling station together
                // when cooking starts. The target must own the hit collider or
                // its own mesh renderer.
                if(p.GetComponent<Collider>() || p.GetComponent<MeshRenderer>())
                {
                    candidate=p;
                    break;
                }
            }
            if(!candidate && hit.GetComponent<MeshRenderer>()) candidate=hit;
            if(!candidate) return false;
            target=candidate;
            displayName=PrettyFurnitureName(candidate.name);
            return true;
        }

        static bool IsInteractionCollider(Collider collider)
        {
            if(!collider) return false;
            return collider.GetComponentInParent<ShopFixture>() ||
                   collider.GetComponentInParent<TrayRack>() ||
                   collider.GetComponentInParent<FurnitureParcel>() ||
                   collider.GetComponentInParent<DiningTable>() ||
                   collider.GetComponentInParent<CheckoutPiece>() ||
                   collider.GetComponentInParent<CarryBox>() ||
                   collider.GetComponentInParent<DisplaySlot>() ||
                   collider.GetComponentInParent<IngredientContainer>() ||
                   collider.GetComponentInParent<WasteBin>() ||
                   collider.GetComponentInParent<TakeoutCounter>() ||
                   collider.GetComponentInParent<BoxStand>();
        }
    }
}
