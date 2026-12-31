using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public sealed partial class StoreWorker
    {
        TrayRack cart;
        bool driving,collectAfterReturn;
        float normalSpeed,normalStop,retryCart;
        readonly Dictionary<BoxStand,BoxStand> homes=new();
        readonly HashSet<DisplaySlot> skipped=new();
        BoxStand loading;
        Vector3 cartGoal;

        bool TryCart(DisplaySlot[] displays)
        {
            if(Time.time<retryCart) return false;
            var racks=FindObjectsByType<TrayRack>(FindObjectsSortMode.None);
            foreach(var candidate in racks)
            {
                if(!candidate.mobile || candidate.gameObject.scene!=gameObject.scene ||
                    candidate.Driver || Time.time<candidate.StaffAvailableAt) continue;
                bool needed=(candidate.transform.position-candidate.Parking).sqrMagnitude>.04f;
                foreach(var room in racks)
                {
                    if(room.mobile || room.gameObject.scene!=gameObject.scene) continue;
                    foreach(var level in room.Levels)
                    {
                        if(level.reservedBy) continue;
                        if(!level.Occupant)
                        {
                            foreach(var slot in candidate.Levels)
                                if(slot.Occupant && slot.Occupant.Quantity==0) needed=true;
                        }
                        else if(candidate.Select(candidate.transform.position,true) && CanSell(level.Occupant,displays))
                            needed=true;
                    }
                }
                foreach(var slot in candidate.Levels)
                    if(CanSell(slot.Occupant,displays)) needed=true;
                if(!needed || !candidate.Claim(this)) continue;
                cart=candidate;
                if(!Go(cart.Handle,Step.CartHandle)){ReleaseCart();continue;}
                Status="운반대 수령 중";
                return true;
            }
            return false;
        }

        static bool CanSell(CarryBox tray,DisplaySlot[] displays)
        {
            if(!tray || !tray.CanDisplay) return false;
            foreach(var display in displays)
                if(display.visitPoint && display.Error(tray,false)==null) return true;
            return false;
        }

        // The navigation agent tracks the cart centre while the worker walks behind the handle.
        bool FollowCart()
        {
            var point=agent.nextPosition;
            point.y=cart.transform.position.y;
            var delta=agent.desiredVelocity;
            delta.y=0;
            var rotation=cart.transform.rotation;
            if(!agent.isStopped && delta.sqrMagnitude>.01f)
                rotation=Quaternion.RotateTowards(rotation,Quaternion.LookRotation(delta),360f*Time.deltaTime);
            var offset=cart.HandleOffset;
            var handle=point+rotation*offset;
            if(NavMesh.Raycast(point,handle,out var hit,NavMesh.AllAreas))
            {
                // Turn the handle into the aisle when a tight corner blocks the worker.
                handle=hit.position;
                for(int n=1;n<=8;n++)
                {
                    var direction=Quaternion.Euler(0,(n%2==0 ? -1 : 1)*((n+1)/2)*45,0)*rotation*Vector3.forward;
                    var alternative=point+Quaternion.LookRotation(direction)*offset;
                    if(NavMesh.Raycast(point,alternative,out _,NavMesh.AllAreas)) continue;
                    handle=alternative;
                    rotation=Quaternion.LookRotation(direction);
                    break;
                }
            }
            if(!cart.TryMove(point,rotation,navigating:true))
            {
                agent.nextPosition=cart.transform.position;
                if(Time.time>deadline){retryCart=Time.time+5;Recall();}
                return false;
            }
            handle.y=agent.nextPosition.y;
            transform.SetPositionAndRotation(handle,rotation);
            return true;
        }

        bool Drive(Vector3 goal,Step action)
        {
            if(!Go(goal,action)) return false;
            cartGoal=goal;
            agent.updateRotation=false;
            next=Time.time+.12f;
            return true;
        }

        void CartArrived()
        {
            if(step==Step.CartHandle)
            {
                if((cart.Handle-transform.position).sqrMagnitude>.55f){AbortTrip();return;}
                normalSpeed=agent.speed;
                normalStop=agent.stoppingDistance;
                var behind=transform.position;
                if(!agent.Warp(cart.transform.position)){AbortTrip();return;}
                agent.updatePosition=false;
                agent.updateRotation=false;
                agent.speed=1.85f;
                agent.stoppingDistance=.06f;
                driving=true;
                transform.position=behind;
                if(!FollowCart()){if(driving) Recall();return;}
                collectAfterReturn=true;
                UnloadNext();
                return;
            }
            if((cart.transform.position-cartGoal).sqrMagnitude>1.0f){AbortTrip();return;}
            if(step==Step.CartLoad)
            {
                var source=homes[loading];
                if(source && source.Occupant && !loading.Occupant && TransferTray(source,loading))
                    credit();
                else {AbortTrip();return;}
                LoadNext();
            }
            else if(step==Step.CartStock)
            {
                if(shelf && loading && shelf.MoveOne(loading.Occupant,false))
                {
                    credit();
                    next=Time.time+.2f;
                    return;
                }
                StockNext();
            }
            else if(step==Step.CartUnload)
            {
                var home=homes[loading];
                if(!home || !TransferTray(loading,home)){AbortTrip();return;}
                homes.Remove(loading);
                home.reservedBy=null;
                UnloadNext();
            }
            else if(step==Step.CartPark)
            {
                if(!cart.TryMove(cart.Parking,cart.ParkRotation))
                {
                    retryCart=Time.time+4;
                    Recall();
                    return;
                }
                transform.SetPositionAndRotation(cart.Handle,cart.ParkRotation);
                Status="운반대 반납 완료";
                Recall();
            }
        }

        bool TransferTray(BoxStand from, BoxStand to)
        {
            if(to.Occupant || !bag.TryPickUp(from.Occupant)) return false;
            if(bag.TryPlace(to)) return true;
            bag.TryPlace(from);
            return false;
        }

        void LoadNext()
        {
            var displays=Desk.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            foreach(var slot in cart.Levels)
            {
                if(slot.Occupant) continue;
                foreach(var rack in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
                {
                    if(rack.mobile || rack.gameObject.scene!=gameObject.scene) continue;
                    foreach(var level in rack.Levels)
                    {
                        if(level.reservedBy || !CanSell(level.Occupant,displays)) continue;
                        if(!Drive(rack.Access,Step.CartLoad)) continue;
                        level.reservedBy=bag;
                        homes.Add(slot,level);
                        loading=slot;
                        Status="운반대에 쟁반 적재 중";
                        next=Time.time+.4f;
                        return;
                    }
                }
                break;
            }
            StockNext();
        }

        void StockNext()
        {
            var displays=Desk.shelfRoot.GetComponentsInChildren<DisplaySlot>();
            foreach(var slot in cart.Levels)
            {
                if(!slot.Occupant || !slot.Occupant.CanDisplay) continue;
                foreach(var display in displays)
                {
                    if(!display.visitPoint || skipped.Contains(display) || display.Error(slot.Occupant,false)!=null) continue;
                    if(!Drive(display.Visit,Step.CartStock)){skipped.Add(display);continue;}
                    shelf=display;
                    loading=slot;
                    Status="운반대에서 떡 진열 중";
                    return;
                }
            }
            shelf=null;
            UnloadNext();
        }

        void UnloadNext()
        {
            foreach(var slot in cart.Levels)
            {
                if(!slot.Occupant) continue;
                if(!homes.TryGetValue(slot,out var home))
                {
                    if(slot.Occupant.Quantity>0) continue;
                    foreach(var rack in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
                    {
                        if(rack.mobile || rack.gameObject.scene!=gameObject.scene) continue;
                        home=rack.Select(rack.transform.position,true);
                        if(home) break;
                    }
                    if(!home) continue;
                    home.reservedBy=bag;
                    homes.Add(slot,home);
                }
                if(!Drive(home.rack.Access,Step.CartUnload)) continue;
                loading=slot;
                Status=slot.Occupant.Quantity==0?"빈 쟁반 반납 중":"남은 떡 반납 중";
                next=Time.time+.4f;
                return;
            }
            if(collectAfterReturn)
            {
                collectAfterReturn=false;
                LoadNext();
                return;
            }
            Park();
        }

        void Park()
        {
            Status="운반대 주차 중";
            if(!Drive(cart.Parking,Step.CartPark)) Recall();
        }

        void AbortTrip()
        {
            retryCart=Time.time+5;
            if(driving && step!=Step.CartPark) Park();
            else Recall();
        }

        void ReleaseCart()
        {
            if(driving && agent)
            {
                agent.speed=normalSpeed;
                agent.stoppingDistance=normalStop;
                if(agent.isOnNavMesh)
                {
                    agent.ResetPath();
                    if(NavMesh.SamplePosition(transform.position,out var hit,.8f,NavMesh.AllAreas))
                        agent.Warp(hit.position);
                }
                agent.updatePosition=true;
                agent.updateRotation=true;
            }
            driving=false;
            collectAfterReturn=false;
            foreach(var level in homes.Values)
                if(level && level.reservedBy==bag) level.reservedBy=null;
            homes.Clear();
            skipped.Clear();
            loading=null;
            if(cart) cart.ReleaseDriver(this);
            cart=null;
        }
    }
}
