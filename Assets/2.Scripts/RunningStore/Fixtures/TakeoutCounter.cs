using System.Collections.Generic;
using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed class TakeoutCounter : MonoBehaviour
    {
        public Transform entrance, exit, first, shelfRoot, customerModel;
        public WasteBin waste;
        public Vector3 productPoint=new Vector3(0,.975f,-.52f);
        internal StoreKitchen kitchen;
        public Transform basketRack,returns;
        public Vector3 basketPoint=new Vector3(0,.94f,.52f);
        string Packing=>Ready && line[0].DineIn?$"매장 식사   {line[0].Order.total}원   E 계산":Ready?$"포장 {line[0].Order.Packed}/{line[0].Order.amount}    합계 {line[0].Order.Subtotal:N0}원    "+
            (line[0].Order.Complete?"E  계산":"떡을 좌클릭해 담기"):"";
        [Min(1)] public float interval=30;
        [Min(.1f)] public float speed=1.8f;
        [Min(.7f)] public float spacing=.95f;
        [Min(1)] public int maxGuests=3;
        public Font font;
        public DayManager day;
        public StorePricing pricing;
        public CustomerManager customers;
        public StoreNavigation navigation;
        public long Revenue=>day.Revenue;
        public int Sales=>day.Sales;
        public int Reputation=>day.Reputation;
        public long Balance=>day.Balance;
        internal bool InUse=>cashier || line.Count>0 || basketRunner;
        public bool Serving=>cashier && day.Phase!=DayPhase.Report;
        public bool open=>day && day.Phase==DayPhase.Open;
        readonly List<CustomerController> line=new List<CustomerController>();
        BoxInput cashier,operatorPlayer;
        int change;
        string feedback,problem;
        bool Ready=>line.Count>0 && line[0] && line[0].Ready;
        public string Hint=>problem??(day.Phase==DayPhase.Preparation?"E  영업 시작":
            Ready?Packing:day.Status+"   대기 "+line.Count+"명");
        T Resolve<T>(T component) where T:Component
        {
            if(component) return component;
            var existing=GetComponent<T>();
            return existing?existing:gameObject.AddComponent<T>();
        }
        internal Transform FindRack(Vector3 from,bool stocked)
        {
            Transform best=null;
            float cost=float.PositiveInfinity;
            foreach(var f in FindObjectsByType<ShopFixture>(FindObjectsSortMode.None))
            {
                if(!f.IsBasket || f.gameObject.scene!=gameObject.scene) continue;
                int count=f.GetComponentsInChildren<CarryBox>().Length;
                if(stocked && count==0) continue;
                float score=(from-f.Access).sqrMagnitude+(stocked?0:count*12f);
                if(score>=cost) continue;
                best=f.transform;cost=score;
            }
            if(!best && basketRack && basketRack.gameObject.activeInHierarchy && !basketRack.GetComponent<ShopFixture>())
                return basketRack;
            return best;
        }
        internal CarryBox Borrow(Transform guest,Transform rack=null)
        {
            if(!rack) rack=FindRack(guest.position,true);
            if(!rack || !rack.gameObject.activeInHierarchy) return null;
            var baskets=rack.GetComponentsInChildren<CarryBox>();
            if(baskets.Length==0) return null;
            var basket=baskets[baskets.Length-1];
            if(basket) basket.MoveBasket(guest,new Vector3(0,.85f,.41f),false);
            return basket;
        }
        internal StoreWorker basketRunner;
        internal Vector3 QueueStart => FurnitureAccess.Point(transform,first.position);
        internal Vector3 BasketPickup => FurnitureAccess.Point(transform,returns.position-returns.right*.65f,FurnitureAccess.Role.Pickup);
        internal Vector3 BasketDrop => DropPoint(basketRack);
        internal static Vector3 DropPoint(Transform rack)=>FurnitureAccess.Point(rack,rack.position+rack.forward*.83f-Vector3.up*.75f);
        internal bool NeedsPacking => Ready && !line[0].DineIn && !line[0].Order.Complete;
        internal void ReturnBasket(CarryBox basket,bool atTill,Transform rack=null)
        {
            if(!atTill && (!rack || !rack.gameObject.activeInHierarchy))
                rack=FindRack(basket.transform.position,false);
            atTill|=!rack;
            var parent=atTill?returns:rack;
            if(!parent || !basket) return;
            basket.MoveBasket(parent,Vector3.up*(.085f*parent.GetComponentsInChildren<CarryBox>().Length),true);
        }
        void Awake()
        {
            day=Resolve(day);
            pricing=Resolve(pricing);
            var tablet=Resolve(GetComponent<PriceTablet>());
            tablet.counter=this;
            tablet.layout=Resolve(GetComponent<ShopLayout>());
            tablet.layout.desk=this;
            tablet.staff=Resolve(GetComponent<ShopStaff>());
            tablet.staff.desk=this;
            pricing.Discover(shelfRoot);
            customers=Resolve(customers);
            navigation=Resolve(navigation);
            var phone=Resolve(GetComponent<SupplyPhone>());
            phone.counter=this;
            if(!phone.carton)
            {
                var r=GetComponentInChildren<Renderer>();
                if(r) phone.carton=r.sharedMaterial;
            }
            if(!font) font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},16);
        }
        void Start()
        {
            // 이전 데모의 계산대는 오른쪽 벽에 붙어 있어 양쪽 공간을 확보한다.
            if(first && transform.position==new Vector3(5,0,2.7f) && first.position==new Vector3(3.85f,0,2.7f))
            {
                transform.position=new Vector3(3.8f,0,2.1f);
                first.position=new Vector3(2.6f,0,2.1f);
            }
            // Preserve the authored offsets when the register is repositioned or rotated.
            if(first && !first.IsChildOf(transform)) first.SetParent(transform,true);
            if(returns && !returns.IsChildOf(transform)) returns.SetParent(transform,true);
            var staff=GetComponent<ShopStaff>();
            if(staff && staff.cashierPoint && !staff.cashierPoint.IsChildOf(transform))
                staff.cashierPoint.SetParent(transform,true);
            if(!entrance || !exit || !first || !shelfRoot || !customerModel) problem="계산대의 위치 및 손님 모델 연결 필요";
            else if(!navigation.Build()) problem="NavMesh 생성 실패";
            else if(!UnityEngine.AI.NavMesh.SamplePosition(entrance.position,out var hit,.7f,UnityEngine.AI.NavMesh.AllAreas))
                problem="손님 입구를 NavMesh 위에 놓으세요";
            if(problem!=null) Debug.LogError(problem,this);
        }
        public void Use(BoxInput player)
        {
            if(problem!=null || cashier) return;
            if(day.Phase==DayPhase.Preparation){operatorPlayer=player;day.Begin();return;}
            if(!Ready || !line[0].Order.Complete) return;
            change=0;feedback="";
            Focus(player);
        }
        void Focus(BoxInput player)
        {
            cashier=player;
            if(player){player.atCounter=true;player.blocked=true;}
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void Finish()
        {
            if(!cashier) return;
            cashier.atCounter=false;cashier.blocked=false;cashier.skipClickFrame=Time.frameCount;
            cashier=null;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        }
        internal void Join(CustomerController guest)=>line.Add(guest);
        // HUD 주문 티켓용 — 현재 대기열에 들어온 주문들을 메뉴(레시피)로, 큐 순서대로 반환.
        internal System.Collections.Generic.List<Oisiku.RiceCakeTable.Row> OrderedRows()
        {
            var rows=new System.Collections.Generic.List<Oisiku.RiceCakeTable.Row>();
            foreach(var g in line)
            {
                if(!g || g.Order==null || !g.Order.Open) continue;
                var slot=g.Order.shelf;
                if(!slot || !slot.pricing) continue;
                var row=slot.pricing.Recipe(slot.ItemId);
                if(row!=null) rows.Add(row);
            }
            return rows;
        }
        // HUD 주문 티켓 배지용 — 맨 앞(서빙 중) 주문의 포장 진행("2/5") 또는 매장식사 표시. 없으면 null.
        internal string FrontPackBadge()
        {
            if(!Ready || line.Count==0) return null;
            var g=line[0];
            if(!g || g.Order==null) return null;
            return g.DineIn ? "매장" : $"{g.Order.Packed}/{g.Order.amount}";
        }
        internal int Position(CustomerController guest)=>line.IndexOf(guest);
        internal bool IsServing(CustomerController guest)=>Serving && line.Count>0 && line[0]==guest;
        internal void Unlink(CustomerController guest)
        {
            if(IsServing(guest)) Finish();
            line.Remove(guest);
        }
        void OnDisable()
        {
            Finish();
            if(customers) customers.ResetGuests();
            line.Clear();
        }
        void Update()
        {
            if(problem!=null) return;
            if(!kitchen || !kitchen.Busy || day.Phase!=DayPhase.Closing)
                day.Tick(Time.deltaTime,customers.Count,waste?waste.Loss:0,waste?waste.Discarded:0,waste?waste.Ingredients:0);
            if(day.Phase==DayPhase.Report)
            {
                if(!cashier) Focus(operatorPlayer);
                return;
            }
            customers.SpawnIfDue(this,day);
        }
        internal bool StaffStep()
        {
            if(cashier || !Ready) return false;
            var g=line[0];
            if(!g.Order.Complete)
            {
                if(!g.DineIn) g.GetComponent<CheckoutTray>()?.PackNext();
                return false;
            }
            if(!day.Pay(g.Order,g.Order.Change)) return false;
            // 추가: 과제D — 결제 완료 연출(월드스페이스 플로팅 텍스트). 2D Payment 패널은 그대로 유지.
            PaymentFloatText.Show(g.transform.position+Vector3.up*1.6f,g.Order.total,font);
            g.Leave(true);return true;
        }
        void Pay()
        {
            if(!Ready || !line[0].Order.Complete) return;
            var guest=line[0];
            if(change!=guest.Order.Change){feedback="거스름돈을 다시 확인하세요";return;}
            if(!day.Pay(guest.Order,change)){Finish();return;}
            // 추가: 과제D — 결제 완료 연출(월드스페이스 플로팅 텍스트). 2D Payment 패널은 그대로 유지.
            PaymentFloatText.Show(guest.transform.position+Vector3.up*1.6f,guest.Order.total,font);
            guest.Leave(true);
        }
        internal void RefreshUI(BoxBarUI ui)
        {
            ui.Label("Status",Balance.ToString("N0"));
            ui.Label("Reputation",PriceTablet.ReputationStars(Reputation));
            bool report=day.Phase==DayPhase.Report;
            ui.Panel("Report",report);
            ui.Panel("Payment",!report && cashier && Ready);
            if(report)
            {
                ui.Label("Summary",string.Join("\n\n",new[]{
                    $"Day {day.Day}    영업 마감 정산",
                    $"방문 {day.Visits}명    결제 {Sales}건    미구매 {day.Visits-Sales}명   가격 포기 {day.PriceExits}명",
                    $"판매 {day.Pieces}조각    폐기 {day.Discarded}조각 + 재료 {day.IngredientWaste}팩",
                    $"재료 발주   {day.Purchases:N0}원    현금 증감   {day.CashFlow:N0}원",
                    $"매출   {Revenue:N0}원",
                    $"판매 원가   {day.SoldCost:N0}원",
                    $"폐기 원가   {day.WasteCost:N0}원",
                    $"가구·확장   {day.Investment:N0}원    채용·퇴직금   {day.Hiring:N0}원",
                    $"급여   {day.Wages:N0}원",
                    $"순이익   {day.Profit:N0}원     보유 자금   {Balance:N0}원",
                    $"오늘 평판 {day.TodayPoints:+0;-0;0}     누적 평판 {Reputation} {PriceTablet.ReputationStars(Reputation)}"}));
                if(ui.Button("NextDay","다음 날 준비"))
                {
                    day.NextDay();customers.ResetGuests();Finish();
                }
            }
            else if(cashier && Ready)
            {
                var t=line[0].Order;
                ui.Label("Receipt",$"{t.label}   {t.total:N0}원\n받은 돈 {t.Tender:N0}원   거스름돈 {t.Change}원   선택 {change}원");
                foreach(int n in new[]{500,100,50,10})
                    if(ui.Button("Coin"+n,n+"원")) change=Mathf.Min(2000,change+n);
                ui.Label("Feedback",feedback);
                if(ui.Button("Reset","다시 세기")){change=0;feedback="";}
                if(ui.Button("Pay","거스름돈 건네기")) Pay();
                if(ui.Button("Exit","계산대에서 나오기")) Finish();
            }
        }
    }
}
