using System.Collections.Generic;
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
        internal Vector3 HandleOffset => FurnitureAccess.Offset(transform,Vector3.back*.77f);
        internal Vector3 Handle => targetPoint+targetRotation*HandleOffset;
        internal Vector3 Parking { get; private set; }
        internal Quaternion ParkRotation { get; private set; }
        NavMeshObstacle obstacle;
        BoxCollider frame;
        readonly Collider[] hits = new Collider[64];
        Rigidbody chassis;
        Vector3 targetPoint;
        Quaternion targetRotation;
        bool followingPath;
        readonly List<CarryBox> cargo = new();

        internal void SetParking()
        {
            Parking=transform.position;
            ParkRotation=transform.rotation;
            targetPoint=Parking;
            targetRotation=ParkRotation;
            if(chassis)
            {
                chassis.position=Parking;
                chassis.rotation=ParkRotation;
            }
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

        internal void Secure(CarryBox box,CarryBox support=null)
        {
            if(!mobile || !chassis || !box.IsLooseCarton || box.Deck) return;
            var bounds=box.GetComponent<BoxCollider>().bounds;
            float surface=support ? support.GetComponent<BoxCollider>().bounds.max.y :
                chassis.position.y+frame.size.y;
            if(Mathf.Abs(bounds.min.y-surface)>.06f) return;
            var local=Quaternion.Inverse(chassis.rotation)*(bounds.center-chassis.position);
            if(Mathf.Abs(local.x)>frame.size.x*.5f || Mathf.Abs(local.z)>frame.size.z*.5f) return;
            box.LockToDeck(this,support,chassis.position,chassis.rotation,surface-bounds.min.y+.002f);
            cargo.Add(box);
        }

        internal void Unload(CarryBox box)
        {
            cargo.Remove(box);
            // Removing the bottom box must not leave a floating stack.
            for(int i=cargo.Count-1;i>=0;i--)
                if(cargo[i].Support==box) cargo[i].UnlockDeck(true);
        }

        void OnDestroy()
        {
            while(cargo.Count>0)
            {
                var box=cargo[cargo.Count-1];
                cargo.RemoveAt(cargo.Count-1);
                if(box) box.UnlockDeck(true);
            }
        }

        bool Clear(BoxCollider shape,Vector3 point,Quaternion rotation,bool navigating)
        {
            var center=point+rotation*Vector3.Scale(shape.center,shape.transform.lossyScale);
            var half=Vector3.Scale(shape.size,shape.transform.lossyScale)*.5f;
            if(shape==frame){center.y+=.015f;half.y-=.015f;}
            int count=Physics.OverlapBoxNonAlloc(center,half,hits,rotation,
                Physics.AllLayers,QueryTriggerInteraction.Ignore);
            if(count==hits.Length) return false;
            for(int i=0;i<count;i++)
            {
                var hit=hits[i];
                if(hit.transform.IsChildOf(transform) || (Driver && hit.transform.IsChildOf(Driver.transform))) continue;
                var box=hit.GetComponentInParent<CarryBox>();
                if(box && box.Deck==this) continue;
                var other=hit.attachedRigidbody;
                if(other && !other.isKinematic && ((box && box.IsLooseCarton) || hit.GetComponent<FurnitureParcel>()))
                {
                    // Let PhysX resolve off-centre contact. Limit penetration if a carton is pinned.
                    if(Physics.ComputePenetration(shape,point,rotation,hit,other.position,other.rotation,
                        out _,out float depth) && depth>.075f)
                    {
                        var current=shape.attachedRigidbody;
                        if(!Physics.ComputePenetration(shape,current.position,current.rotation,hit,
                            other.position,other.rotation,out _,out float previous) || depth>previous) return false;
                    }
                    continue;
                }
                if(navigating && shape==frame && !box && !hit.GetComponentInParent<TrayRack>()) continue;
                return false;
            }
            return true;
        }

        bool CanRoll(Vector3 point,Quaternion rotation,bool navigating)
        {
            if(!Clear(frame,point,rotation,navigating)) return false;
            foreach(var box in cargo)
                if(!Clear(box.GetComponent<BoxCollider>(),point+rotation*box.DeckOffset,
                    rotation*box.DeckRotation,false)) return false;
            return true;
        }

        internal bool TryMove(Vector3 point,Quaternion rotation,bool navigating=false)
        {
            if(!chassis || !CanRoll(point,rotation,navigating)) return false;
            targetPoint=point;
            targetRotation=rotation;
            followingPath=navigating;
            return true;
        }

        // Input and NavMesh supply targets in Update. Only physics advances the chassis.
        void FixedUpdate()
        {
            if(!chassis || (chassis.position==targetPoint && chassis.rotation==targetRotation)) return;
            float dt=Time.fixedDeltaTime;
            var point=Vector3.MoveTowards(chassis.position,targetPoint,Mathf.Min(.055f,dt*2.6f));
            var rotation=Quaternion.RotateTowards(chassis.rotation,targetRotation,dt*360f);
            if(!CanRoll(point,rotation,followingPath))
            {
                targetPoint=chassis.position;
                targetRotation=chassis.rotation;
                return;
            }
            chassis.MovePosition(point);
            chassis.MoveRotation(rotation);
            foreach(var box in cargo) box.FollowDeck(point,rotation);
        }

        public int Capacity => (mobile ? 2 : 4)*tier;
        public static Vector3 Size(bool wheels,int rank) =>
            new Vector3(.68f, .36f + (wheels ? .38f : .45f)*rank,.52f);
        public bool Loaded => System.Array.Exists(levels,s=>s.Occupant);
        public bool Reserved => System.Array.Exists(levels,s=>s.reservedBy);
        public Vector3 Access => FurnitureAccess.Point(transform,transform.position+transform.forward*.95f);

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
            var collider=frame=gameObject.AddComponent<BoxCollider>();
            if(mobile) size.y=Mathf.Max(.98f,size.y);
            collider.size=size;
            collider.center=Vector3.up*size.y*.5f;
            if(mobile)
            {
                chassis=gameObject.AddComponent<Rigidbody>();
                chassis.isKinematic=true;
                chassis.useGravity=false;
                chassis.interpolation=RigidbodyInterpolation.Interpolate;
                chassis.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                SetParking();
                obstacle=gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape=NavMeshObstacleShape.Box;
                obstacle.center=collider.center;
                obstacle.size=size;
            }
            if(!transform.Find("Frame")) Frame(transform,metal,mobile,tier);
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
            float height=Size(wheels,rank).y;
            if(wheels) height=Mathf.Max(.98f,height);
            float top=height-.025f;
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
                Beam(Vector3.up*(height-.012f),new Vector3(.68f,.024f,.52f),steel);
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
