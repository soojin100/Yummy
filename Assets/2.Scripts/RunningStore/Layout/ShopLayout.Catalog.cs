using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        readonly string[] names={"상온 진열대","냉장 진열대","냉동 진열대","상자 거치대","식탁 + 의자",
            "쟁반 거치대 4칸","운반대 2칸","쟁반 거치대 8칸","운반대 4칸","쟁반 거치대 12칸","운반대 6칸","빈 쟁반"};
        static readonly int[] rackUnlock={0,100,100,250,250,500,0};
        static readonly int[] rackCost={3000,5000,6500,9500,11000,16000,500};
        const int LooseTray=11;
        static int Rank(int type)=>1+(type-5)/2;
        static bool Mobile(int type)=>type%2==0;
        static bool IsRack(int type)=>type>=5 && type<LooseTray;
        int Offer(int type)
        {
            while(type+2<LooseTray && peak>=rackUnlock[type+2-5]) type+=2;
            return type;
        }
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
            dock=FurnitureParcel.Deliver(this,next.type,names[next.type],point,supply.carton);
            supply.dockReserved=true;
            shipments.Dequeue();
            deliveryStatus="";
        }
        public string Receive(BoxInput player,FurnitureParcel box)
        {
            if(!box || box!=dock || !box.gameObject.activeInHierarchy || !CanEdit || Carrying) return "지금은 설치할 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 먼저 선택하세요";
            if(!box.Opened){box.Open();return "상자 개봉 완료 · 다시 좌클릭해서 가구 꺼내기";}
            if(box.kind==LooseTray)
            {
                var tray=desk.kitchen.EmptyTray(box.transform.position);
                if(!player.GetComponent<FiveBoxInventory>().TryPickUp(tray))
                {
                    Destroy(tray.gameObject);
                    return "빈 슬롯을 선택하세요";
                }
                box.gameObject.SetActive(false);
                Destroy(box.gameObject);
                dock=null;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
                return "빈 쟁반 수령";
            }
            unpacking=true;
            box.gameObject.SetActive(false);
            BeginCarry(player,box.kind,null);
            return "";
        }
        int Cost(int i)=>i>=5?rackCost[i-5]:i==4?diningPrice:prices[i];
        public void DrawFurniture(BoxBarUI ui)
        {
            ui.Label("Delivery","재료 입고 구역으로 배송됩니다. 좌클릭으로 개봉 후 다시 클릭해 꺼내세요.");
            for(int i=0;i<(desk.kitchen?8:5);i++)
            {
                int type=i==7?LooseTray:i>=5?Offer(i):i;
                int need=type>=5?rackUnlock[type-5]:0;
                string action=peak<need?$"평판 {need}에 해금":
                    IsRack(type) && Rank(type)<3?$"구매  ·  다음 단계 평판 {rackUnlock[type-3]}":"구매 및 배송 요청";
                ui.Label("Name"+i,$"{names[type]}      {Cost(type):N0}원");
                if(ui.Button("Buy"+i,action)) OrderFurniture(type);
            }
            string info=dock?dock.label+" 도착 · 입고 구역에서 수령":shipments.Count==0?"배송 대기 없음":
                names[shipments.Peek().type]+"  "+Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))+"초  "+deliveryStatus;
            ui.Label("Shipment",message+"\n"+info+"    대기 "+shipments.Count+"건");
        }
        internal void OrderFurniture(int i)
        {
            var supply=desk.GetComponent<SupplyPhone>();
            if(i<0 || i>=names.Length || (i>=5 && (!desk.kitchen || peak<rackUnlock[i-5])))
            {message="해금 평판을 확인하세요";return;}
            if(!CanEdit) message="영업 상태와 실시간 NavMesh 설정 확인";
            else if(!desk.day.Spend(Cost(i))) message="잔액 부족";
            else
            {
                shipments.Enqueue(new Delivery{type=i,due=Time.time+supply.delay});
                message=names[i]+" 주문 완료";
            }
        }
    }
}
