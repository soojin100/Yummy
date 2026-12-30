#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        const int LooseTray=11, Bin=12, FirstStorage=13, Register=100;
        bool MovingRegister=>kind==Register;
        static FurnitureTable.Row[] Catalog=>FurnitureTable.Data.Rows;
        internal int CatalogCount=>desk.kitchen?Catalog.Length:5;
        static bool IsStorage(int type)=>type>=FirstStorage && type<=15;
        static int Rank(int type)=>1+(type-5)/2;
        static bool Mobile(int type)=>type%2==0;
        static bool IsRack(int type)=>type>=5 && type<LooseTray;
        struct Delivery { public int type; public float due; }
        readonly System.Collections.Generic.Queue<Delivery> shipments=new System.Collections.Generic.Queue<Delivery>();
        string deliveryStatus="";
        void Ship()
        {
            if(dock || shipments.Count==0 || !desk || desk.day.Phase==DayPhase.Report) return;
            var next=shipments.Peek();
            if(Time.time<next.due) return;
            var supply=desk.GetComponent<SupplyPhone>();
            Vector3 point=supply.Point+Vector3.up*.34f;
            if(Physics.CheckBox(point,new Vector3(.43f,.33f,.38f),Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {deliveryStatus="입고 구역을 비워 주세요";return;}
            dock=FurnitureParcel.Deliver(this,next.type,Catalog[next.type].Name,point,supply.carton);
            supply.dockReserved=true;
            shipments.Dequeue();
            deliveryStatus="";
        }
        public string Receive(BoxInput player,FurnitureParcel box)
        {
            if(!box || box!=dock || !box.gameObject.activeInHierarchy || !CanEdit || Carrying) return "지금은 설치할 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 먼저 선택하세요";
            if(!box.Opened){box.Open();return "상자 개봉 완료 · 다시 좌클릭해서 가구 꺼내기";}
            if(box.kind==LooseTray || box.kind==ShopFixture.Basket)
            {
                var item=box.kind==LooseTray?desk.kitchen.EmptyTray(box.transform.position):
                    Instantiate(Catalog[box.kind].Model,box.transform.position,Quaternion.identity).GetComponent<CarryBox>();
                if(!player.GetComponent<FiveBoxInventory>().TryPickUp(item))
                {
                    Destroy(item.gameObject);
                    return "빈 슬롯을 선택하세요";
                }
                box.gameObject.SetActive(false);
                Destroy(box.gameObject);
                dock=null;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
                return item.kind==BoxKind.Basket?"장바구니 수령 · 거치대에 좌클릭으로 반납":"빈 쟁반 수령";
            }
            unpacking=true;
            box.gameObject.SetActive(false);
            BeginCarry(player,box.kind,null);
            return "";
        }
        internal int Cost(int i)=>Catalog[i].Price;
        internal string FurnitureName(int type)=>Catalog[type].Name;
        internal string PurchaseBlock(int type)
        {
            if(type<0 || type>=CatalogCount) return "취급하지 않는 상품";
            if(!Catalog[type].Model) return "프리팹 누락";
            if(desk.Reputation<Catalog[type].RequiredReputation) return $"평판 {Catalog[type].RequiredReputation}부터 구매 가능";
            return CanEdit ? "" : "영업 상태와 매장 이동 설정 확인";
        }
        internal int DeliveryCount=>shipments.Count+(dock?1:0);
        internal string DeliveryInfo=>dock ? dock.label+" 도착 · 입고 구역에서 수령" :
            shipments.Count==0 ? "가구 배송 대기 없음" :
            $"{Catalog[shipments.Peek().type].Name}  {Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))}초  ·  대기 {shipments.Count}건  {deliveryStatus}";
        internal void QueuePaid(int type,int count)
        {
            var due=Time.time+desk.GetComponent<SupplyPhone>().delay;
            for(int n=0;n<count;n++) shipments.Enqueue(new Delivery{type=type,due=due});
        }
        public void DrawFurniture(BoxBarUI ui)
        {
            ui.Label("Delivery","재료 입고 구역으로 배송됩니다. 좌클릭으로 개봉 후 다시 클릭해 꺼내세요.");
            for(int i=0;i<Mathf.Min(8,CatalogCount);i++)
            {
                ui.Label("Name"+i,$"{Catalog[i].Name}      {Cost(i):N0}원");
                if(ui.Button("Buy"+i,"구매 및 배송 요청")) OrderFurniture(i);
            }
            string info=dock?dock.label+" 도착 · 입고 구역에서 수령":shipments.Count==0?"배송 대기 없음":
                Catalog[shipments.Peek().type].Name+"  "+Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))+"초  "+deliveryStatus;
            ui.Label("Shipment",message+"\n"+info+"    대기 "+shipments.Count+"건");
        }
        internal void OrderFurniture(int i)
        {
            message=PurchaseBlock(i);
            if(message.Length>0) return;
            if(!desk.day.Spend(Cost(i))) message="잔액 부족";
            else
            {
                QueuePaid(i,1);
                message=Catalog[i].Name+" 주문 완료";
            }
        }
    }
}
