using UnityEngine;
using UnityEngine.UI;

namespace Oisiku.Boxes
{
    // 한 구역에 한 상품과 한 등급만 진열한다.
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DisplaySlot : MonoBehaviour
    {
        public BoxStorage storage;
        [SerializeField] Image cakeIcon;
        [SerializeField] Text cakeName, cakeGrade, cakePrice;
        int shownPrice=-1;
        string shownIcon;
        void Start()=>UpdateTag();
        void LateUpdate()
        {
            if(cakePrice && count>0 && shownPrice!=Price) UpdateTag();
        }
        void UpdateTag()
        {
            if(!cakeName) return;
            bool stocked=count>0;
            shownPrice=stocked?Price:-1;
            cakeName.text=stocked?productName:IngredientContainer.Temperature(storage)+" 떡 진열대";
            cakeGrade.text=stocked?grade+"급":"";
            cakePrice.text=stocked?shownPrice.ToString("N0")+"냥":"비어 있음";
            var icon=stocked && pricing?pricing.Recipe(itemId)?.Icon:null;
            if(stocked && string.IsNullOrEmpty(icon))
                icon=itemId=="mugwort"?"MenuArt/1002":itemId=="berry"?"MenuArt/1003":"MenuArt/1001";
            if(icon!=shownIcon)
            {
                shownIcon=icon;
                cakeIcon.sprite=string.IsNullOrEmpty(icon)?null:Resources.Load<Sprite>(icon);
            }
            cakeIcon.enabled=stocked && cakeIcon.sprite;
        }
        [Min(1)] public int capacity=24;
        public Renderer[] pieces;
        public Transform visitPoint;
        internal Vector3 Visit=>FurnitureAccess.Point(transform,visitPoint.position);
        [SerializeField] int count;
        [SerializeField] string itemId, productName;
        [SerializeField] BoxGrade grade;
        public int Count=>count;
        public int Reserved {get;private set;}
        public int Available=>count;
        public string ProductName=>productName;
        public string ItemId=>itemId;
        public BoxGrade Grade=>grade;
        [System.NonSerialized] public StorePricing pricing;
        public int Price=>pricing?pricing.GetPrice(itemId,grade):StorePricing.Recommended(grade);
        public string Label=>(storage==BoxStorage.Normal?"상온":storage==BoxStorage.Frozen?"냉동":"냉장")+
            " 떡 진열대"+(count>0?"  "+productName+" "+grade+"급 "+Price+"냥":"")+"  "+count+"/"+capacity+
            (Reserved>0?"  예약 "+Reserved:"");
        void OnEnable()=>Refresh();
        internal void ResetForPurchase(StorePricing p){pricing=p;count=0;Reserved=0;Refresh();}
        public string Error(CarryBox box,bool recover)
        {
            if(!box) return "상자를 선택하세요";
            if(box.kind==BoxKind.Ingredient || box.ingredients) return "떡 전용입니다 · 재료 보관대를 이용하세요";
            if(box.kind==BoxKind.Basket || (recover && box.single)) return "빈 슬롯을 선택하세요";
            if(recover)
            {
                if(Available<1) return "회수 가능한 떡이 없습니다";
                if(box.Quantity>=(box.tray?.Capacity ?? 24)) return "더 담을 공간이 없습니다";
                if(box.Quantity==0) return null;
            }
            else
            {
                if(box.Quantity<=0) return "담긴 떡이 없습니다";
                if(count+Reserved>=capacity) return "진열대가 가득 찼습니다";
            }
            if(box.kind!=BoxKind.Food) return "완성품 전용입니다";
            if(box.grade==BoxGrade.F) return "F급은 폐기함을 이용하세요";
            if(string.IsNullOrWhiteSpace(box.itemId)) return "상품 ID가 없습니다";
            if(box.storage!=storage) return "보관 유형이 다릅니다";
            if(count+Reserved>0 && (itemId!=box.itemId || grade!=box.grade)) return "상품 또는 등급이 다릅니다";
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
            int index = recover ? count : count-1;
            if(box.tray!=null && pieces!=null && index<pieces.Length && pieces[index])
            {
                var cake = box.tray[recover ? box.Quantity-1 : box.Quantity];
                if(recover) CakeFlight.Launch(cake, pieces[index].transform);
                else CakeFlight.Launch(pieces[index], cake.transform);
            }
            return true;
        }
        public Ticket Reserve(int amount)
        {
            if(!isActiveAndEnabled || amount<=0 || Available<amount || Price==0) return null;
            Reserved+=amount;count-=amount;Refresh();
            return new Ticket(this,amount);
        }
        public sealed class Ticket
        {
            public readonly DisplaySlot shelf;
            public readonly int amount,total;
            public readonly string label;
            public readonly BoxGrade grade;
            public readonly int unit;
            public readonly decimal? pieceCost;
            public int Packed {get;private set;}
            public int Subtotal=>Packed*unit;
            public int Tender=>Mathf.Max(1000,((total+999)/1000)*1000);
            public int Change=>Tender-total;
            public bool OnCounter {get;private set;}
            public bool MealFinished {get;private set;}
            public bool Complete=>Open && (MealFinished || (OnCounter && Packed==amount));
            public void FinishMeal(){if(Open && !OnCounter) MealFinished=true;}
            public void Present(){if(Open) OnCounter=true;}
            public bool PackOne()
            {
                if(!Open || !OnCounter || Packed>=amount) return false;
                Packed++;return true;
            }
            public bool Open {get;private set;}
            internal Ticket(DisplaySlot slot,int n)
            {
                pieceCost=slot.pricing?slot.pricing.Recipe(slot.ItemId)?.PieceCost:null;
                grade=slot.Grade;unit=slot.Price;shelf=slot;amount=n;total=n*slot.Price;
                label=slot.ProductName+" "+slot.Grade+"급 × "+n;
                Open=true;
            }
            public void Cancel()
            {
                if(!Open) return;
                Open=false;
                if(shelf){shelf.Reserved-=amount;shelf.count+=amount;shelf.Refresh();}
            }
            public bool Commit()
            {
                if(!Complete || !shelf || !shelf.isActiveAndEnabled || shelf.Reserved<amount) return false;
                Open=false;
                shelf.Reserved-=amount;
                shelf.Refresh();
                return true;
            }
        }
        void Refresh()
        {
            if(count==0 && Reserved==0) {itemId="";productName="";}
            UpdateTag();
            if(pieces==null) return;
            var block=new MaterialPropertyBlock();
            Color color=itemId=="mugwort"?new Color(.44f,.7f,.32f):itemId=="berry"?new Color(1,.55f,.65f):
                itemId=="ice"?new Color(.55f,.85f,1):new Color(1,.95f,.8f);
            if(pricing && pricing.Recipe(itemId) is { } recipe) color=recipe.Tint;
            block.SetColor("_Color",color);block.SetColor("_BaseColor",color);
            for(int i=0;i<pieces.Length;i++)
            {
                var p=pieces[i];
                if(!p) continue;
                p.enabled=i<count;
                if(!p.enabled){CakeFlight.Stop(p);continue;}
                if(pricing && pricing.cooking && pricing.Recipe(itemId)?.IsLayered==true)
                    pricing.cooking.ApplyLayers(p,pricing.Recipe(itemId));
                else p.SetPropertyBlock(block);
            }
        }
    }
}
