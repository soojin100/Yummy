using System.Collections.Generic;
using UnityEngine;

namespace Oisiku.Boxes.Legacy
{
    // 테스트 매장용 고정 동선. 같은 복도에 입구, 진열대 방문점, 줄, 출구를 둔다.
    public sealed class TakeoutCounter : MonoBehaviour
    {
        public Transform entrance, exit, first, shelfRoot, customerModel;
        public WasteBin waste;
        [Min(1)] public float interval=8;
        [Min(.1f)] public float speed=1.8f;
        [Min(.7f)] public float spacing=.95f;
        [Min(1)] public int maxGuests=3;
        public bool open;
        public long Revenue {get;private set;}
        public int Sales {get;private set;}
        public int Reputation {get;private set;}
        public long Balance=>50000+Revenue;
        public bool Serving=>cashier;
        public Font font;
        class Guest
        {
            public Transform model;
            public DisplaySlot.Ticket ticket;
            public int state;
            public bool ready;
        }
        readonly List<Guest> guests=new List<Guest>(), line=new List<Guest>();
        float next;
        BoxInput cashier;
        int change;
        string feedback;
        bool Ready=>line.Count>0 && line[0].ready;
        public string Hint=>!open?"E  영업 시작":Ready?"E  계산  "+line[0].ticket.label+"   "+line[0].ticket.total+"원":"영업 중   대기 "+line.Count+"명";
        public void Use(BoxInput player)
        {
            if(!open) {open=true;next=0;return;}
            if(!Ready || cashier) return;
            cashier=player; cashier.atCounter=true; cashier.blocked=true;
            change=0;feedback="";
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
        }
        void Finish()
        {
            if(!cashier) return;
            cashier.atCounter=false;cashier.blocked=false;cashier=null;
            Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
        }
        void OnDisable()
        {
            Finish();
            foreach(var g in guests)
            {
                g.ticket.Cancel();
                if(g.model) Destroy(g.model.gameObject);
            }
            guests.Clear();line.Clear();
        }
        void Spawn()
        {
            if(!entrance || !exit || !first || !customerModel || !shelfRoot) return;
            var slots=shelfRoot.GetComponentsInChildren<DisplaySlot>();
            int start=Random.Range(0,slots.Length);
            for(int i=0;i<slots.Length;i++)
            {
                var s=slots[(start+i)%slots.Length];
                if(!s.visitPoint) continue;
                var order=s.Reserve(4);
                if(order==null) continue;
                var visual=Instantiate(customerModel,entrance.position,Quaternion.identity);
                visual.gameObject.SetActive(true);
                guests.Add(new Guest{model=visual,ticket=order});
                return;
            }
        }
        void RemoveFromLine(Guest g)
        {
            if(line.Count>0 && line[0]==g) Finish();
            if(line.Remove(g)) foreach(var other in line) other.ready=false;
        }
        void Update()
        {
            if(!open) return;
            if(Time.time>=next && guests.Count<maxGuests) {next=Time.time+interval;Spawn();}
            for(int i=guests.Count-1;i>=0;i--)
            {
                var g=guests[i];
                var s=g.ticket.shelf;
                if(!g.model || (g.state!=2 && (!s || !s.isActiveAndEnabled || !s.visitPoint)))
                {
                    g.ticket.Cancel();RemoveFromLine(g);
                    if(g.model) Destroy(g.model.gameObject);
                    guests.RemoveAt(i);continue;
                }
                Vector3 goal=g.state==0?s.visitPoint.position:g.state==1?
                    first.position-first.forward*spacing*line.IndexOf(g):exit.position;
                var delta=goal-g.model.position;
                if(delta.sqrMagnitude>.001f)
                {
                    g.model.rotation=Quaternion.LookRotation(delta);
                    g.model.position=Vector3.MoveTowards(g.model.position,goal,speed*Time.deltaTime);
                    continue;
                }
                if(g.state==0) {g.state=1;line.Add(g);}
                else if(g.state==1) {g.ready=true;g.model.rotation=first.rotation;}
                else {Destroy(g.model.gameObject);guests.RemoveAt(i);}
            }
        }
        void Pay()
        {
            var g=line[0];
            if(change!=1000-g.ticket.total) {feedback="거스름돈을 다시 확인하세요";return;}
            if(!g.ticket.Commit()) {Finish();return;}
            Revenue+=g.ticket.total;Sales++;
            Reputation+=Mathf.Max(0,(int)g.ticket.shelf.Grade-1)*g.ticket.amount;
            RemoveFromLine(g);g.state=2;
        }
        void Awake()
        {
            if(!font) font=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","Apple SD Gothic Neo","Noto Sans CJK KR","Arial"},16);
        }
        void OnGUI()
        {
            var old=GUI.matrix;
            var f=GUI.skin.font;
            if(font) GUI.skin.font=font;
            float scale=Mathf.Max(.1f,Mathf.Min(Screen.width/860f,Screen.height/500f));
            GUI.matrix=Matrix4x4.Scale(Vector3.one*scale);
            string loss=waste?"   폐기 원가 "+waste.Loss+"원":"";
            GUI.Box(new Rect(10,10,540,32),"보유 "+Balance+"원   매출 "+Revenue+"원   판매 "+Sales+"건   평판 "+Reputation+loss);
            if(cashier && Ready)
            {
                var t=line[0].ticket;
                GUILayout.BeginArea(new Rect(Screen.width/scale/2-220,Screen.height/scale/2-130,440,260),GUI.skin.window);
                GUILayout.Label(t.label+"     "+t.total+"원");
                GUILayout.Label("받은 돈 1,000원     돌려줄 돈 "+(1000-t.total)+"원     선택 "+change+"원");
                GUILayout.BeginHorizontal();
                foreach(int n in new[]{500,100,50,10})
                    if(GUILayout.Button(n+"원",GUILayout.Height(52))) change=Mathf.Min(2000,change+n);
                GUILayout.EndHorizontal();
                GUILayout.Label(feedback);
                if(GUILayout.Button("다시 세기")) {change=0;feedback="";}
                if(GUILayout.Button("거스름돈 건네기",GUILayout.Height(36))) Pay();
                if(GUILayout.Button("계산대에서 나오기")) Finish();
                GUILayout.EndArea();
            }
            GUI.skin.font=f;GUI.matrix=old;
        }
    }
}
