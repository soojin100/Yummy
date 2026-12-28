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
        internal void Spoil(int loss)
        {
            Ingredients++;
            Loss+=loss;
        }
        public bool Accepts(CarryBox b)=>b && b.kind!=BoxKind.Basket && !b.Disposed && (b.tray==null || b.Quantity>0);
        public bool Discard(CarryBox b)
        {
            if(!Accepts(b)) return false;
            if(b.tray==null && b.Owner && !b.Owner.RemoveHeld(b)) return false;
            if(b.kind==BoxKind.Ingredient) Ingredients+=b.Quantity;
            else Discarded+=b.Quantity;
            if(!b.single && b.tray==null) BoxesDiscarded++;
            var prices=FindFirstObjectByType<StorePricing>();
            var recipe=prices?prices.Recipe(b.itemId):null;
            Loss+=b.ingredients?b.ingredients.Value:b.kind==BoxKind.Ingredient?(long)b.Quantity*b.ingredientCost:
                (long)decimal.Round(b.Quantity*(recipe?.PieceCost??unitCost),0,System.MidpointRounding.AwayFromZero);
            if(b.tray!=null) b.TryRemove(b.Quantity);
            else b.DisposeBox();
            return true;
        }
    }
}
