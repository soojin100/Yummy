using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    [DefaultExecutionOrder(-80)]
    public sealed class TrayRack : MonoBehaviour
    {
        public bool mobile;
        [Range(1,3)] public int tier=1;
        [Min(0)] public int startingTrays;
        BoxStand[] levels;
        internal BoxStand[] Levels => levels;
        internal Component Driver { get; private set; }
        internal float StaffAvailableAt { get; private set; }
        internal void PlayerHandled() => StaffAvailableAt=Time.time+4;
        internal Vector3 Handle => transform.position-transform.forward*.77f;
        internal Vector3 Parking { get; private set; }
        internal Quaternion ParkRotation { get; private set; }
        NavMeshObstacle obstacle;
        readonly Collider[] hits = new Collider[48];

        internal void SetParking()
        {
            Parking=transform.position;
            ParkRotation=transform.rotation;
        }

        internal bool Claim(Component driver)
        {
            if(!mobile || Driver || Reserved) return false;
            Driver=driver;
            obstacle.enabled=false;
            return true;
        }

        internal void ReleaseDriver(Component driver)
        {
            if(Driver!=driver) return;
            if(driver is BoxInput) PlayerHandled();
            Driver=null;
            if(obstacle) obstacle.enabled=true;
        }

        internal bool ClearAt(Vector3 point,Quaternion rotation)
        {
            var size=Size(true,tier);
            size.y=Mathf.Max(.98f,size.y);
            int count=Physics.OverlapBoxNonAlloc(point+Vector3.up*(size.y*.5f+.025f),
                size*.5f, hits,rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            if(count==hits.Length) return false;
            for(int i=0;i<count;i++)
            {
                var t=hits[i].transform;
                if(t.IsChildOf(transform) || (Driver && t.IsChildOf(Driver.transform))) continue;
                return false;
            }
            return true;
        }
        public int Capacity => (mobile ? 2 : 4)*tier;
        public static Vector3 Size(bool wheels,int rank) =>
            new Vector3(.68f, .36f + (wheels ? .38f : .45f)*rank,.52f);
        public bool Loaded => System.Array.Exists(levels,s=>s.Occupant);
        public bool Reserved => System.Array.Exists(levels,s=>s.reservedBy);
        public Vector3 Access => transform.position+transform.forward*.95f;

        void Start()
        {
            if(levels!=null) return;
            var kitchen=FindFirstObjectByType<StoreKitchen>();
            Build(kitchen.Carton);
            for(int i=0;i<Mathf.Min(Capacity,startingTrays);i++)
                levels[i].TryPlace(kitchen.EmptyTray(transform.position));
        }

        internal void Build(Material metal)
        {
            var size=Size(mobile,tier);
            var collider=gameObject.AddComponent<BoxCollider>();
            if(mobile) size.y=Mathf.Max(.98f,size.y);
            collider.size=size;
            collider.center=Vector3.up*size.y*.5f;
            if(mobile)
            {
                SetParking();
                obstacle=gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape=NavMeshObstacleShape.Box;
                obstacle.center=collider.center;
                obstacle.size=size;
            }
            Frame(transform,metal,mobile,tier);
            levels=new BoxStand[Capacity];
            for(int i=0;i<Capacity;i++)
            {
                var slot=new GameObject("Tray "+(i+1)).AddComponent<BoxStand>();
                slot.transform.SetParent(transform,false);
                slot.transform.localPosition=Vector3.up*Height(mobile,i);
                slot.anchor=slot.transform;
                slot.rack=this;
                levels[i]=slot;
            }
        }

        static float Height(bool wheels,int index) => .22f+index*(wheels ? .19f : .1125f);
        internal static void Frame(Transform root,Material mat,bool wheels,int rank)
        {
            float top=Size(wheels,rank).y-.025f;
            float bottom=wheels ? .13f : .03f;
            var steel=new Color(.56f,.63f,.68f);
            var edge=new Color(.27f,.34f,.39f);
            void Beam(Vector3 pos,Vector3 scale,Color tint) =>
                CheckoutTray.Block(root,pos,scale,mat,tint).name="Frame";
            foreach(int x in new[]{-1,1})
            {
                foreach(int z in new[]{-1,1})
                {
                    var corner=new Vector3(.3f*x,0,.21f*z);
                    Beam(corner+Vector3.up*(top+bottom)/2,new Vector3(.035f,top-bottom,.035f),steel);
                    Beam(corner+Vector3.up*bottom,new Vector3(.052f,.06f,.052f),edge);
                    if(!wheels) continue;
                    var wheel=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    wheel.name="Caster";
                    wheel.transform.SetParent(root,false);
                    wheel.transform.localPosition=corner+Vector3.up*.058f;
                    wheel.transform.localRotation=Quaternion.Euler(0,0,90);
                    wheel.transform.localScale=new Vector3(.116f,.024f,.116f);
                    wheel.GetComponent<Collider>().enabled=false;
                    var r=wheel.GetComponent<Renderer>();
                    r.sharedMaterial=mat;
                    var color=new MaterialPropertyBlock();
                    color.SetColor("_BaseColor",Color.black);
                    color.SetColor("_Color",Color.black);
                    r.SetPropertyBlock(color);
                }
                for(int i=0;i<(wheels?2:4)*rank;i++)
                    Beam(new Vector3(x*.264f,Height(wheels,i)-.009f,0),new Vector3(.084f,.018f,.43f),steel);
                foreach(float y in new[]{bottom,top})
                {
                    Beam(new Vector3(0,y,.21f*x),new Vector3(.63f,.038f,.036f),edge);
                    Beam(new Vector3(.30f*x,y,0),new Vector3(.036f,.038f,.44f),edge);
                }
            }
            if(wheels)
            {
                float grip=Mathf.Max(.94f,top);
                foreach(int side in new[]{-1,1})
                    Beam(new Vector3(side*.29f,(grip+bottom)/2,-.24f),new Vector3(.026f,grip-bottom,.026f),steel);
                Beam(new Vector3(0,grip,-.24f),new Vector3(.62f,.045f,.045f),new Color(.12f,.46f,.43f));
            }
        }

        internal BoxStand Select(Vector3 point,bool placing)
        {
            float best=float.MaxValue;
            BoxStand match=null;
            foreach(var slot in levels)
            {
                if(slot.reservedBy || (placing ? slot.Occupant!=null : !slot.Occupant)) continue;
                float delta=Mathf.Abs(point.y-slot.transform.position.y-.035f);
                if(delta<best){best=delta;match=slot;}
            }
            return match;
        }
    }
}
