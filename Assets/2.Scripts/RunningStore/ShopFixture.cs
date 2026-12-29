using UnityEngine;

namespace Oisiku.Boxes
{
    // Purchased and scene furniture share the same catalogue ids and footprint.
    [DisallowMultipleComponent]
    public sealed class ShopFixture : MonoBehaviour
    {
        public const int BasketStand=16, Basket=17, FirstStation=20;
        public int id;
        public Vector3 size;
        public BoxStand[] slots=System.Array.Empty<BoxStand>();
        public Transform worktop;
        internal static readonly System.Collections.Generic.HashSet<ShopFixture> Stations=new();
        void OnEnable(){if(IsKitchen) Stations.Add(this);}
        void OnDisable()=>Stations.Remove(this);
        internal StoreWorker cook;
        internal bool IsBasket => id==BasketStand;
        internal bool IsKitchen => id>=FirstStation;
        internal bool IsShelf => slots.Length!=0;
        internal Vector3 Access => FurnitureAccess.Point(transform,transform.position);
        internal bool Loaded => IsBasket ? GetComponentInChildren<CarryBox>(true) :
            System.Array.Exists(slots,x=>x.Occupant);
        internal bool Reserved => cook || System.Array.Exists(slots,x=>x.reservedBy || (x.Occupant && x.Occupant.ingredients && x.Occupant.ingredients.worker));
        internal CarryBox TopBasket()
        {
            for(int i=transform.childCount-1;i>=0;i--)
                if(transform.GetChild(i).TryGetComponent<CarryBox>(out var box) && box.kind==BoxKind.Basket) return box;
            return null;
        }
        internal BoxStand Select(Vector3 point,bool placing)
        {
            BoxStand best=null;
            float distance=float.PositiveInfinity;
            foreach(var slot in slots)
            {
                if(slot.reservedBy || (placing ? !slot.CanStack : !slot.Occupant || slot.Covered)) continue;
                float d=(slot.anchor.position-point).sqrMagnitude;
                if(d>=distance) continue;
                distance=d;best=slot;
            }
            return best;
        }

        // Keep the original minigame references, tools and camera anchors together.
        // Only the contents swap. Slots, navigation and placement stay with the base.
        internal void ExchangeWorktop(ShopFixture other)
        {
            if(this==other) return;
            var a=transform.GetChild(0);
            var b=other.transform.GetChild(0);
            a.SetParent(other.transform,false);
            b.SetParent(transform,false);
            (worktop,other.worktop)=(other.worktop,worktop);
        }
    }
}
