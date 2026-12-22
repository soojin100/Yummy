using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

namespace RainbowBridge
{
    // 추가: 떡집 전용 세션. 기존 매장의 경제, 주문, 머지 진행과 분리한다.
    public sealed class RiceShop : MonoBehaviour
    {
        [SerializeField, Min(1)] int piecesPerBox = 6;
        [SerializeField, Min(1)] int boxesPerTray = 4;
        [SerializeField, Min(.1f)] float holdSeconds = .7f;
        [SerializeField, Min(1)] float autoSeconds = 35;
        readonly string[] menus = { "백설기", "쑥설기", "딸기설기" };
        readonly string[] steps = { "쌀가루 체치기", "시루 찌기", "한 판 자르기" };
        readonly string[] marks = { "BAD", "NOT BAD", "OKAY", "GOOD", "PERFECT" };
        readonly string[] grades = { "D", "C", "B", "A", "S" };
        readonly string[] fixtures = { "시루 작업대", "일반 진열대", "계산대", "냉장 진열대", "냉동 진열대" };
        readonly string[] goods = { "분쇄기  ·  쑥설기 추가", "과즙기  ·  딸기설기 추가", "테이블", "의자 두 개", "냉장 진열대", "냉동 진열대", "직원 고용  ·  자동 진열", "자동 시루  ·  직원 필요" };
        readonly int[] price = { 120, 180, 100, 80, 150, 220, 240, 300 };
        readonly bool[] bought = new bool[8];
        // 추가: 씬에 배치한 설비와 손님 위치를 직접 참조한다.
        [SerializeField] Transform[] spots;
        [SerializeField] GameObject[] upgrades;
        [SerializeField] Transform pickup, seat;
        Vector3 knifeRest;
        readonly int[] shelfIds = { 1,3,4 };
        readonly int[] capacity = { 1,2,3 };
        class Tray { public int menu, grade, boxes; }
        readonly Queue<Tray>[] stock = { new(),new(),new() };
        readonly List<GameObject>[] pieces = { new(),new(),new() };
        readonly Color[] rice = { new Color32(255,244,211,255), new Color32(159,190,108,255), new Color32(251,156,163,255) };
        readonly Color wood = new Color32(139,78,52,255), honey = new Color32(224,162,91,255),
            jade = new Color32(46,112,98,255), cream = new Color32(255,238,201,255);
        [SerializeField] CharacterController body;
        [SerializeField] Camera eye;
        Tray held;
        [SerializeField] Transform guest, cutter;
        [SerializeField] GameObject slab;
        readonly List<GameObject> cutPieces = new();
        GameObject mess;
        int cash, sold, menu, order, focus = -1, stage = -1, sum, last, incident;
        float pitch = 12, hold, clock, goal, pause, noticeTime, automatic, nextOrder;
        bool shop, dine, released;
        string notice;
        int MenuCount => 1 + (bought[0]?1:0) + (bought[1]?1:0);
        bool Seating => MenuCount >= 2 && bought[2] && bought[3];
        bool Active(int i) => i < 3 || bought[i+1];

        void Start()
        {
            if (GameManager.Instance) GameManager.Instance.gameObject.SetActive(false);
            BindUI();
            knifeRest = cutter.localPosition;
            pitch = Mathf.DeltaAngle(0, eye.transform.localEulerAngles.x);
            foreach (var item in upgrades) item.SetActive(false);
            Lock(true);
        }

        void Lock(bool value)
        {
            Cursor.lockState = value ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !value;
            released = !value;
            hold = 0;
        }
        void OnDisable() => Lock(false);
        void Say(string text) { notice = text; noticeTime = 2.8f; }

