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
        public string HintKey => targetingTrouble ? "X" : floorMess!=null ? "Z" : trayRack && trayRack.mobile && !trayRack.Driver && !bag.Occupied && AtCartHandle() ? "E" : ParseKey(FocusAction.Length>0 ? FocusAction : Prompt);
        bool hitValid; Vector3 hitPoint;
        static readonly (string tok,string key)[] HintToks =
            {("좌클릭","LMB"),("우클릭","RMB"),("E","E"),("F","F"),("G","G"),("Q","Q"),("R","R"),("X","X"),("Z","Z")};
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
        // StoreKitchen은 같은 프레임에 다시 레이캐스트하지 않고 BoxInput이
        // 이미 확정한 조리대 대상을 사용한다. 안내와 E 입력의 대상이 달라지는
        // 문제를 막기 위한 읽기 전용 연결이다.
        internal int AimedKitchenStation => fixture && fixture.IsKitchen
            ? fixture.id-ShopFixture.FirstStation : -1;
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
        StoreKitchen kitchen;
        ShopFixture fixture;
        IngredientContainer rawShelf;
        void Awake()
        {
            bag=GetComponent<FiveBoxInventory>();
            shop=FindFirstObjectByType<TakeoutCounter>();
            kitchen=FindFirstObjectByType<StoreKitchen>();
            if(!view) view=GetComponentInChildren<Camera>();
            if(!view) view=Camera.main;
        }
        void StopHold(){active=null;source=null;elapsed=0;}
        void OnDisable(){LetGo();StopHold();EndDelivery();outline?.Dispose();outline=null;}
        void OnApplicationFocus(bool focus){if(!focus){LetGo();StopHold();}}
        internal void Say(string text){message=text;until=Time.unscaledTime+1.1f;}

        ShopStaff.Mess floorMess;
        bool targetingTrouble;
        ShopStaff staff;
        bool AimAtTroublemaker()
        {
            if(!view || !shop) return false;
            if(!staff) staff=shop.GetComponent<ShopStaff>();
            var guest=staff ? staff.Troublemaker : null;
            if(!guest) return false;
            var eye=view.transform;
            var delta=guest.transform.position-eye.position;
            var flat=new Vector2(delta.x,delta.z);
            if(flat.sqrMagnitude>2.5f*2.5f) return false;
            var target=guest.transform.position+Vector3.up*1.15f;
            var offset=target-eye.position;
            float along=Vector3.Dot(eye.forward,offset);
            if(along<=0 || (offset-eye.forward*along).sqrMagnitude>.55f*.55f) return false;
            if(Physics.Linecast(eye.position,target,out var hit,targetMask,QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(guest.transform) && !hit.transform.IsChildOf(transform)) return false;
            StopHold();
            targetingTrouble=hitValid=true;
            hitPoint=target;
            Prompt="X 진상 손님 내보내기";
#if ENABLE_INPUT_SYSTEM
            bool eject=Keyboard.current.xKey.wasPressedThisFrame;
#else
            bool eject=Input.GetKeyDown(KeyCode.X);
#endif
            if(eject)
            {
                guest.Leave();
                targetingTrouble=hitValid=false;
                Prompt="";
            }
            return true;
        }

        void Update()
        {
            // 씬 프리팹의 stripped Camera 참조가 끊겨도 입력·레이·조리
            // 진입이 서로 다른 카메라 상태를 보지 않도록 하나의 fallback을
            // 매 프레임 초기에 복구한다.
            if(!view) view=Camera.main;
            if(!view) view=FindFirstObjectByType<Camera>();
            if(!kitchen) kitchen=FindFirstObjectByType<StoreKitchen>();
            targetingTrouble=false;
            focusTarget=null;FocusName="";FocusAction="";FocusPrompt.Clear();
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
                var selectedFurniture=bag.SelectedFurniture;
                FocusName=string.IsNullOrWhiteSpace(selectedFurniture.label)?"가구":selectedFurniture.label;
                FocusAction="F  이동";
                FocusPrompt.Set(FocusName,FocusAction);
                bag.SelectedFurniture.layout.Resume(this);
                return;
            }
            if(AimAtTroublemaker()) return;
            if(eDown)
            {
                Scan();
                if(trayRack && trayRack.mobile && !bag.Occupied){HoldCart();return;}
                // E는 소지 음식의 홀드 처리보다 먼저 공통 상호작용으로
                // 소비해야 한다. 그렇지 않으면 조리대 앞에서 E를 눌러도
                // 음식 먹기 분기로 빠져 조리 진입이 막힌다.
                if(readE && Interact()) return;
            }
            if(lift)
            {
                Scan();StopHold();
                if(!layout) layout=FindFirstObjectByType<ShopLayout>();
                // Many tools have a visible top above the counter collider. Use the
                // cooking focus for F as well when the ray passes over the cabinet.
                if(!fixture && !trayRack && !stand && !table && !bin && !slot && !rawShelf &&
                    !counter && !box && !shipment && shop && shop.kitchen)
                    fixture=shop.kitchen.AimedStation();
                if(layout && fixture) Say(layout.Lift(this,fixture.transform));
                else if(layout && trayRack) Say(layout.Lift(this,trayRack.transform));
                else if(layout && counter) Say(layout.Lift(this,counter.transform));
                else if(layout && bin) Say(layout.Lift(this,bin.transform));
                else if(layout && rawShelf && rawShelf.IsShelf) Say(layout.Lift(this,rawShelf.transform.parent));
                else if(layout && (slot || stand || table))
                    Say(layout.Lift(this,slot?slot.transform:stand?stand.transform:table.transform));
                return;
            }

            Scan();
#if ENABLE_INPUT_SYSTEM
            bool sweep=k.zKey.wasPressedThisFrame;
#else
            bool sweep=Input.GetKeyDown(KeyCode.Z);
#endif
            if(sweep && floorMess!=null)
            {
                StopHold();
                staff.Clean(floorMess);
                floorMess=null;
                hitValid=false;
                return;
            }
            if(readE && bag.Held && bag.Held.single)
            {
                if(bin && eDown){Interact();return;}
                if(bag.Held.kind==BoxKind.Food && !bin && (eDown || active==bag.Held))
                {
                    if(eDown){StopHold();until=0;active=source=bag.Held;}
                    TickHold(eHeld);
                    return;
                }
                if(active==bag.Held) StopHold();
            }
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
                if(fixture && fixture.IsBasket && leftDown && bag.Held && bag.Held.kind==BoxKind.Basket)
                {
                    var basket=bag.Held;
                    bag.RemoveHeld(basket);
                    shop.ReturnBasket(basket,false,fixture.transform);
                    Say("장바구니 반납 완료");return;
                }
                var raw=rawShelf?rawShelf:box?box.ingredients:null;
                if(!bag.Occupied && raw && (rightDown || (rawShelf && leftDown)) && (!box || !box.single))
                {
                    Say(raw.TakePack(bag,packIndex));return;
                }
                if(bag.Held && bag.Held.single && bag.Held.ingredients)
                {
                    if(raw) Say(raw.PutPack(bag));
                    else if(rightDown) Say(bag.TryRelease(view,false)?"재료를 내려놓았습니다":"앞쪽 공간을 확보하세요");
                    else Say("재료 보관대나 열린 상자에 우클릭하세요");
                    return;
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
                    // 완성품 쟁반은 진열대에 클릭 한 번으로 한 개를 옮긴다.
                    // 기존에는 쟁반을 든 상태가 아래의 홀드 경로로만 들어가서
                    // 클릭해도 아무 변화가 없고, F(가구 이동)와 상태가 섞였다.
                    // 실패하면 소지품을 건드리지 않아 교환/소실처럼 보이지 않는다.
                    if(bag.Held && !bag.Held.single && bag.Held.kind==BoxKind.Food && leftDown)
                    {
                        var tray=bag.Held;
                        if(slot.MoveOne(tray,false))
                        {
                            if(tray.Quantity<=0)
                            {
                                bag.RemoveHeld(tray);
                                tray.DisposeBox();
                            }
                            Say("진열대에 떡 1개를 놓았습니다");
                        }
                        else Say(slot.Error(tray,false));
                        return;
                    }
                    if(bag.Held && bag.Held.single && (leftDown || rightDown))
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
            if(active is DisplaySlot || active is IngredientContainer) Advance(recover?right:left);
            else if(readE) TickHold(eHeld);
        }
    }
}
