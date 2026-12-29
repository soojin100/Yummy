using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Oisiku.Boxes
{
    [RequireComponent(typeof(FiveBoxInventory))]
    public sealed partial class BoxInput : MonoBehaviour
    {
        public Camera view;
        public LayerMask targetMask=~0;
        [Min(.1f)] public float distance=3;
        [Min(.03f)] public float pieceSeconds=.12f;
        [Min(.2f)] public float discardSeconds=.8f;
        public bool readE=true;
        public bool blocked,atCounter;
        [System.NonSerialized] public int skipClickFrame=-1;
        public string Prompt {get;private set;}
        public string Message=>Time.unscaledTime<until?message:"";
        // 힌트 = 하단 텍스트 바가 아니라, 대상 위치에 띄울 "키 아이콘"용 데이터: 키 토큰 + 대상 월드좌표.
        public bool HasHint => !Pushing && hitValid && !blocked && !atCounter && !string.IsNullOrEmpty(Prompt) && HintKey.Length>0;
        public Vector3 HintPoint => hitPoint;
        public string HintKey => trayRack && trayRack.mobile && !trayRack.Driver && !bag.Occupied && AtCartHandle() ? "E" : ParseKey(Prompt);
        bool hitValid; Vector3 hitPoint;
        static readonly (string tok,string key)[] HintToks =
            {("좌클릭","LMB"),("우클릭","RMB"),("E","E"),("F","F"),("G","G"),("R","R")};
        static string ParseKey(string p)
        {
            if(string.IsNullOrEmpty(p)) return "";
            int best=int.MaxValue; string bk="";
            foreach(var t in HintToks){ int i=p.IndexOf(t.tok,System.StringComparison.Ordinal); if(i>=0 && i<best){ best=i; bk=t.key; } }
            return bk;
        }
        string message;
        float until,elapsed;
        FiveBoxInventory bag;
        CarryBox box,source;
        CheckoutPiece piece;
        public bool CarryingMeal=>carriedMeal;
        DiningTable table,delivery;
        CheckoutTray carriedMeal;
        ShopLayout layout;
        FurnitureParcel shipment;
        BoxStand stand;
        TrayRack trayRack;
        internal TrayRack Pushing { get; private set; }

        DisplaySlot slot;
        WasteBin bin;
        TakeoutCounter counter;
        Component active;
        bool recover;

        TakeoutCounter shop;
        bool rack;
        IngredientContainer rawShelf;
        void Awake()
        {
            bag=GetComponent<FiveBoxInventory>();
            shop=FindFirstObjectByType<TakeoutCounter>();
            if(!view) view=GetComponentInChildren<Camera>();
            if(!view) view=Camera.main;
        }
        void StopHold(){active=null;source=null;elapsed=0;}
        void OnDisable(){LetGo();StopHold();EndDelivery();}
        void OnApplicationFocus(bool focus){if(!focus){LetGo();StopHold();}}
        internal void Say(string text){message=text;until=Time.unscaledTime+1.1f;}

        void Update()
        {
            if(blocked || atCounter || Time.timeScale==0){LetGo();StopHold();Prompt="";return;}
            int key=-1;
            bool lift,left,right,leftDown,rightDown,eDown,eHeld,drop,launch;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            var m=Mouse.current;
            if(k==null || m==null){StopHold();return;}
            if(k.digit1Key.wasPressedThisFrame) key=0;
            if(k.digit2Key.wasPressedThisFrame) key=1;
            if(k.digit3Key.wasPressedThisFrame) key=2;
            if(k.digit4Key.wasPressedThisFrame) key=3;
            if(k.digit5Key.wasPressedThisFrame) key=4;
            if(key<0){ float sw=m.scroll.ReadValue().y; if(sw>0.01f) key=(bag.Selected+4)%5; else if(sw<-0.01f) key=(bag.Selected+1)%5; } // 휠: 위=이전 슬롯, 아래=다음 슬롯
            left=m.leftButton.isPressed;right=m.rightButton.isPressed;
            leftDown=m.leftButton.wasPressedThisFrame;rightDown=m.rightButton.wasPressedThisFrame;
            eDown=k.eKey.wasPressedThisFrame;eHeld=k.eKey.isPressed;
            lift=k.fKey.wasPressedThisFrame;drop=k.qKey.wasPressedThisFrame;launch=k.gKey.wasPressedThisFrame; // 내려놓기 Q · 던지기 G (회전 R은 ShopLayout)
#else
            for(int i=0;i<5;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) key=i;
            left=Input.GetMouseButton(0);right=Input.GetMouseButton(1);
            leftDown=Input.GetMouseButtonDown(0);rightDown=Input.GetMouseButtonDown(1);
            eDown=Input.GetKeyDown(KeyCode.E);eHeld=Input.GetKey(KeyCode.E);
            lift=Input.GetKeyDown(KeyCode.F);drop=Input.GetKeyDown(KeyCode.Q);launch=Input.GetKeyDown(KeyCode.G);
#endif
            if(Pushing)
            {
                Prompt="운반대 · WASD 이동 · 마우스 조향 · E 놓기";
                if(eDown) LetGo();
                return;
            }
            if(carriedMeal)
            {
                Scan();
                if(!delivery || delivery.Runner!=this || rightDown) EndDelivery();
                else if(eDown && table==delivery){delivery.Finish(this);EndDelivery();}
                else Prompt="주문 식탁에 E로 전달   /   우클릭 취소";
                return;
            }
            if(key>=0){StopHold();bag.Select(key);until=0;}
            if(bag.SelectedFurniture!=null)
            {
                bag.SelectedFurniture.layout.Resume(this);
                return;
            }
            if(eDown)
            {
                Scan();
                if(trayRack && trayRack.mobile){HoldCart();return;}
            }
            if(lift)
            {
                Scan();StopHold();
                if(!layout) layout=FindFirstObjectByType<ShopLayout>();
                if(layout && trayRack) Say(layout.Lift(this,trayRack.transform));
                else if(layout && (slot || stand || table))
                    Say(layout.Lift(this,slot?slot.transform:stand?stand.transform:table.transform));
                return;
            }

            Scan();
            if(drop || launch)
            {
                StopHold();
                if(!bag.Held) Say("들고 있는 상자가 없습니다");
                else if(bag.Held.kind==BoxKind.Basket) Say("입구의 장바구니 거치대에 반납하세요");
                else if(!bag.TryRelease(view,launch)) Say("앞쪽 공간을 확보하세요");
                else Say(launch?"상자를 던졌습니다":"상자를 내려놓았습니다");
                return;
            }
            if(left && right){StopHold();return;}
            if((leftDown || rightDown) && Time.frameCount!=skipClickFrame)
            {
                StopHold();until=0;
                if(trayRack && trayRack.mobile && !trayRack.Driver) trayRack.PlayerHandled();
                if(rack && leftDown && bag.Held && bag.Held.kind==BoxKind.Basket)
                {
                    var basket=bag.Held;
                    bag.RemoveHeld(basket);
                    shop.ReturnBasket(basket,false);
                    Say("장바구니 반납 완료");return;
                }
                if(shipment && leftDown){Say(shipment.shop.Receive(this,shipment));return;}
                if(piece && leftDown) {piece.Pack(); Scan();}
                else if(rawShelf)
                {
                    recover=rightDown;
                    var crate=bag.Held?bag.Held.ingredients:null;
                    var error=rawShelf.Error(crate,recover);
                    if(error!=null) Say(error);
                    else {active=rawShelf;source=bag.Held;}
                }
                else if(slot)
                {
                    if(!bag.Occupied && rightDown){TakeOne(slot,null);return;}
                    if(bag.Held && bag.Held.single && leftDown)
                    {
                        var one=bag.Held;
                        if(slot.MoveOne(one,false)){bag.RemoveHeld(one);one.DisposeBox();}
                        else Say(slot.Error(one,false));
                        return;
                    }
                    recover=rightDown;
                    var error=slot.Error(bag.Held,recover);
                    if(error!=null) Say(error);
                    else {active=slot;source=bag.Held;}
                }
                else if(rightDown && box && !box.single && box.CanDisplay && !bag.Occupied)
                    TakeOne(null,box);
                else if(leftDown && box)
                    Say(box.Stand && box.Stand.reservedBy?"직원이 수령 중입니다":!bag.handPoint?"Hand Point 연결 필요":bag.TryPickUp(box)?
                        (bag.Selected+1)+"번 칸에 보관":"빈 슬롯을 먼저 선택하세요");
                else if(leftDown && stand && bag.Held)
                    Say(bag.TryPlace(stand)?"거치대에 놓았습니다":"거치대를 확인하세요");
            }
            if(readE && eDown) Interact();
            if(active is DisplaySlot || active is IngredientContainer) Advance(recover?right:left);
            else if(readE) TickHold(eHeld);
        }
    }
}