        void Update()
        {
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null || !eye) return;
            if (k.escapeKey.wasPressedThisFrame)
            {
                if (shop) shop = false;
                else Lock(!released);
                return;
            }
            if (released || Cursor.lockState != CursorLockMode.Locked)
            {
                if (m.leftButton.wasPressedThisFrame) Lock(true);
                return;
            }
            float dt = Time.deltaTime;
            noticeTime -= dt;
            if (stage < 0 && k.bKey.wasPressedThisFrame) { shop = !shop; hold = 0; return; }
            if (shop)
            {
                for (int i=0;i<goods.Length;i++)
                    if (k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) Buy(i);
                return;
            }
            TickStore(dt);
            if (stage >= 0) { Cook(dt,m.leftButton.wasPressedThisFrame); return; }
            var delta = m.delta.ReadValue() * .12f;
            body.transform.Rotate(0,delta.x,0);
            pitch = Mathf.Clamp(pitch-delta.y,-70,75);
            eye.transform.localRotation = Quaternion.Euler(pitch,0,0);
            var move = new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,
                (k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
            body.Move((body.transform.TransformDirection(move.normalized)*3.6f-Vector3.up)*dt);
            if (k.qKey.wasPressedThisFrame) menu = (menu+1)%MenuCount;
            int target = -1;
            float best = .87f;
            for (int i=0;i<spots.Length;i++)
            {
                if (!Active(i)) continue;
                Vector3 offset = spots[i].position-eye.transform.position;
                float dot = Vector3.Dot(eye.transform.forward,offset.normalized);
                if (offset.magnitude < 2.65f && dot > best) { best=dot; target=i; }
            }
            if (focus != target || !k.eKey.isPressed) hold=0;
            focus=target;
            if (focus >= 0 && k.eKey.isPressed && hold >= 0)
            {
                hold += dt;
                if (hold >= holdSeconds) { hold=-1; Use(); }
            }
        }

        // 추가: 한 단계당 한 클릭으로 한 판 전체를 판정한다.
        void Use()
        {
            if (focus == 0)
            {
                if (held != null) { Say("들고 있는 떡을 먼저 진열하세요"); return; }
                slab.SetActive(true);
                slab.GetComponent<Renderer>().SetPropertyBlock(Tint(rice[menu]));
                stage=0; sum=0; pause=0; BeginStep();
            }
            else if (focus == 2) Sell();
            else if (held == null) Say("작업대에서 떡을 먼저 만드세요");
            else if (!Display(held,System.Array.IndexOf(shelfIds,focus))) Say("진열대가 가득 찼어요");
            else held=null;
        }
        void BeginStep() { clock=0; goal=Random.Range(.28f,.72f); }
        float Needle => Mathf.PingPong(clock*(.72f+.16f*stage+.1f*menu),1);
        void Cook(float dt,bool click)
        {
            if (pause > 0)
            {
                pause -= dt;
                if (stage==2)
                {
                    cutter.localPosition = knifeRest - Vector3.up * (.35f * Mathf.Sin(Mathf.Clamp01(1-pause)*Mathf.PI));
                    if (pause<=.5f && slab.activeSelf) Slice();
                }
                if (pause>0) return;
                if (++stage < steps.Length) { BeginStep(); return; }
                stage=-1;
                foreach(var piece in cutPieces) Destroy(piece);
                cutPieces.Clear();
                held = Make(menu,Mathf.RoundToInt(sum/3f));
                Say($"{menus[menu]}   {grades[held.grade]}급   {piecesPerBox*boxesPerTray}개 완성");
                return;
            }
            clock+=dt;
            if (!click) return;
            float d=Mathf.Abs(Needle-goal);
            last=0;
            for (int i=0;i<ranges.Length;i++)
                if (d<=ranges[i]) last=i+1;
            sum+=last;
            pause=1;
        }
        // 추가: 한 번의 칼질로 한 판을 판매 단위에 맞춰 나눈다.
        void Slice()
        {
            slab.SetActive(false);
            for(int row=0;row<boxesPerTray;row++)
                for(int col=0;col<piecesPerBox;col++)
                {
                    var t = slab.transform;
                    var local = new Vector3((col+.5f)/piecesPerBox-.5f,0,(row+.5f)/boxesPerTray-.5f);
                    var size = Vector3.Scale(t.localScale,new Vector3(.87f/piecesPerBox,1.25f,.87f/boxesPerTray));
                    var piece = Shape(t.parent,t.localPosition + t.localRotation * Vector3.Scale(local,t.localScale),size,rice[menu]);
                    piece.transform.localRotation = t.localRotation;
                    cutPieces.Add(piece);
                }
        }
        Tray Make(int type,int grade) => new Tray { menu=type, grade=grade, boxes=boxesPerTray };

