using UnityEngine;

namespace Oisiku.Boxes
{
    public enum BoxGrade { F, C, B, A, S }
    public enum BoxStorage { Normal, Refrigerated, Frozen }
    public enum BoxKind { Food, Ingredient, Basket }

    // 한 오브젝트가 상자 하나다. 슬롯을 바꿔도 내용물은 이 인스턴스에 남는다.
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class CarryBox : MonoBehaviour
    {
        public string itemId="rice_001";
        public string itemName="백설기";
        public BoxKind kind;
        [Min(0)] public int ingredientCost=1680;
        public BoxStorage storage;
        public BoxGrade grade=BoxGrade.B;
        [SerializeField,Min(0)] int quantity=24;
        public int Quantity => quantity;
        public bool CanDisplay => kind==BoxKind.Food && grade!=BoxGrade.F && quantity>0;
        public bool single;
        internal IngredientContainer ingredients;
        internal CakeTray tray;
        internal void MoveBasket(Transform parent,Vector3 offset,bool pickup)
        {
            Owner=null;
            transform.SetParent(parent,false);
            transform.localPosition=offset;
            transform.localRotation=Quaternion.identity;
            GetComponent<BoxCollider>().enabled=pickup;
        }
        public string Label => ingredients?ingredients.Label:kind==BoxKind.Basket?"장바구니":single?itemName+" 1개": quantity==0 ? (tray!=null?"빈 쟁반":"빈 상자") :
            (tray!=null?"쟁반 · ":"") +
            itemName + (kind==BoxKind.Food ? " "+grade+"급" : "") + " × "+quantity;
        public FiveBoxInventory Owner {get; private set;}
        public BoxStand Stand {get; private set;}
        Collider[] colliders;
        bool[] enabledBefore;
        Rigidbody body;
        public bool Disposed {get; private set;}
        internal void DisposeBox()
        {
            Disposed=true;
            Owner=null;
            if(Stand) Stand.Clear(this);
            Stand=null;
            quantity=0;
            gameObject.SetActive(false);
            if(Application.isPlaying) Destroy(gameObject);
        }

        internal void Release(Vector3 position,Quaternion rotation,Vector3 velocity)
        {
            Owner=null;
            Stand=null;
            transform.SetParent(null,false);
            transform.SetPositionAndRotation(position,rotation);
            for(int i=0;i<colliders.Length;i++)
                if(colliders[i]) colliders[i].enabled=enabledBefore[i];
            if(!body) body=gameObject.AddComponent<Rigidbody>();
            body.isKinematic=false;
            body.useGravity=true;
            body.detectCollisions=true;
            body.constraints=RigidbodyConstraints.None;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            body.interpolation=RigidbodyInterpolation.Interpolate;
            body.angularVelocity=Vector3.zero;
#if UNITY_6000_0_OR_NEWER
            body.linearVelocity=velocity;
#else
            body.velocity=velocity;
#endif
            body.WakeUp();
        }

        void Freeze()
        {
            body=GetComponent<Rigidbody>();
            if(!body) return;
            body.collisionDetectionMode=CollisionDetectionMode.Discrete;
            body.interpolation=RigidbodyInterpolation.None;
            body.isKinematic=true;
        }

        public void SetContents(string id,string title,BoxKind type,BoxStorage keep,BoxGrade quality,int count)
        {
            itemId=id; itemName=title; kind=type; storage=keep; grade=quality;
            quantity=Mathf.Max(0,count);
            tray?.Refresh(this);
        }

        public bool TryRemove(int amount)
        {
            if(amount<=0 || amount>quantity) return false;
            quantity-=amount;
            tray?.Refresh(this);
            return true;
        }

        internal void Carry(FiveBoxInventory owner,Transform hand)
        {
            if(Stand) Stand.Clear(this);
            Stand=null;
            Owner=owner;
            colliders=GetComponentsInChildren<Collider>(true);
            enabledBefore=new bool[colliders.Length];
            for(int i=0;i<colliders.Length;i++)
            {
                enabledBefore[i]=colliders[i].enabled;
                colliders[i].enabled=false;
            }
            Freeze();
            transform.SetParent(hand,false);
            transform.localPosition=Vector3.zero;
            transform.localRotation=Quaternion.identity;
        }

        internal void Put(BoxStand stand)
        {
            Owner=null;
            Stand=stand;
            transform.SetParent(stand.anchor,false);
            transform.localPosition=Vector3.zero;
            transform.localRotation=Quaternion.identity;
            if(colliders!=null)
                for(int i=0;i<colliders.Length;i++)
                    if(colliders[i]) colliders[i].enabled=enabledBefore[i];
            Freeze();
            gameObject.SetActive(true);
        }
    }
}
