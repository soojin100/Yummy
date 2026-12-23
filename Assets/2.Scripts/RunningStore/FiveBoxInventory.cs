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

        internal bool RemoveHeld(CarryBox box)
        {
            if(!box || Held!=box) return false;
            slots[Selected]=null;
            return true;
        }

        // G는 앞쪽 지지면을 찾고 R은 카메라 정면에서 발사한다.
        public bool TryRelease(Camera view,bool launch)
        {
            var box=Held;
            if(!box || box.kind==BoxKind.Basket || !view) return false;
            var shape=box.GetComponent<BoxCollider>();
            if(!shape || shape.isTrigger) return false;
            Vector3 scale=box.transform.localScale;
            Vector3 ext=Vector3.Scale(shape.size,new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z)))*.5f;
            Vector3 origin=view.transform.position;
            Vector3 flat=Vector3.ProjectOnPlane(view.transform.forward,Vector3.up);
            if(flat.sqrMagnitude<.001f) flat=transform.forward;
            flat.Normalize();
            Quaternion rot=Quaternion.LookRotation(flat);
            Vector3 dir=launch?view.transform.forward:flat;
            float reach=Mathf.Max(releaseDistance,.6f);
            Vector3 center=origin+dir*reach;
            const int mask=Physics.AllLayers;
            const QueryTriggerInteraction ignore=QueryTriggerInteraction.Ignore;
            foreach(var c in Physics.OverlapBox(origin,ext,rot,mask,ignore))
                if(!c.transform.IsChildOf(transform)) return false;
            foreach(var h in Physics.BoxCastAll(origin,ext,dir,rot,reach,mask,ignore))
                if(!h.collider.transform.IsChildOf(transform)) return false;
            if(!launch)
            {
                if(!Physics.BoxCast(center,ext,Vector3.down,out var floor,rot,4f,mask,ignore)
                    || floor.normal.y<.7f || floor.collider.transform.IsChildOf(transform)) return false;
                center+=Vector3.down*(floor.distance-.025f);
            }
            if(Physics.CheckBox(center,ext,rot,mask,ignore)) return false;
            slots[Selected]=null;
            box.Release(center-rot*Vector3.Scale(shape.center,scale),rot,launch?dir*throwSpeed:Vector3.zero);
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
