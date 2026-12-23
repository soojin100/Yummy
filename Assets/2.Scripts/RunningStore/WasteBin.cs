using UnityEngine;
namespace Oisiku.Boxes
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WasteBin : MonoBehaviour
    {
        [Min(0)] public int unitCost=70;
        public int Ingredients {get;private set;}
        public int Discarded {get;private set;}
        public int BoxesDiscarded {get;private set;}
        public long Loss {get;private set;}
        public bool Accepts(CarryBox b)=>b && b.kind!=BoxKind.Basket && !b.Disposed;
        public bool Discard(CarryBox b)
        {
            if(!Accepts(b)) return false;
            if(b.Owner && !b.Owner.RemoveHeld(b)) return false;
            if(b.kind==BoxKind.Ingredient) Ingredients+=b.Quantity;
            else Discarded+=b.Quantity;
            if(!b.single) BoxesDiscarded++;
            Loss+=(long)b.Quantity*(b.kind==BoxKind.Ingredient?b.ingredientCost:unitCost);
            b.DisposeBox();
            return true;
        }
    }
}
