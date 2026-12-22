using UnityEngine;
using UnityEditor;
namespace Oisiku.Boxes
{
    public static class DisplayChecks
    {
        static void Check(bool ok,string title)
        {
            if(!ok) throw new System.Exception("검사 실패 "+title);
        }
        [MenuItem("Tools/Oisiku/Check Display")]
        public static void Run()
        {
            var root=new GameObject("Temporary display checks");
            try
            {
                var shelf=root.AddComponent<DisplaySlot>();
                var box=new GameObject("F box").AddComponent<CarryBox>(); box.transform.SetParent(root.transform);
                var bin=root.AddComponent<WasteBin>();
                box.grade=BoxGrade.F;
                Check(!shelf.MoveOne(box,false) && bin.Discard(box) && bin.Loss==1680 && !bin.Discard(box),"F급 폐기");
                box=new GameObject("Second box").AddComponent<CarryBox>(); box.transform.SetParent(root.transform);
                box.SetContents("white","백설기",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,24);
                shelf.storage=BoxStorage.Frozen;
                Check(!shelf.MoveOne(box,false) && box.Quantity==24,"보관 제한");
                shelf.storage=BoxStorage.Normal;
                for(int i=0;i<24;i++) Check(shelf.MoveOne(box,false),"진열");
                Check(box.Quantity==0 && shelf.Count==24,"수량 보존");
                var ticket=shelf.Reserve(4);
                Check(shelf.Count==20 && !ticket.PackOne(),"진열대에서 집기");
                ticket.Present();
                for(int i=1;i<=4;i++) Check(ticket.PackOne() && ticket.Subtotal==165*i,"포장 합산");
                Check(!ticket.PackOne(),"과포장 방지");
                Check(ticket!=null && ticket.total==660 && ticket.Commit() && !ticket.Commit() && shelf.Count==20,"결제");
                var pending=shelf.Reserve(4);
                Check(shelf.Reserve(17)==null,"중복 예약 방지");
                for(int i=0;i<16;i++) Check(shelf.MoveOne(box,true),"회수");
                Check(!shelf.MoveOne(box,true) && shelf.Count==0,"예약 보호");
                pending.Present(); pending.PackOne(); pending.Cancel(); pending.Cancel();
                Check(shelf.Available==4 && shelf.MoveOne(box,true),"취소 복원");
                box.grade=BoxGrade.S;
                Check(!shelf.MoveOne(box,false),"등급 분리");
                var bag=root.AddComponent<FiveBoxInventory>();
                bag.handPoint=root.transform;
                Check(bag.TryPickUp(box) && bin.Discard(box) && !bag.Held &&
                    bin.Discarded==41 && bin.BoxesDiscarded==2 && bin.Loss==2870,"일반 떡 상자 폐기");
                var empty=new GameObject("Empty").AddComponent<CarryBox>();
                empty.transform.SetParent(root.transform);
                empty.TryRemove(24);
                Check(bag.TryPickUp(empty) && bin.Discard(empty) && !bag.Held &&
                    bin.BoxesDiscarded==3 && bin.Discarded==41 && bin.Loss==2870,"빈 상자 폐기");
                var kit=new GameObject("Ingredient").AddComponent<CarryBox>();
                kit.transform.SetParent(root.transform);
                kit.SetContents("seolgi_kit","설기 재료",BoxKind.Ingredient,BoxStorage.Normal,BoxGrade.B,1);
                Check(bag.TryPickUp(kit) && bin.Discard(kit) && !bag.Held && bin.Ingredients==1 &&
                    bin.Discarded==41 && bin.Loss==4550,"재료 원가");
                Debug.Log("진열, 회수, 폐기, 예약, 결제 검사 통과");
            }
            finally {Object.DestroyImmediate(root);}
        }
    }
}
