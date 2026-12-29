using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public enum StaffRole { Rest, Stock, Cashier,Server,Chef }
    public sealed class ShopStaff : MonoBehaviour
    {
        public TakeoutCounter desk;
        [Min(0)] public int hireCost=1200,wage=650;
        public Transform cashierPoint;
        class Worker
        {
            public StaffRole role;
            public int startDay;
            public StoreWorker actor;
            public int work;
        }
        readonly List<Worker> team=new List<Worker>();
        readonly string[] jobs={"휴식","진열","계산","서빙"};
        readonly string[] kitchenJobs={"휴식","진열","계산","서빙","요리"};
        string notice="";
        string[] Roles => desk.kitchen ? kitchenJobs : jobs;
        public int Count=>team.Count;
        public Vector3 RegisterPoint=>cashierPoint?cashierPoint.position:desk.transform.position+(desk.transform.position-desk.first.position);
        public bool TryRegister(out Vector3 position)
        {
            position=RegisterPoint;
            Vector3 away=desk.transform.position-desk.first.position;
            away.y=0;
            if(away.sqrMagnitude<.01f) return false;
            away.Normalize();
            var side=Vector3.Cross(Vector3.up,away);
            foreach(float offset in new[]{0f,.25f,-.25f,.5f,-.5f})
            {
                if(!NavMesh.SamplePosition(RegisterPoint+side*offset,out var hit,.44f,NavMesh.AllAreas)) continue;
                if(Vector3.Dot(hit.position-desk.transform.position,away)<.5f) continue;
                position=hit.position;return true;
            }
            return false;
        }
        public int Eligible {get {int n=0;foreach(var w in team) if(w.startDay<=desk.day.Day) n++;return n;}}
        public int StartDay(int i)=>team[i].startDay;
        public bool Hire()
        {
            if(team.Count>=5 || !desk.day.Spend(hireCost,true)) return false;
            team.Add(new Worker{startDay=desk.day.Day+(desk.open?1:0)});desk.day.StaffWages=Eligible*wage;
            return true;
        }
        public bool Assign(int index,StaffRole role)
        {
            if(index<0 || index>=team.Count || (int)role<0 || (int)role>=Roles.Length) return false;
            var w=team[index];
            if(role==StaffRole.Cashier && team.Exists(x=>x!=w && x.role==role)) return false;
            if(w.role!=role && w.actor) w.actor.ChangeRole(role);
            w.role=role;return true;
        }
        void Stop(Worker w)
        {
            if(w.actor){w.actor.Recall();Destroy(w.actor.gameObject);w.actor=null;}
        }
        void OnDisable(){foreach(var w in team) Stop(w);}
        void Update()
        {
            if(!desk || !desk.day) return;
            desk.day.StaffWages=Eligible*wage;
            bool working=desk.open || desk.day.Phase==DayPhase.Closing;
            for(int i=0;i<team.Count;i++)
            {
                var w=team[i];
                if(!working || w.startDay>desk.day.Day || (w.role==StaffRole.Rest && !w.actor) || (w.role==StaffRole.Cashier && team.FindIndex(x=>x.role==StaffRole.Cashier && x.startDay<=desk.day.Day)!=i)){Stop(w);continue;}
                if(w.actor || !desk.customerModel || !desk.entrance) continue;
                if(!ShopTraffic.Entry(desk.entrance,out var spawn)) continue;
                var obj=Instantiate(desk.customerModel.gameObject,spawn,Quaternion.identity);
                obj.name="직원 "+(i+1);
                var customer=obj.GetComponent<CustomerController>();if(customer) customer.enabled=false;
                var block=new MaterialPropertyBlock();
                block.SetColor("_Color",Color.green);block.SetColor("_BaseColor",new Color(.15f,.72f,.44f));
                foreach(var r in obj.GetComponentsInChildren<Renderer>(true)) r.SetPropertyBlock(block);
                var agent=obj.GetComponent<NavMeshAgent>();
                if(!agent) agent=obj.AddComponent<NavMeshAgent>();
                agent.enabled=true;agent.speed=2.5f;ShopTraffic.Configure(agent);agent.stoppingDistance=.17f;
                w.actor=obj.AddComponent<StoreWorker>();
                w.actor.Init(this,agent,w.role,()=>w.work++);
                obj.SetActive(true);
            }
        }
        public void DrawTab(BoxBarUI ui)
        {
            ui.Label("Team",$"직원 {team.Count}/5    채용비 {hireCost:N0}원    1인 일급 {wage:N0}원    오늘 인건비 {Eligible*wage:N0}원");
            if(ui.Button("Hire","직원 고용"))
                notice=Hire()?"고용 완료 · 업무를 배정하세요":"잔액과 정원을 확인하세요";
            ui.Label("Notice",notice);
            for(int i=0;i<team.Count;i++)
            {
                var w=team[i];
                ui.Label("Employee"+i,$"직원 {i+1}    처리 {w.work}회\n"+(w.startDay>desk.day.Day?"Day "+w.startDay+" 출근":w.actor?w.actor.Status:Roles[(int)w.role]));
                int next=ui.Tabs("Job"+i,(int)w.role,Roles);
                if(next!=(int)w.role) notice=Assign(i,(StaffRole)next)?"배정 완료":"계산 담당은 한 명만 가능합니다";
            }
            ui.Label("Rules","영업 중 채용 시 내일부터 근무 및 급여 적용 · 휴식도 급여 지급\n진열 · 재료와 떡 적재, 바구니 반납    요리 · Q로 선택한 메뉴 반복 생산");
        }
    }
}
