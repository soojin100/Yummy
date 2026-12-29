using UnityEngine;
namespace Oisiku.Boxes
{
    public sealed class DiningTable : MonoBehaviour
    {
        public Transform chair;
        public Material wood;
        public Vector3 Seat=>FurnitureAccess.Point(transform,transform.position-transform.forward*1.12f);
        public Vector3 Service=>FurnitureAccess.Point(transform,transform.position+transform.forward*1.12f,FurnitureAccess.Role.Service);
        public CustomerController Guest {get;private set;}
        public Component Runner {get;private set;}
        public bool Dirty {get;private set;}
        public bool Eating {get;private set;}
        public bool Free=>!Guest && !Dirty && !Runner;
        public bool Waiting=>Guest && Guest.State==VisitState.Seated && Guest.Order!=null && !Eating;
        public string Hint=>Dirty?"E   식탁 정리":Eating?"식사 중":Waiting?Guest.Order.label+"   "+(Runner?"서빙 중":"진열대에서 E로 수령"):Guest?"착석 중":"빈 식탁";
        GameObject plate;
        public static GameObject Part(Transform parent,Vector3 pos,Vector3 scale,Material mat)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.GetComponent<Collider>().enabled=false;
            g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localScale=scale;
            if(mat) g.GetComponent<Renderer>().sharedMaterial=mat;
            return g;
        }
        public static Transform Create(Material mat)
        {
            var t=new GameObject("Dining set").AddComponent<DiningTable>();t.wood=mat;
            var hit=t.gameObject.AddComponent<BoxCollider>();hit.center=Vector3.up*.4f;hit.size=new Vector3(1.15f,.8f,.86f);
            t.chair=Frame(t.transform,mat);
            return t.transform;
        }
        internal static Transform Frame(Transform parent,Material mat)
        {
            Part(parent,Vector3.up*.75f,new Vector3(1.15f,.1f,.86f),mat);
            Part(parent,Vector3.up*.36f,new Vector3(.24f,.72f,.24f),mat);
            var seat=Part(parent,new Vector3(0,.42f,-1.12f),new Vector3(.55f,.1f,.5f),mat).transform;
            Part(parent,new Vector3(0,.22f,-1.12f),new Vector3(.2f,.44f,.2f),mat);
            Part(parent,new Vector3(0,.69f,-1.36f),new Vector3(.55f,.59f,.08f),mat);
            return seat;
        }
        public bool Claim(CustomerController customer)
        {
            if(!customer || !Free) return false;
            Guest=customer;return true;
        }
        public bool Assign(Component runner)
        {
            if(!runner || Runner || (!Dirty && !Waiting)) return false;
            Runner=runner;return true;
        }
        public void Release(Component runner){if(Runner==runner) Runner=null;}
        public bool Finish(Component runner)
        {
            if(Runner!=runner) return false;
            Runner=null;
            if(Dirty){Dirty=false;if(plate) Destroy(plate);return true;}
            if(!Waiting) return false;
            Eating=true;
            plate=Part(transform,new Vector3(0,.822f,0),new Vector3(.51f,.04f,.4f),wood);
            var s=Guest.Order.shelf;
            for(int i=0;i<4;i++)
            {
                var cake=Part(transform,new Vector3((i%2-.5f)*.2f,.89f,(i/2-.5f)*.16f),new Vector3(.16f,.09f,.14f),
                    s.pieces!=null && s.pieces.Length>0 && s.pieces[0]?s.pieces[0].sharedMaterial:wood);
                cake.name="Meal";
            }
            Guest.Served();return true;
        }
        public void Vacate(CustomerController guest)
        {
            if(Guest!=guest) return;
            if(Eating)
            {
                Dirty=true;
                foreach(Transform t in transform) if(t.name=="Meal") Destroy(t.gameObject);
            }
            Eating=false;Guest=null;Runner=null;
        }
    }
}
