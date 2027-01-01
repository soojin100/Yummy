using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public sealed partial class StoreWorker : MonoBehaviour
    {
        public string Status {get;private set;}="출근 중";
        ShopStaff staff;
        StaffRole job;
        internal ServerDuty Duties=ServerDuty.All;
        bool Handles(ServerDuty task)=>(Duties&task)!=0;
        NavMeshAgent agent;
        FiveBoxInventory bag;
        BoxStand stand;
        Transform returnRack;
        DisplaySlot shelf;
        System.Action credit;
        float next,deadline;
        DiningTable table;
        ShopStaff.Mess mess;
        Transform broom;
        float sweepStart;
        Vector3 messScale;
        float retryCleaning;
        public bool Uses(Transform t)=> (destination && destination.transform==t) || (stand && stand.transform==t) || (shelf && shelf.transform==t) || (table && table.transform==t);
        enum Step { Search,Pickup,Stock,Return,Register,Collect,Serve,GetBasket,ReturnBasket,GetRaw,StockRaw,Cook,FinishCook,FetchTray,CartHandle,CartLoad,CartStock,CartUnload,CartPark,Intercept,ToMess,Sweeping }
        Step step;
        TakeoutCounter Desk=>staff.desk;
        public void Init(ShopStaff owner,NavMeshAgent nav,StaffRole role,System.Action done)
        {
            staff=owner;agent=nav;SetUniform(role);credit=done;
            bag=gameObject.AddComponent<FiveBoxInventory>();
            bag.handPoint=new GameObject("Carry").transform;
            bag.handPoint.SetParent(transform,false);bag.handPoint.localPosition=new Vector3(0,.92f,.42f);
        }
        public void Recall()
        {
            if(broom){Destroy(broom.gameObject);broom=null;}
            if(mess!=null && mess.cleaner==this)
            {
                if(step==Step.Sweeping && mess.model) mess.model.localScale=messScale;
                mess.cleaner=null;
            }
            mess=null;
            if(staff && staff.Responder==this) staff.Responder=null;
            ReleaseCart();
            ReleaseKitchenJob();
            if(staff && Desk && Desk.basketRunner==this)
            {
                Desk.basketRunner=null;
                if(bag && bag.Held && bag.Held.kind==BoxKind.Basket && Desk.returns)
                {
                    var basket=bag.Held;
                    bag.RemoveHeld(basket);
                    Desk.ReturnBasket(basket,true);
                }
            }
            if(stand && stand.reservedBy==bag)
            {
                if(bag && bag.Held) bag.TryPlace(stand);
                stand.reservedBy=null;
            }
            if(bag && bag.Held)
            {
                // The original stand may have disappeared during reassignment.
                var item=bag.Held;
                bag.RemoveHeld(item);
                item.Release(transform.position+Vector3.up*.45f,Quaternion.identity,Vector3.zero);
            }
            if(table) table.Release(this);
            table=null;
            var tray=GetComponent<CheckoutTray>();if(tray) tray.Clear();
            stand=null;shelf=null;step=Step.Search;
        }
        public void ChangeRole(StaffRole role)
        {
            Recall();
            if(agent && agent.isOnNavMesh){agent.ResetPath();agent.isStopped=true;}
            SetUniform(role);next=0;Status="업무 변경";
        }
        void SetUniform(StaffRole role)
        {
            job=role;
            var tint=role==StaffRole.Guard ? new Color(.15f,.35f,.85f) : new Color(.15f,.72f,.44f);
            var block=new MaterialPropertyBlock();
            block.SetColor("_Color",tint);
            block.SetColor("_BaseColor",tint);
            foreach(var part in GetComponentsInChildren<Renderer>(true)) part.SetPropertyBlock(block);
        }
        void OnDisable()=>Recall();
        // 출입구를 막거나 다른 직원과 같은 곳에서 대기하지 않는다.
        void WaitAwayFromDoor()
        {
            if(agent.pathPending || (agent.hasPath && !agent.isStopped && agent.remainingDistance>.24f)) return;
            if((transform.position-Desk.entrance.position).sqrMagnitude>2.56f &&
               (transform.position-staff.RegisterPoint).sqrMagnitude>1.2f &&
               ShopTraffic.Free(transform.position,agent)) return;
            for(int i=0;i<10;i++)
            {
                int n=(i+agent.avoidancePriority)%10;
                var goal=new Vector3(-4.5f+n,0,-3.8f);
                if(!NavMesh.SamplePosition(goal,out var sample,.45f,NavMesh.AllAreas) || !ShopTraffic.Free(sample.position,agent)) continue;
                if(Go(sample.position,Step.Search)) return;
            }
        }
        bool Go(Vector3 position,Step state)
        {
            if(!NavMesh.SamplePosition(position,out var hit,.72f,NavMesh.AllAreas)) return false;
            var path=new NavMeshPath();
            if(!agent.CalculatePath(hit.position,path) || path.status!=NavMeshPathStatus.PathComplete) return false;
            agent.updateRotation=true;agent.isStopped=false;
            if(!agent.SetPath(path)) return false;
            step=state;deadline=Time.time+20;return true;
        }
        Vector3 Pickup(BoxStand s)=>s.fixture?s.fixture.Access:s.rack?s.rack.Access:FurnitureAccess.Point(s.transform,s.transform.position+s.transform.forward*1.05f);
        void FindJob()
        {
            next=Time.time+1;
            if(job==StaffRole.Chef){FindBatch();return;}
            if(job==StaffRole.Guard)
            {
                Status="경비 대기";
                var guest=staff.Troublemaker;
                if(guest && !staff.Responder && Go(guest.transform.position,Step.Intercept))
                {
                    staff.Responder=this;
                    Status="진상 손님 대응 중";
                    next=0;
                }
                return;
            }
            if(job==StaffRole.Server)
            {
                Status="서빙 대기";
                if(Handles(ServerDuty.Tables))
                foreach(var t in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                {
                    if(t.gameObject.scene!=gameObject.scene || !t.Assign(this)) continue;
                    table=t;
                    if(t.Dirty && Go(t.Service,Step.Serve)){Status="식탁 정리";return;}
                    if(t.Waiting)
                    {
                        shelf=t.Guest.Order.shelf;
                        if(shelf && shelf.visitPoint && Go(shelf.Visit,Step.Collect)){Status="주문 수령";return;}
                    }
                    Recall();
                }
                if(Handles(ServerDuty.Cleaning) && Time.time>=retryCleaning)
                {
                    foreach(var spot in staff.messes)
                    {
                        if(spot.cleaner || !Go(spot.Position,Step.ToMess)) continue;
                        spot.cleaner=this;
                        mess=spot;
                        Status="청소하러 이동 중";
                        next=0;
                        return;
                    }
                }
            }
            Status="서빙·진열 대기";
            if(Handles(ServerDuty.Baskets) && !Desk.basketRunner && Desk.returns && Desk.returns.childCount>0 && Desk.FindRack(transform.position,false) &&
                Go(Desk.BasketPickup,Step.GetBasket))
            {
                Desk.basketRunner=this;
                Status="장바구니 회수 중";
                return;
            }
            // Ingredient deliveries must not starve behind the cart/display loop.
            // Once tables and baskets are clear, give a pending cold/ambient
            // shipment the first actionable slot so storage jobs complete.
            if(Desk.kitchen && Handles(ServerDuty.Ingredients))
            {
                FindIngredients();
                if(step != Step.Search) return;
            }
            if(!Handles(ServerDuty.Cakes))
            {
                return;
            }
            var slots=Desk.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            if(Desk.kitchen && TryCart(slots)) return;
            foreach(var s in FindObjectsByType<BoxStand>(FindObjectsSortMode.None))
            {
                if((s.rack && s.rack.mobile) || s.gameObject.scene!=gameObject.scene || s.reservedBy || s.Covered || !s.Occupant || !s.Occupant.CanDisplay) continue;
                foreach(var dest in slots)
                {
                    if(!dest.visitPoint || dest.Error(s.Occupant,false)!=null || !Go(Pickup(s),Step.Pickup)) continue;
                    shelf=dest;stand=s;s.reservedBy=bag;Status="상품 수령 중";return;
                }
            }
            if(Desk.kitchen && Handles(ServerDuty.Ingredients)) FindIngredients();
        }
        void WorkRegister()
        {
            next=Time.time+.25f;
            if(!staff.TryRegister(out var point)){Status="계산대 자리 확인";return;}
            Vector3 delta=point-transform.position;
            delta.y=0;
            if(delta.sqrMagnitude>.45f*.45f)
            {
                Status="계산대로 이동";
                if(!agent.pathPending && (step!=Step.Register || !agent.hasPath || agent.pathStatus!=NavMeshPathStatus.PathComplete || (agent.destination-point).sqrMagnitude>.09f) && !Go(point,Step.Register)) Status="계산대 통로 확인";
                return;
            }
            agent.isStopped=true;
            agent.updateRotation=false;
            var dir=Desk.QueueStart-transform.position;
            dir.y=0;
            if(dir.sqrMagnitude>.01f) transform.rotation=Quaternion.LookRotation(dir);
            Status=Desk.Serving?"직접 결제 중":Desk.NeedsPacking?"떡 포장 중":"계산대 근무";
            if(Desk.StaffStep()) credit();
            next=Time.time+.55f;
        }
        void Update()
        {
            if(!staff || !agent || !agent.isOnNavMesh) return;
            if(driving && !FollowCart()) return;
            if(Time.time<next) return;
            if(job==StaffRole.Cashier){WorkRegister();return;}
            if(job==StaffRole.Rest){Status="휴식";next=Time.time+.5f;WaitAwayFromDoor();return;}
            if(step==Step.Sweeping)
            {
                if(mess==null || !mess.model || (transform.position-mess.Position).sqrMagnitude>1f)
                {Recall();return;}
                float progress=Mathf.Clamp01((Time.time-sweepStart)/Mathf.Max(.1f,staff.sweepSeconds));
                float swing=Mathf.Sin(progress*Mathf.PI*6);
                var head=mess.Position+transform.right*(swing*.24f);
                var grip=transform.position+Vector3.up*.95f+transform.forward*.15f;
                broom.SetPositionAndRotation(head,Quaternion.FromToRotation(Vector3.up,grip-head)*transform.rotation);
                mess.model.localScale=messScale*(1f-progress);
                if(progress>=1)
                {
                    staff.Clean(mess);
                    mess=null;
                    credit();
                    retryCleaning=Time.time+1.5f;
                    Recall();
                }
                return;
            }
            if(step==Step.Intercept)
            {
                var guest=staff.Troublemaker;
                if(!guest || staff.Responder!=this){Recall();return;}
                var delta=guest.transform.position-transform.position;
                delta.y=0;
                if(delta.sqrMagnitude<=1.5f*1.5f)
                {
                    agent.isStopped=true;
                    guest.Leave();
                    credit();
                    Recall();
                    Status="진상 손님 퇴장 완료";
                    next=Time.time+1f;
                }
                else if(!agent.pathPending && (!agent.hasPath || (agent.destination-guest.transform.position).sqrMagnitude>.25f))
                {
                    if(!Go(guest.transform.position,Step.Intercept)) Recall();
                    next=Time.time+.25f;
                }
                return;
            }
            if(step==Step.Search){FindJob();if(step==Step.Search) WaitAwayFromDoor();return;}
            if(agent.pathPending || agent.remainingDistance>(driving ? .17f : .32f))
            {
                if(Time.time>deadline) { if(cart) AbortTrip(); else Recall(); }
                return;
            }
            agent.isStopped=true;agent.updateRotation=false;
            if(step==Step.ToMess)
            {
                if(mess==null || !mess.model || (transform.position-mess.Position).sqrMagnitude>1f)
                {retryCleaning=Time.time+3f;Recall();return;}
                FaceWork(mess.model);
                step=Step.Sweeping;
                Status="바닥 청소 중";
                broom=staff.CreateBroom();
                broom.SetPositionAndRotation(mess.Position,transform.rotation);
                sweepStart=Time.time;
                messScale=mess.model.localScale;
                return;
            }
            if(cart){CartArrived();return;}
            if(step==Step.GetRaw || step==Step.StockRaw){StockIngredients();return;}
            if(step==Step.Cook || step==Step.FinishCook || step==Step.FetchTray){Cook();return;}
            if(step==Step.Collect || step==Step.Serve)
            {
                if(!table || table.Runner!=this){Recall();return;}
                if(step==Step.Collect && table.Waiting)
                {
                    var tray=GetComponent<CheckoutTray>();
                    if(!tray) tray=gameObject.AddComponent<CheckoutTray>();
                    tray.Carry(table.Guest.Order);Status="서빙 중";
                    if(!Go(table.Service,Step.Serve)) Recall();
                    return;
                }
                if(table.Finish(this)) credit();
                Recall();return;
            }
            if(step==Step.GetBasket)
            {
                returnRack=Desk.FindRack(transform.position,false);
                var pile=Desk.returns;
                var basket=pile.childCount>0 ? pile.GetChild(pile.childCount-1).GetComponent<CarryBox>() : null;
                if(!basket || basket.kind!=BoxKind.Basket || !bag.TryPickUp(basket) ||
                    !returnRack || !Go(TakeoutCounter.DropPoint(returnRack),Step.ReturnBasket)) Recall();
                else Status="장바구니 반납 중";
                return;
            }
            if(step==Step.ReturnBasket)
            {
                if(!returnRack || !returnRack.gameObject.activeInHierarchy ||
                    (TakeoutCounter.DropPoint(returnRack)-transform.position).sqrMagnitude>1f)
                {
                    returnRack=Desk.FindRack(transform.position,false);
                    if(!returnRack || !Go(TakeoutCounter.DropPoint(returnRack),Step.ReturnBasket)) Recall();
                    return;
                }
                var basket=bag.Held;
                if(basket && bag.RemoveHeld(basket))
                {
                    Desk.ReturnBasket(basket,false,returnRack);
                    credit();
                }
                Recall();
                return;
            }
            if(!stand || !shelf){Recall();return;}
            if(step==Step.Pickup)
            {
                if(!stand.Occupant || !stand.Occupant.CanDisplay || !bag.TryPickUp(stand.Occupant) || !Go(shelf.Visit,Step.Stock)) Recall();
                else Status="상품 운반 중";
                return;
            }
            if(step==Step.Stock)
            {
                transform.rotation=shelf.transform.rotation;
                if(shelf.MoveOne(bag.Held,false))
                {
                    Status="상품 진열 중";credit();next=Time.time+.25f;return;
                }
                Status=bag.Held.tray!=null?"쟁반 반납 중":"상자 반납 중";
                if(!Go(Pickup(stand),Step.Return)) Recall();
                return;
            }
            Recall();
        }
    }
}
