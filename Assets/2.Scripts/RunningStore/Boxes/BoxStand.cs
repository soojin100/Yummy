using UnityEngine;
namespace Oisiku.Boxes
{
    [DisallowMultipleComponent]
    public sealed class BoxStand : MonoBehaviour
    {
        public Transform anchor;
        internal TrayRack rack;
        public ShopFixture fixture;
        public BoxStand below,above;
        internal bool Covered=>above && above.Occupant;
        internal bool CanStack=>!Occupant && (!below || (below.Occupant && !below.reservedBy));
        bool Accepts(CarryBox box)=> !fixture || (CanStack && box.IsCarton);
        [SerializeField] CarryBox initialBox;
        public CarryBox Occupant {get; private set;}
        internal FiveBoxInventory reservedBy;
        void Start()
        {
            if(initialBox && !TryPlace(initialBox))
                Debug.LogWarning("시작 상자 또는 Anchor 설정을 확인하세요.",this);
        }
        internal void Clear(CarryBox box) { if(Occupant==box) Occupant=null; }
        public bool TryPlace(CarryBox box)
        {
            if(reservedBy || !box || (rack && box.tray==null) || !Accepts(box) || box.Disposed || !anchor || Occupant || box.Owner || box.Stand) return false;
            Occupant=box;
            box.Put(this);
            return true;
        }
        internal bool FromHand(CarryBox box,FiveBoxInventory inventory)
        {
            if(!box || (rack && box.tray==null) || !Accepts(box) || box.Disposed || !anchor || Occupant || box.Owner!=inventory || (reservedBy && reservedBy!=inventory)) return false;
            Occupant=box;
            box.Put(this);
            return true;
        }
    }
}
