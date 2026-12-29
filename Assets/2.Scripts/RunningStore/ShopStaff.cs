using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Oisiku.Boxes
{
    public enum StaffRole { Rest, Server, Cashier, Guard, Chef }
    [System.Flags]
    internal enum ServerDuty { Tables=1, Cakes=2, Ingredients=4, Baskets=8, Cleaning=16, All=31 }
    public sealed partial class ShopStaff : MonoBehaviour
    {
        public TakeoutCounter desk;
        [Min(0)] public int hireCost=1200,wage=650;
        public Transform cashierPoint;
        class Worker
        {
            public StaffRole role;
            public int startDay;
            public StoreWorker actor;
            public int work,raise;
            public ServerDuty duties=ServerDuty.All;
        }
        readonly List<Worker> team=new List<Worker>();
        readonly string[] jobs={"휴식","서빙","계산","경비"};
        readonly string[] kitchenJobs={"휴식","서빙","계산","경비","요리"};
        string notice="";
        Worker pending,profile;
        bool confirmRaise;
        int Salary(Worker w)=>Mathf.RoundToInt(wage*(100+w.raise)/100f);
        int payrollDay,earnedWages;
        int Payroll
        {
            get
            {
                int total=payrollDay==desk.day.Day ? earnedWages : 0;
                foreach(var w in team) if(w.startDay<=desk.day.Day) total+=Salary(w);
                return total;
            }
        }
#if UNITY_EDITOR
        [Header("진상 손님 테스트 · 플레이 모드")]
        [Tooltip("영업 중 해고 없이 진상 손님 한 명씩 반복 호출합니다. 일반 손님 방문 수에 포함되지 않습니다.")]
        public bool repeatTroublemakers;
        float nextTest;
        internal bool TestDue => repeatTroublemakers && !trouble && Time.time>=nextTest;
        internal void StartTest(CustomerController guest)
        {
            trouble=guest;
            nextTest=Time.time+6f;
        }
#endif
        float resentment;
        int dismissedDay;
        CustomerController trouble;
        internal CustomerController Troublemaker => trouble && trouble.State==VisitState.Disturbing ? trouble : null;
        internal StoreWorker Responder {get;set;}
        public void CancelDismissal()=>pending=null;

        internal bool TryStartDisturbance(CustomerController guest)
        {
            int day=desk.day.Day;
#if UNITY_EDITOR
            if(trouble==guest) return true;
#endif
            if(resentment<=0 || trouble) return false;
            float chance=resentment*Mathf.Pow(.8f,day-dismissedDay)/(1f+desk.Reputation*.01f);
            if(Random.value>=chance) return false;
            resentment*=.5f;
            trouble=guest;
            return true;
        }

        int Severance(bool negotiated)=>Salary(pending)*(negotiated?18:12);
        bool Dismiss(Worker worker,bool negotiated)
        {
            if(worker==null || !team.Contains(worker) || !desk.day.Spend(Severance(negotiated),true)) return false;
            int day=desk.day.Day;
            if(payrollDay!=day){payrollDay=day;earnedWages=0;}
            if(desk.open && worker.startDay<=day) earnedWages+=Salary(worker);
            Stop(worker);
            team.Remove(worker);
            desk.day.StaffWages=Payroll;
            resentment=Mathf.Min(.5f,resentment*Mathf.Pow(.8f,day-dismissedDay)+(negotiated ? .025f : .10f));
            dismissedDay=day;
            return true;
        }
        string[] Roles => desk.kitchen ? kitchenJobs : jobs;
        public int Count=>team.Count;
        public Vector3 RegisterPoint=>FurnitureAccess.Point(transform,
            cashierPoint?cashierPoint.position:desk.transform.position+(desk.transform.position-desk.first.position),FurnitureAccess.Role.Service);
        public bool TryRegister(out Vector3 position)
        {
            position=RegisterPoint;
            Vector3 away=desk.transform.position-desk.QueueStart;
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
            team.Add(new Worker{startDay=desk.day.Day+(desk.open?1:0)});desk.day.StaffWages=Payroll;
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
            if(w.actor){w.actor.enabled=false;Destroy(w.actor.gameObject);w.actor=null;}
        }
        void OnDisable(){foreach(var w in team) Stop(w);}
        void Update()
        {
            if(!desk || !desk.day) return;
            TickDust();
            desk.day.StaffWages=Payroll;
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
                var agent=obj.GetComponent<NavMeshAgent>();
                if(!agent) agent=obj.AddComponent<NavMeshAgent>();
                agent.enabled=true;agent.speed=2.5f;ShopTraffic.Configure(agent);agent.stoppingDistance=.17f;
                w.actor=obj.AddComponent<StoreWorker>();
                w.actor.Init(this,agent,w.role,()=>w.work++);
                w.actor.Duties=w.duties;
                obj.SetActive(true);
            }
        }
        static readonly string[] dutyNames={"식탁 서빙 · 정리","떡 진열 · 운반대","재료 적재","장바구니 반납","바닥 청소"};
        internal bool CloseProfile()
        {
            if(profile==null) return false;
            confirmRaise=false;
            profile=null;
            return true;
        }
        void DrawProfile(BoxBarUI ui)
        {
            var w=profile;
            ui.Label("WorkerTitle",$"직원 {team.IndexOf(w)+1}  ·  {Roles[(int)w.role]}");
            ui.Label("WorkerData",$"일급 {Salary(w):N0}원   ·   인상 누계 {w.raise}%\n처리 {w.work}회    출근 {w.startDay}일차부터\n"+(w.actor?w.actor.Status:"대기 중"));
            int next=Mathf.Min(w.raise+8,30);
            if(next>w.raise && ui.Button("RaisePay",confirmRaise?$"일급 {Mathf.RoundToInt(wage*(100+next)/100f):N0}원으로 확정":"급여 인상  +"+(next-w.raise)+"%"))
            {
                if(confirmRaise){w.raise=next;desk.day.StaffWages=Payroll;}
                confirmRaise=!confirmRaise;
            }
            ui.Label("DutyTitle",w.role==StaffRole.Server?"서빙 업무  ·  다음 작업부터 적용":"서빙 배정 시 맡을 업무");
            for(int i=0;i<dutyNames.Length;i++)
            {
                var flag=(ServerDuty)(1<<i);
                if(!ui.Button("Duty"+i,((w.duties&flag)!=0?"[ON]    ":"[OFF]    ")+dutyNames[i])) continue;
                w.duties^=flag;
                if(w.actor) w.actor.Duties=w.duties;
            }
            if(ui.Button("PersonnelBack","직원 목록")) CloseProfile();
        }
        public void DrawTab(BoxBarUI ui)
        {
            ui.Panel("PadProfile",profile!=null);
            if(profile!=null){DrawProfile(ui);return;}
            ui.Label("Team",$"직원 {team.Count}/5    채용비 {hireCost:N0}원    기본 일급 {wage:N0}원    오늘 인건비 {Payroll:N0}원");
            if(ui.Button("Hire","직원 고용"))
            {
                CancelDismissal();
                notice=Hire()?"고용 완료 · 업무를 배정하세요":"잔액과 정원을 확인하세요";
            }
            for(int i=0;i<team.Count;i++)
            {
                var w=team[i];
                ui.Label("Employee"+i,$"직원 {i+1}    처리 {w.work}회\n"+(w.startDay>desk.day.Day?"Day "+w.startDay+" 출근":w.actor?w.actor.Status:Roles[(int)w.role]));
                if(pending==w)
                {
                    bool negotiated=ui.Button("Job"+i+"0","권고사직");
                    bool immediate=ui.Button("Job"+i+"1","즉시해고");
                    if(ui.Button("Fire"+i,"취소")) CancelDismissal();
                    if(negotiated || immediate)
                    {
                        notice=Dismiss(w,negotiated)?$"퇴직금 {Severance(negotiated):N0}원 지급 완료":"퇴직금이 부족합니다";
                        CancelDismissal();
                        break;
                    }
                    continue;
                }
                int next=ui.Tabs("Job"+i,(int)w.role,Roles);
                if(next!=(int)w.role) notice=Assign(i,(StaffRole)next)?"배정 완료":"계산 담당은 한 명만 가능합니다";
                if(ui.Button("Fire"+i,"해고")) pending=w;
                if(ui.HasPanel("PadProfile") && ui.Button("PadPerson"+i,"상세"))
                {CancelDismissal();profile=w;confirmRaise=false;}
            }
            ui.Label("Notice",pending!=null?$"직원 {team.IndexOf(pending)+1} 퇴직금  권고 {Severance(true):N0}원 / 즉시 {Severance(false):N0}원":notice);
            ui.Label("Rules",pending!=null?"권고사직은 진상 재방문 확률이 낮습니다. 즉시해고는 퇴직금이 적습니다.\n영업 중 해고 시 오늘 근무자의 일급은 마감 때 지급됩니다.":
                $"서빙 · 식탁, 진열, 바구니, 바닥 청소({messes.Count}곳)    경비 · 진상 손님 퇴장\n영업 중 채용 시 내일 출근 · 휴식도 급여 지급 · 요리는 Q로 메뉴 선택");
        }
    }
}
