using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public enum VisitState { ToRack, Browsing, Inspecting, ToSeat, Seated, Eating, Queuing, Waiting, Leaving, Disturbing }
    public sealed class CustomerController : MonoBehaviour
    {
        public VisitState State {get;private set;}
        public DisplaySlot.Ticket Order {get;private set;}
        CustomerManager manager;
        ShopStaff staff;
        CheckoutTray tray;
        CarryBox basket;
        Transform pickupRack;
        TakeoutCounter desk;
        NavMeshAgent agent;
        DisplaySlot[] options;
        DisplaySlot target;
        int remaining,index,queueIndex=-1;
        float sensitivity;
        readonly System.Collections.Generic.HashSet<(string,BoxGrade)> rejected=
            new System.Collections.Generic.HashSet<(string,BoxGrade)>();
        float deadline,inspectUntil,waitUntil;
        bool removed;
        DiningTable table;
        public bool DineIn {get;private set;}
        bool consumed;
        float mealEnd;
        public bool Uses(Transform item)=>target && target.transform==item && State!=VisitState.Leaving;
        internal void Served()
        {
            State=VisitState.Eating;
            mealEnd=Time.time+manager.eatingSeconds;
        }
        void Vacate()
        {
            if(table){table.Vacate(this);Pose(false);}
            table=null;
        }
        readonly System.Collections.Generic.List<Transform> legs=new System.Collections.Generic.List<Transform>();
        void Pose(bool sit)
        {
            if(!sit)
            {
                foreach(var leg in legs) if(leg) leg.localPosition-=Vector3.forward*.28f;
                legs.Clear();return;
            }
            foreach(Transform t in transform)
            {
                if(Mathf.Abs(t.localPosition.y-.22f)>.01f || !t.GetComponent<Renderer>()) continue;
                legs.Add(t);t.localPosition+=Vector3.forward*.28f;
            }
        }
        void EndOrder()
        {
            if(basket && desk){desk.ReturnBasket(basket,false);basket=null;}
            Vacate();
            if(Order!=null && Order.Open)
            {
                if(consumed) Order.Commit();
                else Order.Cancel();
            }
        }

        internal void Init(CustomerManager m,TakeoutCounter d,NavMeshAgent a)
        {
            manager=m;desk=d;agent=a;
            staff=d.GetComponent<ShopStaff>();
            if(staff && staff.TryStartDisturbance(this))
            {
                State=VisitState.Disturbing;
                gameObject.name="진상 손님";
                var tint=new MaterialPropertyBlock();
                tint.SetColor("_BaseColor",Color.red);
                tint.SetColor("_Color",Color.red);
                foreach(var part in GetComponentsInChildren<Renderer>(true)) part.SetPropertyBlock(tint);
                staff.DropMess(transform.position,ShopStaff.MessKind.Spill);
                Walk(d.BasketDrop);
                deadline=Time.time+20f;
                return;
            }
            options=d.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            sensitivity=Random.Range(.75f,1.25f);
            remaining=options.Length;
            index=Random.Range(0,remaining);
            table=manager.SeatFor(this);
            if(table && Walk(table.Seat)){State=VisitState.ToSeat;DineIn=true;return;}
            Vacate();
            State=VisitState.ToRack;
            SeekBasket();
        }
        void SeekBasket()
        {
            pickupRack=desk.FindRack(transform.position,true);
            if(!pickupRack || !Walk(TakeoutCounter.DropPoint(pickupRack))) Leave();
        }
        bool Walk(Vector3 point)
        {
            if(!agent.isOnNavMesh || !NavMesh.SamplePosition(point,out var hit,.65f,NavMesh.AllAreas)) return false;
            var path=new NavMeshPath();
            if(!agent.CalculatePath(hit.position,path) || path.status!=NavMeshPathStatus.PathComplete) return false;
            agent.updateRotation=true;agent.isStopped=false;
            deadline=Time.time+manager.travelTimeout;
            return agent.SetPath(path);
        }
        void Browse()
        {
            State=VisitState.Browsing;
            while(remaining>0)
            {
                remaining--;
                target=options[index++%options.Length];
                if(!target || !target.isActiveAndEnabled || !target.visitPoint) continue;
                target.pricing=desk.pricing;
                if(rejected.Contains((target.ItemId,target.Grade))) continue;
                if(target.Available<4 && remaining>0) continue;
                if(Walk(target.Visit)) return;
            }
            if(rejected.Count>0) desk.day.RecordPriceExit();
            Leave();
        }
        void Face(Vector3 direction)
        {
            agent.isStopped=true;agent.updateRotation=false;
            direction.y=0;
            if(direction.sqrMagnitude>.001f) transform.rotation=Quaternion.LookRotation(direction);
        }
        void Update()
        {
            if(removed || !manager) return;
            if(!agent.isOnNavMesh || !desk || !desk.isActiveAndEnabled){Remove();return;}
            if(State==VisitState.Disturbing)
            {
                if(Time.time>=deadline)
                {
                    desk.day.RecordDisturbance();
                    Leave();
                }
                return;
            }
            if(State==VisitState.ToRack)
            {
                if(Time.time>=deadline){Leave();return;}
                if(agent.pathPending || agent.remainingDistance>agent.stoppingDistance+.08f) return;
                if(!pickupRack || !pickupRack.gameObject.activeInHierarchy ||
                    (TakeoutCounter.DropPoint(pickupRack)-transform.position).sqrMagnitude>1f)
                { SeekBasket();return; }
                basket=desk.Borrow(transform,pickupRack);
                if(basket) Browse();
                else SeekBasket();
                return;
            }
            if(State==VisitState.ToSeat)
            {
                if(!table || Time.time>=deadline){Leave();return;}
                if(agent.pathPending || agent.remainingDistance>.22f) return;
                Face(table.transform.position-transform.position);
                State=VisitState.Seated;Pose(true);
                waitUntil=Time.time+manager.patience;
                foreach(var s in options)
                {
                    if(!s || !s.isActiveAndEnabled || !s.visitPoint || s.Available<4 || desk.pricing.Recipe(s.ItemId)?.CountsForDining==false) continue;
                    s.pricing=desk.pricing;
                    if(Random.value>desk.pricing.Chance(s.Price,s.Grade,sensitivity,s.ItemId)) continue;
                    Order=s.Reserve(4);
                    if(Order!=null){target=s;return;}
                }
                Leave();return;
            }
            if(State==VisitState.Seated)
            {
                if(!table || Time.time>=waitUntil) Leave();
                return;
            }
            if(State==VisitState.Eating)
            {
                if(Time.time<mealEnd) return;
                consumed=true;
                Vacate();
                Order.FinishMeal();
                desk.Join(this);State=VisitState.Queuing;
                waitUntil=Time.time+manager.patience;
            }
            if(State==VisitState.Inspecting)
            {
                if(Time.time<inspectUntil) return;
                if(!target || !target.isActiveAndEnabled || target.Available<4){Browse();return;}
                var key=(target.ItemId,target.Grade);
                if(rejected.Contains(key)){Browse();return;}
                float chance=desk.pricing.Chance(target.Price,target.Grade,sensitivity,target.ItemId);
                if(chance<1f && Random.value>=chance)
                {
                    rejected.Add(key);
                    Browse();
                    return;
                }
                Order=target.Reserve(4);
                if(Order==null){Browse();return;}
                tray=GetComponent<CheckoutTray>();
                if(!tray) tray=gameObject.AddComponent<CheckoutTray>();
                tray.Carry(Order);
                desk.Join(this);
                State=VisitState.Queuing;
                waitUntil=Time.time+manager.patience;
            }
            if(State==VisitState.Queuing || State==VisitState.Waiting)
            {
                if(!Order.shelf || !Order.shelf.isActiveAndEnabled){Leave();return;}
                if(desk.IsServing(this)) waitUntil=Time.time+manager.patience;
                if(!consumed && Time.time>=waitUntil){Leave();return;}
                int position=desk.Position(this);
                if(position<0){Leave();return;}
                if(position!=queueIndex)
                {
                    queueIndex=position;
                    State=VisitState.Queuing;
                    if(!Walk(desk.QueueStart-desk.first.forward*desk.spacing*position)){Leave();return;}
                }
                if(State==VisitState.Waiting) return;
            }
            if(Time.time>=deadline)
            {
                if(State==VisitState.Leaving) Remove();
                else if(State==VisitState.Browsing) Browse();
                else Leave();
                return;
            }
            if(agent.pathPending || agent.remainingDistance>agent.stoppingDistance+.08f) return;
            if(State==VisitState.Leaving){Remove();return;}
            if(State==VisitState.Browsing)
            {
                if(!target){Browse();return;}
                Face(target.transform.position-transform.position);
                inspectUntil=Time.time+1.15f;
                State=VisitState.Inspecting;
            }
            else if(State==VisitState.Queuing)
            {
                Face(desk.first.forward);
                if(queueIndex==0 && !DineIn)
                {
                    desk.ReturnBasket(basket,true);
                    basket=null;
                    tray.Present(desk);
                }
                State=VisitState.Waiting;
            }
        }
        internal bool Ready=>State==VisitState.Waiting && queueIndex==0;
        internal void Leave(bool paid=false)
        {
            if(State!=VisitState.Disturbing && State!=VisitState.Leaving && staff &&
                Random.value<staff.litterChance)
                staff.DropMess(transform.position,ShopStaff.MessKind.Wrapper);
            if(tray && paid) tray.TakeBag();
            else if(tray) tray.Clear();
            EndOrder();
            desk.Unlink(this);
            State=VisitState.Leaving;
            if(!Walk(desk.exit.position)) Remove();
        }
        void Cleanup()
        {
            if(removed) return;
            removed=true;
            if(tray) tray.Clear();
            EndOrder();
            if(desk) desk.Unlink(this);
            if(manager) manager.Forget(this);
        }
        void OnDisable()=>Cleanup();
        internal void Remove(){Cleanup();Destroy(gameObject);}
    }
}
