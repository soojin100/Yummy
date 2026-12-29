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
        public string HintKey => targetingTrouble ? "X" : floorMess!=null ? "C" : trayRack && trayRack.mobile && !trayRack.Driver && !bag.Occupied && AtCartHandle() ? "E" : ParseKey(FocusAction.Length>0 ? FocusAction : Prompt);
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

        internal void LetGo()
        {
            if(Pushing) Pushing.ReleaseDriver(this);
            Pushing=null;
        }

        bool AtCartHandle()
        {
            var delta=trayRack.Handle-transform.position;
            delta.y=0;
            return delta.magnitude<=.68f && Vector3.Dot(transform.position-trayRack.transform.position,
                trayRack.transform.rotation*trayRack.HandleOffset.normalized)>=Mathf.Min(.38f,trayRack.HandleOffset.magnitude*.5f);
        }

        void HoldCart()
        {
            if(bag.Occupied){Say("빈 슬롯을 선택하세요");return;}
            if(!AtCartHandle())
            {Say("청록색 손잡이 뒤로 가까이 오세요");return;}
            if(!trayRack.Claim(this)){Say("직원이 사용 중입니다");return;}
            StopHold();
            Pushing=trayRack;
            transform.rotation=trayRack.transform.rotation;
        }
        DisplaySlot slot;
        WasteBin bin;
        TakeoutCounter counter;
        Component active;
        bool recover;

        TakeoutCounter shop;
        ShopFixture fixture;
        IngredientContainer rawShelf;
        void Awake()
        {
            bag=GetComponent<FiveBoxInventory>();
            shop=FindFirstObjectByType<TakeoutCounter>();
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
            // The customer model may use only a NavMeshAgent, with no body collider.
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
            targetingTrouble=false;
            focusTarget=null;FocusName="";FocusAction="";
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
            left=m.leftButton.isPressed;right=m.rightButton.isPressed;
            leftDown=m.leftButton.wasPressedThisFrame;rightDown=m.rightButton.wasPressedThisFrame;
            eDown=k.eKey.wasPressedThisFrame;eHeld=k.eKey.isPressed;
            lift=k.fKey.wasPressedThisFrame;drop=k.gKey.wasPressedThisFrame;launch=k.rKey.wasPressedThisFrame;
#else
            for(int i=0;i<5;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) key=i;
            left=Input.GetMouseButton(0);right=Input.GetMouseButton(1);
            leftDown=Input.GetMouseButtonDown(0);rightDown=Input.GetMouseButtonDown(1);
            eDown=Input.GetKeyDown(KeyCode.E);eHeld=Input.GetKey(KeyCode.E);
            lift=Input.GetKeyDown(KeyCode.F);drop=Input.GetKeyDown(KeyCode.G);launch=Input.GetKeyDown(KeyCode.R);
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
            if(AimAtTroublemaker()) return;
            if(eDown)
            {
                Scan();
                if(trayRack && trayRack.mobile && !bag.Occupied){HoldCart();return;}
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
            bool sweep=k.cKey.wasPressedThisFrame;
#else
            bool sweep=Input.GetKeyDown(KeyCode.C);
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
            if(readE && eDown) Interact();
            if(active is DisplaySlot || active is IngredientContainer) Advance(recover?right:left);
            else if(readE) TickHold(eHeld);
        }

        internal void TakeOne(DisplaySlot shelf,CarryBox carton)
        {
            if(bag.Occupied || (!shelf && (!carton || carton.single || !carton.CanDisplay))) return;
            if(!bag.handPoint || (shelf && shelf.Available==0) ||
                (carton && carton.Stand && carton.Stand.reservedBy)) return;
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.transform.localScale=new Vector3(.17f,.095f,.16f);
            var one=obj.AddComponent<CarryBox>();
            one.SetContents("","",BoxKind.Food,BoxStorage.Normal,BoxGrade.B,0);
            if(!bag.TryPickUp(one)){Destroy(obj);return;}
            if(shelf)
            {
                if(!shelf.MoveOne(one,true)){bag.RemoveHeld(one);one.DisposeBox();return;}
                if(shelf.pieces!=null && shelf.pieces.Length>0 && shelf.pieces[0])
                    obj.GetComponent<Renderer>().sharedMaterial=shelf.pieces[0].sharedMaterial;
            }
            else
            {
                carton.TryRemove(1);
                one.SetContents(carton.itemId,carton.itemName,carton.kind,carton.storage,carton.grade,1);
            }
            if(shop && shop.pricing && shop.pricing.Recipe(one.itemId) is { } recipe)
            {
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",recipe.Tint);
                tint.SetColor("_Color",recipe.Tint);
                if(shop.GetComponent<SupplyPhone>().carton)
                    obj.GetComponent<Renderer>().sharedMaterial=shop.GetComponent<SupplyPhone>().carton;
                obj.GetComponent<Renderer>().SetPropertyBlock(tint);
                if(recipe.IsLayered && shop.pricing.cooking)
                    shop.pricing.cooking.ApplyLayers(obj.GetComponent<Renderer>(),recipe);
            }
            one.single=true;
            obj.name=one.Label;
        }
        void EndDelivery()
        {
            if(delivery) delivery.Release(this);
            if(carriedMeal) carriedMeal.Clear();
            carriedMeal=null;delivery=null;
        }
        DiningTable Pending()
        {
            foreach(var t in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                if(t.Waiting && !t.Runner && t.Guest.Order.shelf==slot) return t;
            return null;
        }
        internal bool TargetsCrateOrCart()
        {
            Scan();
            return (trayRack && trayRack.mobile) || (box && box.ingredients);
        }
        public bool Interact()
        {
            if(blocked || atCounter) return false;
            Scan();
            if(carriedMeal) return true;
            if(bin && bag.Held && bag.Held.single)
            {
                StopHold();
                Say(bin.Discard(bag.Held)?"폐기했습니다":"폐기할 수 없습니다");
                return true;
            }
            if(bag.Held && bag.Held.single) return false;
            var openBox=bag.Held && bag.Held.ingredients?bag.Held:box;
            if(!bin && openBox && openBox.ingredients)
            {
                StopHold();
                openBox.ingredients.Open();
                Say(openBox.Label);
                return true;
            }
            if(table && table.Dirty && table.Assign(this)){table.Finish(this);Say("식탁 정리 완료");return true;}
            if(slot && !bag.Held)
            {
                var t=Pending();
                if(t && t.Assign(this))
                {
                    StopHold();delivery=t;
                    carriedMeal=view.GetComponent<CheckoutTray>();
                    if(!carriedMeal) carriedMeal=view.gameObject.AddComponent<CheckoutTray>();
                    carriedMeal.handOffset=new Vector3(0,-.29f,.76f);
                    carriedMeal.Carry(t.Guest.Order);return true;
                }
            }
            if(counter){StopHold();counter.Use(this);return true;}
            if(!bin) return false;
            StopHold();until=0;
            if(bin.Accepts(bag.Held)){active=bin;source=bag.Held;}
            return true;
        }
        public void TickHold(bool down)
        {
            if(source && active==source && source.single && source.kind==BoxKind.Food)
            {
                if(!down || blocked || bin || source!=bag.Held){StopHold();return;}
                elapsed+=Time.deltaTime;
                float progress=Mathf.Clamp01(elapsed/Mathf.Max(.2f,eatSeconds));
                FocusName=source.itemName;
                FocusAction=$"먹는 중  {Mathf.RoundToInt(progress*100)}%";
                if(progress<1) return;
                if(bag.RemoveHeld(source))
                {
                    Say(source.itemName+"을 먹었습니다");
                    source.DisposeBox();
                }
                StopHold();return;
            }
            if(!(active is WasteBin)) return;
            Scan();Advance(down);
        }
        void Advance(bool down)
        {
            if(!down || blocked || !active || !source || source!=bag.Held ||
                (active!=slot && active!=bin && active!=rawShelf)){StopHold();return;}
            elapsed+=Time.deltaTime;
            if(bin)
            {
                float duration=Mathf.Max(.2f,discardSeconds);
                Prompt="폐기   "+source.Label+"   "+Mathf.Min(100,(int)(100*elapsed/duration))+"%";
                if(elapsed<duration) return;
                Say(bin.Discard(source)?"폐기했습니다":"폐기할 수 없습니다");
                StopHold();return;
            }
            float step=Mathf.Max(.03f,pieceSeconds);
            while(elapsed>=step)
            {
                elapsed-=step;
                if(active is IngredientContainer rackSlot ? !rackSlot.Transfer(source.ingredients,recover) : !slot.MoveOne(source,recover)){StopHold();break;}
            }
        }
        void Scan()
        {
            ScanTarget();
            ResolveFocus();
        }
        void ScanTarget()
        {
            floorMess=null;
            trayRack=null;rawShelf=null;fixture=null;Prompt="";shipment=null;table=null;piece=null;box=null;stand=null;slot=null;bin=null;counter=null;hitValid=false;
            if(!view || !Physics.Raycast(view.transform.position,view.transform.forward,
                out var hit,distance,targetMask,QueryTriggerInteraction.Ignore)) return;
            var c=hit.collider;
            // 아이콘은 조준점(화면 정중앙)이 아니라 대상 오브젝트 "윗면"에 띄운다(시야/조준점 가림 방지).
            hitValid=true; hitPoint=new Vector3(hit.point.x, c.bounds.max.y, hit.point.z);
            if(staff && !bag.Occupied && !carriedMeal && hit.normal.y>.9f)
            {
                floorMess=staff.AtFloor(hit.point);
                if(floorMess!=null)
                {
                    hitPoint=floorMess.Position;
                    Prompt="C 바닥 청소";
                    return;
                }
            }
            trayRack=c.GetComponentInParent<TrayRack>();
            if(trayRack)
            {
                if(trayRack.Driver){Prompt="직원이 운반대를 사용 중입니다";return;}
                stand=trayRack.Select(hit.point,bag.Held!=null);
                box=stand?stand.Occupant:null;
                string action=bag.Held ? bag.Held.tray==null?"쟁반 전용":stand?"좌클릭 넣기":"빈칸 없음" :
                    box?"좌클릭 "+box.Label+" 꺼내기":"사용 가능한 쟁반 없음";
                Prompt=(trayRack.mobile?"운반대":"쟁반 거치대")+" "+trayRack.Capacity+"칸 · "+action+(trayRack.mobile?" · 손잡이 뒤 E 밀기 / F 이동":" · F 이동");
                return;
            }
            fixture=c.GetComponentInParent<ShopFixture>();
            if(fixture)
            {
                if(fixture.IsBasket)
                {
                    if(!bag.Occupied) box=fixture.TopBasket();
                    Prompt="장바구니 "+fixture.GetComponentsInChildren<CarryBox>().Length+"개 · 좌클릭 "+(bag.Held?"반납":"꺼내기")+" · F 이동";
                }
                else if(fixture.IsShelf)
                {
                    stand=fixture.Select(hit.point,bag.Held && !bag.Held.single);
                    if(!bag.Held || bag.Held.single)
                    {
                        stand=AimedCarton(fixture);
                        if(stand) box=stand.Occupant;
                    }
                    string action=bag.Held?(stand?"좌클릭 쌓기":"빈칸 없음"):box?"좌클릭 "+box.Label+" 꺼내기":"빈 거치대";
                    Prompt=fixture.slots.Length+"칸 · "+action+" · F 이동";
                }
                else Prompt=FurnitureTable.Data.Rows[fixture.id].Name+" · E 작업 · F 이동";
                return;
            }
            shipment=c.GetComponentInParent<FurnitureParcel>();
            if(shipment){Prompt=bag.Held?"빈 슬롯을 선택하세요":"좌클릭  "+shipment.label+(shipment.Opened?" 가구 꺼내기":" 배송 상자 열기");return;}
            table=c.GetComponentInParent<DiningTable>();
            if(table){Prompt=table.Hint;return;}
            piece=c.GetComponentInParent<CheckoutPiece>();
            if(piece){Prompt="좌클릭  포장 봉투에 담기";return;}
            box=c.GetComponentInParent<CarryBox>();
            if(box && box.kind==BoxKind.Basket && shop && shop.returns && box.transform.parent==shop.returns)
            {
                box=shop.returns.GetChild(shop.returns.childCount-1).GetComponent<CarryBox>();
                Prompt=bag.Occupied?"빈 슬롯을 먼저 선택하세요":"좌클릭  장바구니 회수 · 입구 거치대에 반납";
                return;
            }
            if(box && box.ingredients){Prompt=box.Label+"  ·  E 열기 / 좌클릭 집기";return;}
            if(box){Prompt=bag.Held?"빈 슬롯을 먼저 선택하세요":"좌클릭   "+box.Label+"  가져오기"+(!box.single && box.CanDisplay?"   우클릭  한 개":"");return;}
            slot=c.GetComponentInParent<DisplaySlot>();
            rawShelf=slot?null:c.GetComponentInParent<IngredientContainer>();
            if(slot && bag.Held && bag.Held.kind==BoxKind.Ingredient)
            {
                Prompt="떡 전용 진열대 · 재료는 재료 보관대에 놓으세요";
                return;
            }
            if(rawShelf)
            {
                Prompt=rawShelf.Label+"   좌클릭 꾹 적재 / 우클릭 꾹 회수 · 빈 보관대 F 이동";
                return;
            }
            bin=c.GetComponentInParent<WasteBin>();
            counter=c.GetComponentInParent<TakeoutCounter>();
            stand=c.GetComponentInParent<BoxStand>();
            if(slot && !bag.Occupied && !Pending()) Prompt=slot.Label+"   우클릭  떡 하나 집기";
            else if(slot && bag.Held && bag.Held.single) Prompt=slot.Label+"   좌클릭  떡 한 개 진열";
            else if(slot) Prompt=!bag.Held && Pending()?"E  매장 주문 수령   "+slot.Label:slot.Label+"   좌클릭 꾹  진열   우클릭 꾹  회수";
            else if(bin) Prompt=bin.Accepts(bag.Held)?"E 꾹   "+bag.Held.Label+"  폐기"+(bag.Held.IsCarton?" · R 던져서 폐기":""):"쓰레기통 · F 이동";
            else if(counter) Prompt=counter.Hint+"  ·  F 계산대 이동";
            else if(stand)
            {
                box=stand.Occupant;
                if(box) Prompt=bag.Held?"빈 슬롯을 먼저 선택하세요":"좌클릭   "+box.Label+"  가져오기";
                else if(bag.Held) Prompt="좌클릭   거치대에 놓기";
            }
        }
    }
}
