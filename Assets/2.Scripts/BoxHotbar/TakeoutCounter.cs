using System.Collections.Generic;
using UnityEngine;

namespace Oisiku.Boxes
{
    public sealed class TakeoutCounter : MonoBehaviour
    {
        public Transform entrance, exit, first, shelfRoot, customerModel;
        public WasteBin waste;
        public Vector3 productPoint=new Vector3(0,.975f,-.52f);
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
                var tray=g.GetComponent<CheckoutTray>();
                if(tray && !g.DineIn)
                {
                    if(!g.Order.OnCounter) tray.Present(this);
                    tray.PackNext();
                }
                return false;
            }
            if(!day.Pay(g.Order,g.Order.Change)) return false;
            g.Leave(true);return true;
        }
        void Pay()
        {
            if(!Ready || !line[0].Order.Complete) return;
            var guest=line[0];
            if(change!=guest.Order.Change){feedback="거스름돈을 다시 확인하세요";return;}
            if(!day.Pay(guest.Order,change)){Finish();return;}
            guest.Leave(true);
        }
        void Report(float width,float height)
        {
            GUILayout.BeginArea(new Rect(width/2-220,height/2-195,440,390),GUI.skin.window);
            GUILayout.Label($"Day {day.Day}    영업 마감 정산");
            GUILayout.Space(12);
            GUILayout.Label($"방문 {day.Visits}명    결제 {Sales}건    미구매 {day.Visits-Sales}명   가격 포기 {day.PriceExits}명");
            GUILayout.Label($"판매 {day.Pieces}조각    폐기 {day.Discarded}조각 + 재료 {day.IngredientWaste}팩");
            GUILayout.Space(12);
            GUILayout.Label($"재료 발주   {day.Purchases:N0}원    현금 증감   {day.CashFlow:N0}원");
            GUILayout.Label($"매출   {Revenue:N0}원");
            GUILayout.Label($"판매 원가   {day.SoldCost:N0}원");
            GUILayout.Label($"폐기 원가   {day.WasteCost:N0}원");
            GUILayout.Label($"가구·확장   {day.Investment:N0}원    채용비   {day.Hiring:N0}원");
            GUILayout.Label($"급여   {day.Wages:N0}원");
            GUILayout.Space(10);
            GUILayout.Label($"순이익   {day.Profit:N0}원     보유 자금   {Balance:N0}원");
            GUILayout.Label($"오늘 평판 +{day.TodayPoints}     누적 평판 {Reputation}");
            GUILayout.Space(16);
            if(GUILayout.Button("다음 날 준비",GUILayout.Height(40)))
            {
                day.NextDay();customers.ResetGuests();Finish();
            }
            GUILayout.EndArea();
        }
        void OnGUI()
        {
            var old=GUI.matrix;
            var f=GUI.skin.font;
            if(font) GUI.skin.font=font;
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/860f,Screen.height/500f));
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            GUI.Box(new Rect(10,10,840,30),$"Day {day.Day}   {day.Clock}   {day.Status}    보유 {Balance:N0}원    매출 {Revenue:N0}원    평판 {Reputation}    매장 {customers.Count}명    대기 {line.Count}명    T 태블릿");
            if(Ready && !cashier) GUI.Box(new Rect(10,43,520,32),Packing);
            if(day.Phase==DayPhase.Report) Report(Screen.width/scale,Screen.height/scale);
            else if(cashier && Ready)
            {
                var t=line[0].Order;
                GUILayout.BeginArea(new Rect(Screen.width/scale/2-220,Screen.height/scale/2-130,440,260),GUI.skin.window);
                GUILayout.Label(t.label+"     "+t.total+"원");
                GUILayout.Label("받은 돈 "+t.Tender.ToString("N0")+"원     돌려줄 돈 "+t.Change+"원     선택 "+change+"원");
                GUILayout.BeginHorizontal();
                foreach(int n in new[]{500,100,50,10})
                    if(GUILayout.Button(n+"원",GUILayout.Height(52))) change=Mathf.Min(2000,change+n);
                GUILayout.EndHorizontal();
                GUILayout.Label(feedback);
                if(GUILayout.Button("다시 세기")) {change=0;feedback="";}
                if(GUILayout.Button("거스름돈 건네기",GUILayout.Height(36))) Pay();
                if(GUILayout.Button("계산대에서 나오기")) Finish();
                GUILayout.EndArea();
            }
            GUI.skin.font=f;GUI.matrix=old;
        }
    }
}
