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
            foreach(var t in FindObjectsOfType<DiningTable>())
                if(t.gameObject.scene==gameObject.scene && t.Claim(guest)) return t;
            return null;
        }
        public void SpawnIfDue(TakeoutCounter desk,DayManager day)
        {
            if(day.Phase!=DayPhase.Open || day.Visits>=dailyLimit || Time.time<next ||
                Count>=desk.maxGuests) return;
            next=Time.time+Mathf.Max(1,desk.interval/desk.pricing.Traffic(desk.shelfRoot,day));
            if(!NavMesh.SamplePosition(desk.entrance.position,out var entry,.7f,NavMesh.AllAreas)) return;
            var model=Instantiate(desk.customerModel,entry.position,Quaternion.identity);
            var agent=model.GetComponent<NavMeshAgent>();
            if(!agent) agent=model.gameObject.AddComponent<NavMeshAgent>();
            agent.radius=.29f;agent.height=1.7f;agent.speed=desk.speed;
            agent.avoidancePriority=Random.Range(25,75);
            agent.stoppingDistance=.13f;agent.angularSpeed=540;agent.enabled=true;
            var guest=model.GetComponent<CustomerController>();
            if(!guest) guest=model.gameObject.AddComponent<CustomerController>();
            guest.enabled=true;
            model.gameObject.SetActive(true);
            active.Add(guest);day.Visit();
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