        bool Display(Tray tray,int shelf=-1)
        {
            for (int i=0;i<3;i++)
            {
                if ((shelf>=0 && i!=shelf) || !Active(shelfIds[i]) || stock[i].Count>=capacity[i]) continue;
                stock[i].Enqueue(tray);
                Refresh(i);
                return true;
            }
            return false;
        }
        void TickStore(float dt)
        {
            if (nextOrder>0 && (nextOrder-=dt)<=0)
            {
                guest.gameObject.SetActive(true);
                order=sold%MenuCount;
                dine=Seating && sold%2==0;
                guest.SetParent(dine ? seat : pickup, false);
            }
            if (!bought[6]) return;
            if (held!=null && Display(held)) held=null;
            if (!bought[7]) return;
            automatic=Mathf.Min(autoSeconds,automatic+dt);
            if (automatic>=autoSeconds && Display(Make(order,Random.Range(1,4)))) automatic=0;
        }
        void Sell()
        {
            if (incident!=0)
            {
                Destroy(mess); incident=0; Say("정리 완료"); return;
            }
            if (nextOrder>0) return;
            for (int i=0;i<3;i++)
            {
                Tray tray=null;
                foreach(var t in stock[i]) if(t.menu==order) { tray=t; break; }
                if (tray==null) continue;
                int income=(30+order*10+tray.grade*6)*(dine?2:1);
                cash+=income;
                if (--tray.boxes==0)
                {
                    int count=stock[i].Count;
                    while(count-->0) { var t=stock[i].Dequeue(); if(t!=tray) stock[i].Enqueue(t); }
                }
                Refresh(i);
                Say($"{menus[order]}  {grades[tray.grade]}급 판매    +{income} 냥");
                sold++; nextOrder=2;
                guest.gameObject.SetActive(false);
                if (sold%9==0)
                {
                    incident=(sold/9-1)%3+1;
                    mess=Shape(spots[2],new Vector3(-.46f,.08f,0),new Vector3(.45f,.09f,.42f),
                        incident==1?rice[0]:incident==2?jade:honey,incident==3?PrimitiveType.Cube:PrimitiveType.Sphere);
                }
                return;
            }
            // 다른 맛으로 꽉 찬 경우 손님에게 진열된 대체 메뉴를 제안할 수 있다.
            foreach(var q in stock)
                if(q.Count>0) { order=q.Peek().menu; Say("손님이 진열된 "+menus[order]+"로 주문을 바꿨어요"); return; }
            Say(menus[order]+"를 진열해 주세요");
        }
        void Buy(int i)
        {
            if (bought[i]) return;
            if (i==1&&!bought[0]) { Say("분쇄기를 먼저 구입하세요"); return; }
            if (i==7&&!bought[6]) { Say("자동 시루를 관리할 직원이 필요해요"); return; }
            if (cash<price[i]) { Say("판매 수익이 더 필요해요"); return; }
            cash-=price[i]; bought[i]=true;
            upgrades[i].SetActive(true);
            Say(goods[i]+" 구입 완료");
        }
        // 추가: 매장 설비와 재고를 기본 도형으로 표시한다.
        MaterialPropertyBlock Tint(Color tint)
        {
            var block=new MaterialPropertyBlock();
            block.SetColor("_BaseColor",tint);
            block.SetColor("_Color",tint);
            return block;
        }
        GameObject Shape(Transform parent,Vector3 pos,Vector3 size,Color tint,PrimitiveType type=PrimitiveType.Cube)
        {
            var go=GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent,false);
            go.transform.localPosition=pos;
            go.transform.localScale=size;
            go.GetComponent<Collider>().enabled=false;
            go.GetComponent<Renderer>().SetPropertyBlock(Tint(tint));
            return go;
        }
        void Refresh(int i)
        {
            foreach(var go in pieces[i]) Destroy(go);
            pieces[i].Clear();
            int layer=0;
            foreach(var tray in stock[i])
            {
                for(int n=0;n<tray.boxes*piecesPerBox;n++)
                {
                    var p=new Vector3(-.39f+(n%4)*.26f,.13f+layer*.16f,-.58f+(n/4)*.23f);
                    pieces[i].Add(Shape(spots[shelfIds[i]],p,new(.21f,.14f,.19f),rice[tray.menu]));
                }
                layer++;
            }
        }
        string Guide()
        {
            if(held!=null) return $"{menus[held.menu]} {grades[held.grade]}급 한 판   →   진열대에 놓기";
            if(incident!=0) return "계산대에서 잠깐 정리해 주세요";
            foreach(var q in stock) if(q.Count>0) return "계산대에서 주문 처리   ·   다른 맛은 대체 제안 가능";
            return "시루 작업대에서 한 판 만들기   ·   Q 메뉴 변경";
        }
        // 추가: 씬의 Canvas를 참조한다. 고정 안내문과 스타일은 각 UI 오브젝트에서 편집한다.
        [System.Serializable]
        sealed class ShopUI
        {
            public RectTransform canvas;
            public GameObject explore, cooking, expansion, toast, resume;
            public TextMeshProUGUI sales, selection, orderInfo, production, guide, action, step, result, balance, message;
            public RectTransform progress, needle;
            public RectTransform[] zones;
            public Image[] labels, rows;
            public TextMeshProUGUI[] labelTexts, rowTexts;
            public Color highlight = new Color32(46,112,98,255);
            public float labelHeight = .85f;
        }

