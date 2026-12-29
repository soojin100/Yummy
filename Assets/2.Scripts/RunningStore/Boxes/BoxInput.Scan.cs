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
            if(!view || !Physics.Raycast(view.transform.position,view.transform.forward,
                out var hit,distance,targetMask,QueryTriggerInteraction.Ignore)) return;
            var c=hit.collider;
            // 아이콘은 조준점(화면 정중앙)이 아니라 대상 오브젝트 "윗면"에 띄운다(시야/조준점 가림 방지).
            hitValid=true; hitPoint=new Vector3(hit.point.x, c.bounds.max.y, hit.point.z);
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
                else Prompt=FurnitureTable.Data.Rows[fixture.id].Name+" · E 작업 · F 이동";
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
            }
        }
    }
}
