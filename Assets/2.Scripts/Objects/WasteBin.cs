using UnityEngine;
namespace Oisiku.Boxes.Legacy
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WasteBin : MonoBehaviour
    {
        [Min(0)] public int unitCost=70;
        public int Discarded {get;private set;}
        public int BoxesDiscarded {get;private set;}
        public long Loss {get;private set;}
        public bool Accepts(CarryBox b)=>b && !b.Disposed &&
            (b.Quantity==0 || b.kind==BoxKind.Food);
        public bool Discard(CarryBox b)
        {
            if(!Accepts(b)) return false;
            if(b.Owner && !b.Owner.RemoveHeld(b)) return false;
            Discarded+=b.Quantity;
            BoxesDiscarded++;
            Loss+=(long)b.Quantity*unitCost;
            b.DisposeBox();
            return true;
        }
    }
}