        [SerializeField] ShopUI ui;
        Color[] normalLabels;
        string instructions;
        readonly float[] ranges = new float[4];

        void BindUI()
        {
            normalLabels = System.Array.ConvertAll(ui.labels, image => image.color);
            instructions = ui.result.text;
            // 판정 구간은 바깥쪽부터 안쪽 순서로, 트랙 대비 앵커 폭을 사용한다.
            for (int i=0; i<ranges.Length; i++)
                ranges[i] = (ui.zones[i].anchorMax.x-ui.zones[i].anchorMin.x)*.5f;
        }

        static void Show(GameObject panel,bool visible)
        {
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }

        static void Span(RectTransform rect,float left,float right)
        {
            if (!Mathf.Approximately(rect.anchorMin.x,left))
                rect.anchorMin = new Vector2(left,rect.anchorMin.y);
            if (!Mathf.Approximately(rect.anchorMax.x,right))
                rect.anchorMax = new Vector2(right,rect.anchorMax.y);
        }

        void LateUpdate()
        {
            ui.sales.text = $"소담 떡집     {cash} 냥   /   판매 {sold}건";
            ui.selection.text = $"선택  {menus[menu]}   ·   "+(Seating?"포장 + 매장":"포장 전용");
            ui.orderInfo.text = nextOrder>0?"다음 손님 오는 중":$"{(dine?"매장":"포장")} 주문    {menus[order]} {piecesPerBox}개";
            ui.production.text = bought[7]?$"자동 생산 {automatic:0} / {autoSeconds:0}초":bought[6]?"직원 근무 중 · 자동 진열":"수동 생산   ·   최고 S급";
            Show(ui.explore,!shop && stage<0);
            Show(ui.expansion,shop);
            Show(ui.cooking,!shop && stage>=0);
            Show(ui.toast,noticeTime>0);
            Show(ui.resume,released || Cursor.lockState!=CursorLockMode.Locked);
            if (noticeTime>0) ui.message.text=notice;

            if (shop)
            {
                ui.balance.text=$"가게 확장      {cash} 냥";
                for (int i=0;i<goods.Length;i++)
                {
                    if (bought[i]) ui.rows[i].color=ui.highlight;
                    ui.rowTexts[i].text=$"{i+1}     {goods[i]}      "+(bought[i]?"완료":price[i]+" 냥");
                }
            }
            else if (stage>=0)
            {
                ui.step.text=$"{menus[menu]}     {stage+1} / {steps.Length}     {steps[stage]}";
                ui.result.text=pause>0?marks[last]:instructions;
                Span(ui.needle,Needle,Needle);
                for(int i=0;i<ranges.Length;i++) Span(ui.zones[i],goal-ranges[i],goal+ranges[i]);
            }
            else
            {
                UpdateLabels();
                ui.guide.text=Guide();
                string task=focus<0?"설비에 가까이 가서 바라보세요":focus==0?"조리 시작":focus!=2?"한 판 진열":
                    incident==1?"흩어진 가루 쓸기":incident==2?"쏟은 차 닦기":incident==3?"넘어진 상자 치우기":"주문 처리";
                ui.action.text=(focus>=0?"E 꾹   ·   ":"")+task;
                Span(ui.progress,0,Mathf.Clamp01(hold/holdSeconds));
            }
        }

        void UpdateLabels()
        {
            for (int i=0;i<spots.Length;i++)
            {
                var panel=ui.labels[i];
                var screen=eye.WorldToScreenPoint(spots[i].TransformPoint(Vector3.up*ui.labelHeight));
                var parent=(RectTransform)panel.transform.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,null,out var pos);
                bool visible=Active(i) && screen.z>0 && parent.rect.Contains(pos);
                Show(panel.gameObject,visible);
                if (!visible) continue;
                panel.rectTransform.localPosition=pos;
                panel.color=i==focus?ui.highlight:normalLabels[i];
                string label=fixtures[i];
                int s=System.Array.IndexOf(shelfIds,i);
                if(s>=0)
                {
                    int count=0;
                    foreach(var tray in stock[s]) count+=tray.boxes*piecesPerBox;
                    label+=$"  {count}개";
                }
                ui.labelTexts[i].text=label;
            }
        }
    }
}
