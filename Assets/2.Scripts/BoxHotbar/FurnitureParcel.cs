using UnityEngine;
namespace Oisiku.Boxes
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class FurnitureParcel : MonoBehaviour
    {
        public ShopLayout shop;
        public int kind;
        public string label;
        public static FurnitureParcel Deliver(ShopLayout owner,int type,string title,Vector3 at,Material mat)
        {
            var p=new GameObject(title+" 배송").AddComponent<FurnitureParcel>();
            p.shop=owner;p.kind=type;p.label=title;
            p.transform.position=at;
            p.GetComponent<BoxCollider>().size=new Vector3(.84f,.64f,.72f);
            DiningTable.Part(p.transform,Vector3.zero,new Vector3(.84f,.64f,.72f),mat);
            foreach(int i in new[]{-1,1})
                DiningTable.Part(p.transform,Vector3.right*(.23f*i),new Vector3(.08f,.655f,.735f),null);
            return p;
        }
    }
}
