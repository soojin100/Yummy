using UnityEngine;

namespace Oisiku.Boxes.Legacy
{
    // 한 구역에 한 상품과 한 등급만 진열한다.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DisplaySlot : MonoBehaviour
    {
        public BoxStorage storage;
        [Min(1)] public int capacity=24;
        public Renderer[] pieces;
        public Transform visitPoint;
        [SerializeField] int count;
        [SerializeField] string itemId, productName;
        [SerializeField] BoxGrade grade;
        public int Count=>count;
        public int Reserved {get;private set;}
        public int Available=>count-Reserved;
        public string ProductName=>productName;
        public string ItemId=>itemId;
        public BoxGrade Grade=>grade;
        public int Price=>grade==BoxGrade.S?225:grade==BoxGrade.A?195:grade==BoxGrade.B?165:grade==BoxGrade.C?150:0;
        public string Label=>(storage==BoxStorage.Normal?"상온":storage==BoxStorage.Frozen?"냉동":"냉장")+
            (count>0?"  "+productName+" "+grade+"급":"")+"  "+count+"/"+capacity+
            (Reserved>0?"  예약 "+Reserved:"");
        void OnEnable()=>Refresh();
        public string Error(CarryBox box,bool recover)
        {
            if(!box) return "상자를 선택하세요";
            if(recover)
            {
                if(Available<1) return "회수 가능한 떡이 없습니다";
                if(box.Quantity>=24) return "상자가 가득 찼습니다";
                if(box.Quantity==0) return null;
            }
            else
            {
                if(box.Quantity<=0) return "빈 상자입니다";
                if(count>=capacity) return "진열대가 가득 찼습니다";
            }
            if(box.kind!=BoxKind.Food) return "완성품 전용입니다";
            if(box.grade==BoxGrade.F) return "F급은 폐기함을 이용하세요";
            if(string.IsNullOrWhiteSpace(box.itemId)) return "상품 ID가 없습니다";
            if(box.storage!=storage) return "보관 유형이 다릅니다";
            if(count>0 && (itemId!=box.itemId || grade!=box.grade)) return "상품 또는 등급이 다릅니다";
            return null;
        }
        public bool MoveOne(CarryBox box,bool recover)
        {
            if(Error(box,recover)!=null) return false;
            if(recover)
            {
                box.SetContents(itemId,productName,BoxKind.Food,storage,grade,box.Quantity+1);
                count--;
            }
            else
            {
                if(!box.TryRemove(1)) return false;
                if(count==0) {itemId=box.itemId; productName=box.itemName; grade=box.grade;}
                count++;
            }
            Refresh();
            return true;
        }
        public Ticket Reserve(int amount)
        {
            if(!isActiveAndEnabled || amount<=0 || Available<amount || Price==0) return null;
            Reserved+=amount;
            return new Ticket(this,amount);
        }
        public sealed class Ticket
        {
            public readonly DisplaySlot shelf;
            public readonly int amount,total;
            public readonly string label;
            public bool Open {get;private set;}
            internal Ticket(DisplaySlot slot,int n)
            {
                shelf=slot;amount=n;total=n*slot.Price;
                label=slot.ProductName+" "+slot.Grade+"급 × "+n;
                Open=true;
            }
            public void Cancel()
            {
                if(!Open) return;
                Open=false;
                if(shelf) shelf.Reserved-=amount;
            }
            public bool Commit()
            {
                if(!Open || !shelf || !shelf.isActiveAndEnabled || shelf.count<amount) return false;
                Cancel();
                shelf.count-=amount;
                shelf.Refresh();
                return true;
            }
        }
        void Refresh()
        {
            if(count==0) {itemId="";productName="";}
            if(pieces==null) return;
            var block=new MaterialPropertyBlock();
            Color color=itemId=="mugwort"?new Color(.44f,.7f,.32f):itemId=="berry"?new Color(1,.55f,.65f):
                itemId=="ice"?new Color(.55f,.85f,1):new Color(1,.95f,.8f);
            block.SetColor("_Color",color);block.SetColor("_BaseColor",color);
            for(int i=0;i<pieces.Length;i++)
            {
                var p=pieces[i];
                if(!p) continue;
                p.enabled=i<count;
                if(p.enabled) p.SetPropertyBlock(block);
            }
        }
    }
}
