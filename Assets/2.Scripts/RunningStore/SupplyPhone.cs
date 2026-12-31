using UnityEngine;
namespace Oisiku.Boxes
{
    public sealed class SupplyPhone : MonoBehaviour
    {
        public TakeoutCounter counter;
        public Transform dropPoint;
        [Min(0)] public float delay=8;
        [Min(1)] public int kitCost=1680;
        public Material carton;
        [Header("바닥 상자 물리")]
        [Min(.1f)] public float boxMass=2f;
        [Min(0)] public float boxLinearDamping=1f,boxAngularDamping=3f;
        [Range(0,1)] public float boxFriction=.4f;
        PhysicsMaterial cardboard;
        internal void ConfigureBox(Rigidbody body)
        {
            body.mass=boxMass;
            body.linearDamping=boxLinearDamping;
            body.angularDamping=boxAngularDamping;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            if(!cardboard) cardboard=new PhysicsMaterial("Carton")
            {
                bounciness=0,bounceCombine=PhysicsMaterialCombine.Minimum
            };
            cardboard.dynamicFriction=cardboard.staticFriction=boxFriction;
            body.GetComponent<BoxCollider>().sharedMaterial=cardboard;
        }
        void OnDestroy(){if(cardboard) Destroy(cardboard);}
        internal StoreKitchen kitchen;
        readonly System.Collections.Generic.Queue<(RainbowBridge.RiceIngredientTable.Row row,float due)> orders=new();
        int page;
        internal int Queued=>orders.Count;
        internal string DeliveryNote=>note;
        internal string PendingText=>orders.Count==0 ? "재료 배송 대기 없음" :
            $"재료 {orders.Count}상자 대기  ·  {orders.Peek().row.Name}  {Mathf.Max(0,Mathf.CeilToInt(orders.Peek().due-Time.time))}초";
        internal void QueuePaid(RainbowBridge.RiceIngredientTable.Row row,int number)
        {
            for(int i=0;i<number;i++) orders.Enqueue((row,Time.time+delay));
            note=$"{row.Name} {number}상자 주문 완료";
        }
        internal bool Purchase(RainbowBridge.RiceIngredientTable.Row row,int number)
        {
            if(!kitchen || row==null || number<1 || number>10) return false;
            long cost=(long)number*IngredientContainer.Price(row);
            if(cost>int.MaxValue || !counter.day.Buy((int)cost))
            {
                note="잔액 또는 영업 상태를 확인하세요";
                return false;
            }
            QueuePaid(row,number);
            note+=$" · {cost:N0}원";
            return true;
        }
        internal bool dockReserved;
        int quantity=1,pending;
        float arrival;
        string note="";
        public Vector3 Point=>dropPoint?dropPoint.position:new Vector3(-4,0,-2);
        void Update()
        {
            if(counter && counter.day && counter.day.Phase!=DayPhase.Report &&
                Time.time>=arrival && (pending>0 || (orders.Count>0 && Time.time>=orders.Peek().due))) Deliver();
        }
        void Order()
        {

            long cost=(long)quantity*kitCost;
            if(pending>0 || cost>int.MaxValue || !counter.day.Buy((int)cost)){note="주문 불가 · 잔액과 영업 상태 확인";return;}
            pending=quantity;arrival=Time.time+delay;note="주문 완료";
        }
        void Deliver()
        {
            var pos=Point+Vector3.up*.16f;
            if(dockReserved || Physics.CheckBox(pos,new Vector3(.26f,.14f,.2f),Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {note="배송 위치를 비워 주세요";arrival=Time.time+1;return;}
            if(orders.Count>0)
            {
                var row=orders.Dequeue().row;
                var b=CreateCrate(row.Name+" 재료 상자",pos,Color.white,false);
                kitchen.Fill(b,row);
                b.PlaceDelivery(this);
                note=row.Name+" 도착 · 입고 구역에서 수령하세요";
            }
            else
            {
                var b=CreateCrate("설기 재료 배송",pos,Color.white);
                b.PlaceDelivery(this);
                b.ingredientCost=kitCost;
                b.SetContents("seolgi_kit","설기 재료팩",BoxKind.Ingredient,BoxStorage.Normal,BoxGrade.B,1);
                pending--;
                note="입고 구역에서 한 상자씩 수령하세요";
            }
            arrival=Time.time+1;
        }
        internal CarryBox CreateCrate(string title,Vector3 pos,Color tint,bool sealedBox=true)
        {
            var root=new GameObject(title);
            root.transform.position=pos;
            var b=root.AddComponent<CarryBox>();
            root.GetComponent<BoxCollider>().size=new Vector3(.5f,.28f,.38f);

            if(!sealedBox) return b;
            for(int i=0;i<2;i++)
            {
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.transform.SetParent(root.transform,false);
                o.transform.localScale=i==0?new Vector3(.5f,.28f,.38f):new Vector3(.075f,.284f,.385f);
                o.GetComponent<Collider>().enabled=false;
                var r=o.GetComponent<Renderer>();
                if(carton) r.sharedMaterial=carton;
                var props=new MaterialPropertyBlock();
                Color color=i==0?new Color(.7f,.38f,.16f):tint;
                props.SetColor("_BaseColor",color);props.SetColor("_Color",color);
                r.SetPropertyBlock(props);
            }
            return b;
        }
        void DrawIngredients(BoxBarUI ui)
        {
            var rows=kitchen.Ingredients;
            if(ui.Button("Minus","−")) quantity=Mathf.Max(1,quantity-1);
            if(ui.Button("Plus","+")) quantity=Mathf.Min(10,quantity+1);
            ui.Label("Count",quantity+"상자");
            ui.Label("Kit","재료 발주   ·   재료를 누르면 선택한 수량만큼 주문합니다");
            if(rows.Length>12 && ui.Button("Order","다음 페이지")) page=(page+1)%((rows.Length+11)/12);
            for(int i=0;i<12 && 12*page+i<rows.Length;i++)
            {
                var r=rows[12*page+i];
                int weight=r.PackGrams*IngredientContainer.Capacity;
                string temp=IngredientContainer.Temperature(IngredientContainer.Needs(r));
                if(ui.Button("Ingredient"+i,$"{r.Name}   {temp}\n{weight:N0}g × {quantity}   {quantity*IngredientContainer.Price(r):N0}원"))
                    Purchase(r,quantity);
            }
            ui.Label("Pending",orders.Count==0?"배송 대기 없음":
                $"배송 대기 {orders.Count}상자  ·  {orders.Peek().row.Name}   {Mathf.Max(0,Mathf.CeilToInt(orders.Peek().due-Time.time))}초");
            ui.Label("Note",note);
            ui.Label("Purchases",$"1상자 = 8팩   ·   입고 구역을 비우면 순서대로 도착합니다    오늘 발주액 {counter.day.Purchases:N0}원");
        }
        public void DrawTab(BoxBarUI ui)
        {
            if(kitchen)
            {
                DrawIngredients(ui);
                return;
            }
            int unit=kitCost;
            ui.Label("Kit","설기 재료팩    1팩 = 한 판 분량     "+unit.ToString("N0")+"원");
            if(ui.Button("Minus","-")) quantity=Mathf.Max(1,quantity-1);
            ui.Label("Count",quantity+"팩");
            if(ui.Button("Plus","+")) quantity=Mathf.Min(10,quantity+1);
            if(pending>0) ui.Label("Pending",$"입고 대기 {pending}팩    남은 시간 {Mathf.Max(0,Mathf.CeilToInt(arrival-Time.time))}초");
            else if(ui.Button("Order",$"발주하기    {(long)quantity*unit:N0}원")) Order();
            ui.Label("Note",note);
            ui.Label("Purchases","입고 구역에서 한 상자씩 수령하세요.   오늘 발주액 "+counter.day.Purchases.ToString("N0")+"원");
        }
    }
}
