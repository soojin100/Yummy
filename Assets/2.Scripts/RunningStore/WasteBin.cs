using UnityEngine;
namespace Oisiku.Boxes
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WasteBin : MonoBehaviour
    {
        [Min(0)] public int unitCost=70;
        [Tooltip("폐기함 윗면 위로 상자를 감지하는 높이 (m)")]
        [Range(.01f,.08f)] public float openingHeight=.03f;
        BoxCollider shell;
        internal WasteBin account;
        // The counter reads one cumulative ledger even when several bins are installed.
        internal void TransferAccount(WasteBin next,TakeoutCounter counter)
        {
            if(counter.waste!=this) return;
            next.account=null;
            next.Ingredients+=Ingredients;
            next.Discarded+=Discarded;
            next.BoxesDiscarded+=BoxesDiscarded;
            next.Loss+=Loss;
            counter.waste=next;
            foreach(var bin in FindObjectsByType<WasteBin>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(bin.account==this) bin.account=next;
        }

        void Awake()
        {
            shell=GetComponent<BoxCollider>();
            float height=openingHeight/Mathf.Max(.001f,Mathf.Abs(transform.lossyScale.y));
            var lip=gameObject.AddComponent<BoxCollider>();
            lip.isTrigger=true;
            lip.size=new Vector3(shell.size.x,height,shell.size.z);
            lip.center=shell.center+Vector3.up*((shell.size.y+height)*.5f);
        }
        public int Ingredients {get;private set;}
        public int Discarded {get;private set;}
        public int BoxesDiscarded {get;private set;}
        public long Loss {get;private set;}
        internal void Spoil(int loss)
        {
            Ingredients++;
            Loss+=loss;
        }
        // The bin is a solid prop. Only contact on its upper face represents the opening.
        internal Vector3 Opening
        {
            get
            {
                return transform.TransformPoint(shell.center+Vector3.up*(shell.size.y*.5f));
            }
        }

        void OnTriggerEnter(Collider other)=>CheckOpening(other.attachedRigidbody);

        // Fast throws can cross the thin trigger between physics steps.
        void OnCollisionEnter(Collision collision)
        {
            for(int i=0;i<collision.contactCount;i++)
            {
                var contact=collision.GetContact(i);
                if(Mathf.Abs(Vector3.Dot(contact.normal,transform.up))<.75f) continue;
                CheckOpening(collision.rigidbody);
                return;
            }
        }

        void CheckOpening(Rigidbody body)
        {
            if(!isActiveAndEnabled || !body || body.isKinematic ||
                !body.TryGetComponent<CarryBox>(out var box) || !box.IsLooseCarton || box.Deck) return;
            // The overlap already checks the footprint. A corner is enough.
            if(Vector3.Dot(body.worldCenterOfMass-Opening,transform.up)>=0) Discard(box);
        }

        public bool Accepts(CarryBox b)=>b && b.kind!=BoxKind.Basket && !b.Disposed && (b.tray==null || b.Quantity>0);
        public bool Discard(CarryBox b)
        {
            if(account) return account.Discard(b);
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
