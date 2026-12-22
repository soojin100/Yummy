using UnityEngine;
namespace Oisiku.Boxes
{
    // 손님이 집은 네 조각을 손 -> 계산대 -> 장바구니로 옮긴다.
    public sealed class CheckoutTray : MonoBehaviour
    {
        public Vector3 handOffset=new Vector3(0,.93f,.41f);
        DisplaySlot.Ticket ticket;
        Transform desk;
        GameObject basket,board;
        CheckoutPiece[] pieces;
        static GameObject Block(Transform parent,Vector3 pos,Vector3 size,Material mat,Color color)
        {
            var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
            o.transform.SetParent(parent,false);
            o.transform.localPosition=pos;o.transform.localScale=size;
            o.GetComponent<Collider>().enabled=false;
            var r=o.GetComponent<Renderer>();
            if(mat) r.sharedMaterial=mat;
            var props=new MaterialPropertyBlock();
            props.SetColor("_BaseColor",color);props.SetColor("_Color",color);
            r.SetPropertyBlock(props);
            return o;
        }
        Vector3 Grid(int i)=>new Vector3((i%2-.5f)*.19f,0,(i/2-.5f)*.18f);
        public void Carry(DisplaySlot.Ticket t)
        {
            ticket=t;
            pieces=new CheckoutPiece[t.amount];
            var s=t.shelf;
            var color=s.ItemId=="mugwort"?new Color(.44f,.7f,.32f):s.ItemId=="berry"?
                new Color(1,.55f,.65f):s.ItemId=="ice"?new Color(.55f,.85f,1):new Color(1,.95f,.8f);
            Material mat=s.pieces!=null && s.pieces.Length>0 && s.pieces[0]?s.pieces[0].sharedMaterial:null;
            board=Block(transform,handOffset-Vector3.up*.064f,new Vector3(.44f,.03f,.405f),mat,new Color(.58f,.34f,.16f));
            for(int i=0;i<pieces.Length;i++)
            {
                var o=Block(transform,handOffset+Grid(i),new Vector3(.17f,.095f,.16f),mat,color);
                var piece=o.AddComponent<CheckoutPiece>();piece.tray=this;piece.index=i;pieces[i]=piece;
            }
        }
        public void Present(TakeoutCounter till)
        {
            if(ticket==null || ticket.OnCounter) return;
            if(board) Destroy(board);
            desk=till.transform;ticket.Present();
            var mat=pieces[0].GetComponent<Renderer>().sharedMaterial;
            basket=new GameObject("Shopping basket");
            basket.transform.SetParent(desk,false);
            basket.transform.localPosition=till.basketPoint;
            Color wood=new Color(.76f,.46f,.19f);
            Block(basket.transform,Vector3.zero,new Vector3(.49f,.03f,.44f),mat,wood);
            foreach(int side in new[]{-1,1})
            {
                Block(basket.transform,new Vector3(side*.235f,.055f,0),new Vector3(.02f,.11f,.44f),mat,wood);
                Block(basket.transform,new Vector3(0,.055f,side*.21f),new Vector3(.48f,.11f,.02f),mat,wood);
            }
            foreach(var p in pieces)
            {
                p.transform.SetParent(desk,false);
                p.transform.localPosition=till.productPoint+Grid(p.index);
                p.GetComponent<Collider>().enabled=true;
            }
        }
        internal void Pack(CheckoutPiece p)
        {
            if(!basket || !desk || p.transform.parent!=desk || !ticket.PackOne()) return;
            p.GetComponent<Collider>().enabled=false;
            p.transform.SetParent(basket.transform,false);
            p.transform.localPosition=Grid(ticket.Packed-1)+Vector3.up*.065f;
        }
        internal void PackNext()
        {
            if(pieces==null || !desk) return;
            foreach(var p in pieces) if(p && p.transform.parent==desk){Pack(p);return;}
        }
        public void TakeBasket()
        {
            if(!basket) return;
            basket.transform.SetParent(transform,false);
            basket.transform.localPosition=handOffset;
        }
        public void Clear()
        {
            if(pieces!=null) foreach(var p in pieces) if(p){p.gameObject.SetActive(false);Destroy(p.gameObject);}
            if(board) Destroy(board);
            if(basket) Destroy(basket);
            pieces=null;ticket=null;
        }
        void OnDestroy()=>Clear();
    }
}
