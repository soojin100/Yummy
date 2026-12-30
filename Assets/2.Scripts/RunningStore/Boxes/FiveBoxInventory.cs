using UnityEngine;
namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class FiveBoxInventory : MonoBehaviour
    {
        public const int Capacity=5;
        public Transform handPoint;
        readonly CarryBox[] slots=new CarryBox[Capacity];
        internal sealed class Furniture
        {
            public ShopLayout layout;
            public int type;
            public string label;
            public Transform original;
        }
        internal readonly Furniture[] furniture=new Furniture[Capacity];
        internal Furniture SelectedFurniture=>furniture[Selected];
        public bool Occupied=>Held || SelectedFurniture!=null;
        public int Selected {get;private set;}
        public CarryBox Held => slots[Selected];
        public CarryBox At(int index) => index>=0 && index<Capacity ? slots[index] : null;

        public void Select(int index)
        {
            if(index<0 || index>=Capacity) return;
            Selected=index;
            for(int i=0;i<Capacity;i++)
                if(slots[i]) slots[i].gameObject.SetActive(i==index);
        }

        public bool TryPickUp(CarryBox box)
        {
            if(!handPoint || !box || box.Disposed || box.Owner || !box.gameObject.activeInHierarchy) return false;
            if(box.Stand && box.Stand.Covered) return false;
            if(box.Stand && box.Stand.reservedBy && box.Stand.reservedBy!=this) return false;
            int index=Selected;
            if(Occupied) return false;
            slots[index]=box;
            box.Carry(this,handPoint);
            Select(index);
            return true;
        }

        [Min(.6f)] public float releaseDistance=.9f;
        [Min(1f)] public float throwSpeed=7f;

        internal void ForgetSpoiled(CarryBox box)
        {
            for(int i=0;i<Capacity;i++) if(slots[i]==box) slots[i]=null;
        }
        internal bool RemoveHeld(CarryBox box)
        {
            if(!box || Held!=box) return false;
            slots[Selected]=null;
            return true;
        }

        // G starts at the held carton, R follows the aim direction.
        public bool TryRelease(Camera view,bool launch)
        {
            var box=Held;
            if(!box || box.kind==BoxKind.Basket || !view) return false;
            var shape=box.GetComponent<BoxCollider>();
            if(!shape || shape.isTrigger) return false;
            Vector3 scale=box.transform.localScale;
            Vector3 ext=Vector3.Scale(shape.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)))*.5f;
            var origin=view.transform.position;
            var flat=Vector3.ProjectOnPlane(view.transform.forward,Vector3.up);
            if(flat.sqrMagnitude<.001f) flat=transform.forward;
            flat.Normalize();
            var rot=Quaternion.LookRotation(flat);
            const int mask=Physics.AllLayers;
            const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
            float reach=Mathf.Max(releaseDistance,.6f);
            WasteBin bin=null;
            if(launch && box.IsCarton && Physics.Raycast(origin,view.transform.forward,
                out var aim,4f,mask,ignore)) bin=aim.collider.GetComponentInParent<WasteBin>();

            var dir=launch && !bin ? view.transform.forward : flat;
            if(bin) reach=Mathf.Min(reach,.65f);
            var center=origin+dir*reach;
            if(!launch)
            {
                if(box.IsCarton)
                {
                    center=box.transform.TransformPoint(shape.center);
                    // Looking straight down can put the hand inside the player's capsule.
                    float radius=TryGetComponent<CharacterController>(out var controller) ? controller.radius : .3f;
                    float minimum=radius+ext.z+.06f;
                    center+=flat*Mathf.Max(0,minimum-Vector3.Dot(center-origin,flat));
                }
                // Keep the actual release height unless a support intersects the carton.
                var probe=center;
                probe.y=Mathf.Max(origin.y+.22f,center.y);
                if(!Physics.BoxCast(probe,ext,Vector3.down,out var floor,rot,4.5f,mask,ignore)
                    || floor.normal.y<.7f || floor.collider.transform.IsChildOf(transform)) return false;
                float restY=probe.y-floor.distance;
                if(box.IsCarton && center.y<restY && floor.collider.TryGetComponent<TrayRack>(out var deck) && deck.mobile)
                {
                    // A downward view can put the virtual hand inside the cart's front edge.
                    var local=deck.transform.InverseTransformPoint(center);
                    local.x=Mathf.Clamp(local.x,-.18f,.18f);
                    local.z=Mathf.Clamp(local.z,-.14f,.14f);
                    center=deck.transform.TransformPoint(local);
                }
                center.y=box.IsCarton ? Mathf.Max(center.y,restY+.035f) : restY+.025f;
                origin.y=center.y;
                if(box.IsCarton)
                {
                    reach=Vector3.Distance(center,origin);
                    dir=(center-origin).normalized;
                }
            }

            foreach(var c in Physics.OverlapBox(origin,ext,rot,mask,ignore))
                if(!c.transform.IsChildOf(transform)) return false;
            foreach(var h in Physics.BoxCastAll(origin,ext,dir,rot,reach,mask,ignore))
                if(!h.collider.transform.IsChildOf(transform)) return false;
            if(Physics.CheckBox(center,ext,rot,mask,ignore)) return false;
            slots[Selected]=null;
            box.Release(center-rot*Vector3.Scale(shape.center,scale),rot,launch?dir*throwSpeed:Vector3.zero);
            if(bin)
            {
                // Aim for the rim, without bypassing physical collisions along the trajectory.
                var body=box.GetComponent<Rigidbody>();
                var delta=bin.Opening+Vector3.up*ext.y-center;
                float t=Mathf.Clamp(Vector3.ProjectOnPlane(delta,Vector3.up).magnitude/throwSpeed,.20f,.65f);
                body.linearVelocity=delta*(1f/t+.5f*body.linearDamping)-Physics.gravity*(t*.5f);
            }
            return true;
        }

        public bool TryPlace(BoxStand stand)
        {
            if(!stand || !Held || Held.single || Held.kind==BoxKind.Basket || !stand.FromHand(Held,this)) return false;
            slots[Selected]=null;
            return true;
        }
    }
}
