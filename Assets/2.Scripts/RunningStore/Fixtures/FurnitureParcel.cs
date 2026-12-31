using UnityEngine;
namespace Oisiku.Boxes
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FurnitureParcel : MonoBehaviour
    {
        public ShopLayout shop;
        public int kind;
        public string label;
        public bool Opened {get;private set;}
        public void Open()
        {
            if(Opened) return;
            Opened=true;
            foreach(Transform child in transform) child.gameObject.SetActive(false);
            var mat=GetComponentInChildren<Renderer>(true).sharedMaterial;
            DiningTable.Part(transform,Vector3.down*.24f,new Vector3(.84f,.16f,.72f),mat);
            for(int side=-1;side<=1;side+=2)
            {
                DiningTable.Part(transform,Vector3.right*.39f*side,new Vector3(.055f,.50f,.72f),mat);
                var flap=DiningTable.Part(transform,new Vector3(.49f*side,.31f,0),new Vector3(.25f,.03f,.70f),mat);
                flap.transform.localRotation=Quaternion.Euler(0,0,side*30);
            }
            DiningTable.Part(transform,Vector3.up*.08f,new Vector3(.63f,.42f,.58f),null);
            DiningTable.Part(transform,Vector3.up*.32f,new Vector3(.70f,.09f,.63f),mat);
        }
        public static FurnitureParcel Deliver(ShopLayout owner,int type,string title,Vector3 at,Material mat)
        {
            var p=new GameObject(title+" 배송").AddComponent<FurnitureParcel>();
            p.shop=owner;p.kind=type;p.label=title;
            p.transform.position=at;
            p.GetComponent<BoxCollider>().size=new Vector3(.84f,.64f,.72f);
            DiningTable.Part(p.transform,Vector3.zero,new Vector3(.84f,.64f,.72f),mat);
            foreach(int i in new[]{-1,1})
                DiningTable.Part(p.transform,Vector3.right*(.23f*i),new Vector3(.08f,.655f,.735f),null);
            var body=p.gameObject.AddComponent<Rigidbody>();
            owner.GetComponent<SupplyPhone>().ConfigureBox(body);
            return p;
        }
    }
}
