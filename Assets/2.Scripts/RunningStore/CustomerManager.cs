using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public sealed class CustomerManager : MonoBehaviour
    {
        [Min(1)] public int dailyLimit=18;
        [Min(1)] public float patience=90;
        [Min(1)] public float travelTimeout=22;
        readonly HashSet<CustomerController> active=new HashSet<CustomerController>();
        public int Count=>active.Count;
        float next;
        [Range(0,1)] public float diningChance=.5f;
        [Min(1)] public float eatingSeconds=5;
        internal DiningTable SeatFor(CustomerController guest)
        {
            if(diningChance<=0 || (diningChance<1 && Random.value>diningChance)) return null;
            foreach(var t in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                if(t.gameObject.scene==gameObject.scene && t.Claim(guest)) return t;
            return null;
        }
        public void SpawnIfDue(TakeoutCounter desk,DayManager day)
        {
            if(day.Phase!=DayPhase.Open || Count>=desk.maxGuests) return;
            bool test=false;
#if UNITY_EDITOR
            var staff=desk.GetComponent<ShopStaff>();
            test=staff && staff.TestDue;
#endif
            if(!test && (day.Visits>=dailyLimit || Time.time<next)) return;
            if(!ShopTraffic.Entry(desk.entrance,out var entry)) return;
            if(!test) next=Time.time+Mathf.Max(1,desk.interval/desk.pricing.Traffic(desk.shelfRoot,day));
            var model=Instantiate(desk.customerModel,entry,Quaternion.identity);
            var agent=model.GetComponent<NavMeshAgent>();
            if(!agent) agent=model.gameObject.AddComponent<NavMeshAgent>();
            ShopTraffic.Configure(agent);agent.speed=desk.speed;
            agent.stoppingDistance=.13f;agent.angularSpeed=540;agent.enabled=true;
            var guest=model.GetComponent<CustomerController>();
            if(!guest) guest=model.gameObject.AddComponent<CustomerController>();
            guest.enabled=true;
            model.gameObject.SetActive(true);
            active.Add(guest);
            if(!test) day.Visit();
#if UNITY_EDITOR
            else staff.StartTest(guest);
#endif
            guest.Init(this,desk,agent);
        }
        internal void Forget(CustomerController g)=>active.Remove(g);
        internal void ResetGuests()
        {
            foreach(var g in new List<CustomerController>(active)) if(g) g.Remove();
            active.Clear();next=0;
        }
    }
}
