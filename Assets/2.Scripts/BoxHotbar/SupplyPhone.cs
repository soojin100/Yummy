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
        internal bool dockReserved;
        int quantity=1,pending;
        float arrival;
        string note="";
        public Vector3 Point=>dropPoint?dropPoint.position:new Vector3(-4,0,-2);
        void Update()
        {
            if(counter && counter.day && counter.day.Phase!=DayPhase.Report &&
                pending>0 && Time.time>=arrival) Deliver();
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
            var root=new GameObject("설기 재료 배송");
            root.transform.position=pos;
            var b=root.AddComponent<CarryBox>();
            root.GetComponent<BoxCollider>().size=new Vector3(.5f,.28f,.38f);
            b.ingredientCost=kitCost;
            b.SetContents("seolgi_kit","설기 재료팩",BoxKind.Ingredient,BoxStorage.Normal,BoxGrade.B,1);
            for(int i=0;i<2;i++)
            {
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.transform.SetParent(root.transform,false);
                o.transform.localScale=i==0?new Vector3(.5f,.28f,.38f):new Vector3(.075f,.284f,.385f);
                o.GetComponent<Collider>().enabled=false;
                var r=o.GetComponent<Renderer>();
                if(carton) r.sharedMaterial=carton;
                var props=new MaterialPropertyBlock();
                Color color=i==0?new Color(.7f,.38f,.16f):Color.white;
                props.SetColor("_BaseColor",color);props.SetColor("_Color",color);
                r.SetPropertyBlock(props);
            }
            pending--; arrival=Time.time+1;note="입고 구역에서 한 상자씩 수령하세요";
        }
        public void DrawTab()
        {
            GUI.Label(new Rect(30,35,640,35),"설기 재료팩    1팩 = 한 판 분량     "+kitCost.ToString("N0")+"원");
            if(GUI.Button(new Rect(30,90,72,44),"-")) quantity=Mathf.Max(1,quantity-1);
            GUI.Label(new Rect(137,102,80,30),quantity+"팩");
            if(GUI.Button(new Rect(210,90,72,44),"+")) quantity=Mathf.Min(10,quantity+1);
            if(pending>0) GUI.Label(new Rect(30,165,650,34),$"입고 대기 {pending}팩    남은 시간 {Mathf.Max(0,Mathf.CeilToInt(arrival-Time.time))}초");
            else if(GUI.Button(new Rect(30,165,330,48),$"발주하기    {(long)quantity*kitCost:N0}원")) Order();
            GUI.Label(new Rect(30,240,690,36),note);
            GUI.Label(new Rect(30,288,690,64),"입고 구역에서 한 상자씩 수령하세요.   오늘 발주액 "+counter.day.Purchases.ToString("N0")+"원");
        }
    }
}
