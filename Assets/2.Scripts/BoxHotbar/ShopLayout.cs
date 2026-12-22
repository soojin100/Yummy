#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
namespace Oisiku.Boxes
{
    public sealed class ShopLayout : MonoBehaviour
    {
        public TakeoutCounter desk;
        public Transform floor,backWall,leftWall,rightWall;
        public int[] prices={2500,4500,6000,1200};
        public int[] expansionCosts={9000,16000};
        public int[] requiredPieces={4,48};
        public int[] requiredReputation={0,20};
        public int Level {get;private set;}
        readonly string[] names={"상온 진열대","냉장 진열대","냉동 진열대","상자 거치대","식탁 + 의자"};
        int kind=-1,heading;
        Transform moving;
        Vector3 target;
        bool picked;
        string message="";
        float Depth=>10+Level*4;
        float Unit=>Mathf.Min(36,446/Depth);
        float X=>258-6*Unit;
        float Y=>28;
        bool CanEdit=>(desk.day.Phase==DayPhase.Preparation || desk.day.Phase==DayPhase.Open) && !desk.navigation.useExistingNavMesh;
        public void RotatePreview(){if(kind>=0) heading=(heading+1)%4;}
        void Start()
        {
            // 이전 버전의 데모 씬은 기본 블록 위치로 참조를 찾는다.
            foreach(var go in gameObject.scene.GetRootGameObjects())
            {
                var t=go.transform;
                if(!go.GetComponent<BoxCollider>()) continue;
                if(!floor && t.position==new Vector3(0,-.1f,0)) floor=t;
                if(!backWall && t.position==new Vector3(0,1.6f,-5)) backWall=t;
                if(!leftWall && t.position==new Vector3(-6,1.6f,0)) leftWall=t;
                if(!rightWall && t.position==new Vector3(6,1.6f,0)) rightWall=t;
            }
        }
        public void Cancel(){kind=-1;moving=null;picked=false;heading=0;message="";}
        Vector3 Size=>kind==4?new Vector3(1.15f,1,1.84f):kind==3?new Vector3(1.15f,.92f,.86f):new Vector3(1.43f,1.1f,1.12f);
        Quaternion Rotation=>Quaternion.Euler(0,heading*90,0);
        static bool Route(Vector3 start,Vector3 end)
        {
            if(!NavMesh.SamplePosition(start,out var a,.6f,NavMesh.AllAreas) ||
               !NavMesh.SamplePosition(end,out var b,.6f,NavMesh.AllAreas)) return false;
            var path=new NavMeshPath();
            return NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
        }
        IEnumerable<(Vector3 pos,string title)> AccessPoints(Transform root)
        {
            var stand=root.GetComponent<BoxStand>();
            if(stand) yield return (root.position+root.forward*1.05f,"상자 거치대 앞");
            var slot=root.GetComponent<DisplaySlot>();
            if(slot && slot.visitPoint) yield return (slot.visitPoint.position,"진열대 앞");
            var table=root.GetComponent<DiningTable>();
            if(table)
            {
                yield return (table.Seat,"식탁 의자 쪽");
                yield return (table.Service,"식탁 서빙 쪽");
            }
        }
        IEnumerable<(Vector3 pos,string title)> Existing()
        {
            yield return (desk.exit.position,"출구");
            var staff=desk.GetComponent<ShopStaff>();
            Vector3 register;
            if(staff.TryRegister(out register)) yield return (register,"계산 직원 자리");
            for(int i=0;i<desk.maxGuests;i++)
                yield return (desk.first.position-desk.first.forward*i*desk.spacing,"계산 대기열 "+(i+1));
            foreach(var stand in FindObjectsOfType<BoxStand>())
                if(stand.transform!=moving && stand.gameObject.scene==gameObject.scene)
                    foreach(var pt in AccessPoints(stand.transform)) yield return pt;
            foreach(var s in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
                if(s.transform!=moving) foreach(var pt in AccessPoints(s.transform)) yield return pt;
            foreach(var table in FindObjectsOfType<DiningTable>())
                if(table.transform!=moving && table.gameObject.scene==gameObject.scene)
                    foreach(var pt in AccessPoints(table.transform)) yield return pt;
            foreach(var a in FindObjectsOfType<NavMeshAgent>())
                if(a.gameObject.scene==gameObject.scene && a.enabled && a.isOnNavMesh)
                    yield return (a.transform.position,"손님 또는 직원 위치");
        }
        bool CheckRoutes(List<(Vector3 pos,string title)> required)
        {
            foreach(var pt in required)
                if(!Route(desk.entrance.position,pt.pos))
                {
                    message=pt.title+" 통로가 막힙니다. 위치를 바꾸거나 R로 회전하세요";
                    return false;
                }
            return true;
        }
        bool Valid(BoxInput player)
        {
            if(!picked || kind<0) return false;
            Vector3 size=Size;
            Vector3 center=Center;
            float w=(heading%2==0?size.x:size.z)/2, h=(heading%2==0?size.z:size.x)/2;
            if(Mathf.Abs(center.x)+w>5.87f || center.z+h>4.87f || center.z-h<5-Depth+.13f) return false;
            if((player.transform.position-center).sqrMagnitude<1.3f) return false;
            foreach(var a in FindObjectsOfType<NavMeshAgent>())
                if(a.gameObject.scene==gameObject.scene && (a.transform.position-center).sqrMagnitude<2.4f) return false;
            // 의자는 착석을 위해 콜라이더가 없으므로 가구 배치 시 따로 검사한다.
            foreach(var t in FindObjectsOfType<DiningTable>())
            {
                if(t.transform==moving || t.gameObject.scene!=gameObject.scene) continue;
                Vector3 delta=t.Seat-center;
                if(Mathf.Abs(delta.x)<w+.32f && Mathf.Abs(delta.z)<h+.32f) return false;
            }
            var delivery=desk.GetComponent<SupplyPhone>().Point;
            if(Mathf.Abs(center.x-delivery.x)<w+.46f && Mathf.Abs(center.z-delivery.z)<h+.4f) return false;
            var register=desk.GetComponent<ShopStaff>().RegisterPoint;
            if(Mathf.Abs(center.x-register.x)<w+.32f && Mathf.Abs(center.z-register.z)<h+.32f) return false;
            foreach(var c in Physics.OverlapBox(center+Vector3.up*(size.y/2+.03f),size/2,Rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(!moving || !c.transform.IsChildOf(moving)) return false;
            return true;
        }
        Transform Create()
        {
            if(kind==4) return DiningTable.Create(desk.GetComponent<SupplyPhone>().carton);
            if(kind==3)
            {
                var t=new GameObject(names[kind]).transform;
                var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(t,false);cube.transform.localScale=Size;cube.transform.localPosition=Vector3.up*.46f;
                var mat=desk.GetComponent<SupplyPhone>().carton;
                if(mat) cube.GetComponent<Renderer>().sharedMaterial=mat;
                var stand=t.gameObject.AddComponent<BoxStand>();
                stand.anchor=new GameObject("Anchor").transform;
                stand.anchor.SetParent(t,false);stand.anchor.localPosition=Vector3.up*1.02f;
                return t;
            }
            foreach(var s in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
            {
                if((int)s.storage!=kind) continue;
                var copy=Instantiate(s,desk.shelfRoot);
                copy.name=names[kind];copy.ResetForPurchase(desk.pricing);
                return copy.transform;
            }
            return null;
        }
        void Install(BoxInput player)
        {
            if(!CanEdit || !Valid(player)){message="설치 공간을 확인하세요";return;}
            bool fresh=!moving;
            if(!fresh && Busy(moving)){message="사용 중인 가구입니다";return;}
            var required=new List<(Vector3 pos,string title)>();
            foreach(var pt in Existing())
                if(Route(desk.entrance.position,pt.pos)) required.Add(pt);
            var t=fresh?Create():moving;
            if(!t){message="같은 유형의 기준 진열대가 필요합니다";return;}
            var pos=t.position;var rot=t.rotation;
            t.SetPositionAndRotation(target,Rotation);
            required.AddRange(AccessPoints(t));
            message="바닥 보행 영역을 갱신하지 못했습니다";
            if(!desk.navigation.Rebuild(()=>CheckRoutes(required)))
            {
                if(fresh){t.gameObject.SetActive(false);Destroy(t.gameObject);}
                else t.SetPositionAndRotation(pos,rot);
                Physics.SyncTransforms();return;
            }
            if(fresh)
            {
                unpacking=false;
                Destroy(dock.gameObject);dock=null;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
            }
            EndCarry();message=fresh?"설치 완료":"이동 완료";
        }
        void Resize(int level)
        {
            floor.localScale=new Vector3(12,.2f,10+4*level);floor.position=new Vector3(0,-.1f,-2*level);
            backWall.position=new Vector3(0,1.6f,-5-4*level);
            foreach(var t in new[]{leftWall,rightWall})
            {
                t.position=new Vector3(t.position.x,1.6f,-2*level);
                t.localScale=new Vector3(.2f,3.2f,10+4*level);
            }
        }
        public void DrawExpansion()
        {
            GUI.Label(new Rect(32,35,690,42),$"매장 {Level+1}단계     12 × {Depth} m     면적 {12*Depth} m²");
            if(Level>=2){GUI.Label(new Rect(32,115,620,52),"최대 규모에 도달했습니다.");return;}
            int cost=expansionCosts[Level];
            GUI.Label(new Rect(32,100,690,42),$"다음 단계    뒤쪽 4m 확장   /   +48 m²    {cost:N0}원");
            GUI.Label(new Rect(32,155,690,60),$"누적 판매 {desk.day.LifetimePieces} / {requiredPieces[Level]}조각      평판 {desk.Reputation} / {requiredReputation[Level]}");
            if(GUI.Button(new Rect(32,230,290,50),"확장 구매")) Expand();
            GUI.Label(new Rect(32,310,710,58),message);
        }
        internal void Expand()
        {
            if(Level>=2) return;
            int cost=expansionCosts[Level];
            if(!CanEdit) message="마감 상태 또는 고정 NavMesh 설정 확인";
            else if(!floor || !backWall || !leftWall || !rightWall) message="데모 바닥과 벽 연결 필요";
            else if(desk.day.LifetimePieces<requiredPieces[Level] || desk.Reputation<requiredReputation[Level] || desk.Balance<cost)
                message="판매량, 평판 또는 잔액 부족";
            else
            {
                Resize(Level+1);
                if(desk.navigation.Rebuild() && desk.day.Spend(cost)){Level++;message="확장 완료";}
                else {Resize(Level);Physics.SyncTransforms();message="바닥 보행 영역 갱신 실패 · 기존 매장 유지";}
            }
        }
        [Min(1)] public int diningPrice=3800;
        [Min(.1f)] public float gridSize=.5f;
        public static Vector3 Snap(Vector3 point,float unit)
        {
            unit=Mathf.Max(.1f,unit);
            return new Vector3(Mathf.Round(point.x/unit)*unit,0,Mathf.Round(point.z/unit)*unit);
        }
        struct Delivery { public int type; public float due; }
        readonly System.Collections.Generic.Queue<Delivery> shipments=new System.Collections.Generic.Queue<Delivery>();
        FurnitureParcel dock;
        bool unpacking;
        string deliveryStatus="";
        void Ship()
        {
            if(dock || shipments.Count==0 || !desk || desk.day.Phase==DayPhase.Report) return;
            var next=shipments.Peek();
            if(Time.time<next.due) return;
            var supply=desk.GetComponent<SupplyPhone>();
            Vector3 point=supply.Point+Vector3.up*.34f;
            if(Physics.CheckBox(point,new Vector3(.43f,.33f,.38f),Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {deliveryStatus="입고 구역을 비워 주세요";return;}
            dock=FurnitureParcel.Deliver(this,next.type,names[next.type],point,supply.carton);
            supply.dockReserved=true;
            shipments.Dequeue();
            deliveryStatus="";
        }
        public string Receive(BoxInput player,FurnitureParcel box)
        {
            if(!box || box!=dock || !box.gameObject.activeInHierarchy || !CanEdit || Carrying) return "지금은 설치할 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Held) return "빈 슬롯을 먼저 선택하세요";
            unpacking=true;
            box.gameObject.SetActive(false);
            BeginCarry(player,box.kind,null);
            return "";
        }
        BoxInput carrier;
        GameObject parcel,preview,marker;
        Vector3 Center=>target+Rotation*Vector3.back*(kind==4?.49f:0);
        public bool Carrying=>carrier;
        int Cost(int i)=>i==4?diningPrice:prices[i];
        public void DrawFurniture(BoxInput player)
        {
            GUI.Label(new Rect(24,20,725,40),"재료 입고 구역으로 배송됩니다. 빈손으로 가구 상자를 좌클릭하세요.");
            for(int i=0;i<names.Length;i++)
            {
                int y=70+i*65;
                GUI.Label(new Rect(28,y+6,380,38),$"{names[i]}      {Cost(i):N0}원");
                if(GUI.Button(new Rect(445,y,260,42),"구매 및 배송 요청")) OrderFurniture(i);
            }
            string info=dock?dock.label+" 도착 · 입고 구역에서 수령":shipments.Count==0?"배송 대기 없음":
                names[shipments.Peek().type]+"  "+Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))+"초  "+deliveryStatus;
            GUI.Label(new Rect(26,404,716,82),message+"\n"+info+"    대기 "+shipments.Count+"건");
        }
        internal void OrderFurniture(int i)
        {
            var supply=desk.GetComponent<SupplyPhone>();
            if(!CanEdit) message="영업 상태와 실시간 NavMesh 설정 확인";
            else if(!desk.day.Spend(Cost(i))) message="잔액 부족";
            else
            {
                shipments.Enqueue(new Delivery{type=i,due=Time.time+supply.delay});
                message=names[i]+" 주문 완료";
            }
        }
        bool Busy(Transform t)
        {
            var s=t.GetComponent<DisplaySlot>();
            var b=t.GetComponent<BoxStand>();
            var table=t.GetComponent<DiningTable>();
            if((s && s.Reserved>0) || (b && (b.reservedBy || b.Occupant)) || (table && !table.Free)) return true;
            foreach(var a in FindObjectsOfType<CustomerController>()) if(a.Uses(t)) return true;
            foreach(var a in FindObjectsOfType<StoreWorker>()) if(a.Uses(t)) return true;
            return false;
        }
        public string Lift(BoxInput player,Transform t)
        {
            if(!CanEdit || Carrying || !t) return "지금은 옮길 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Held) return "빈 슬롯을 선택하세요";
            if(Busy(t)) return "사용 중인 가구입니다. 상자와 식탁을 비워 주세요";
            var slot=t.GetComponent<DisplaySlot>();
            BeginCarry(player,slot?(int)slot.storage:t.GetComponent<BoxStand>()?3:4,t);
            return "";
        }
        GameObject grid;
        void ShowGrid()
        {
            grid=new GameObject("설치 격자");
            float unit=Mathf.Max(.1f,gridSize);
            for(int x=0;x<=6/unit;x++)
            foreach(int sign in new[]{-1,1})
            {
                if(x==0 && sign<0) continue;
                DiningTable.Part(grid.transform,new Vector3(x*unit*sign,.009f,5-Depth/2),new Vector3(.014f,.007f,Depth),null);
            }
            for(int z=Mathf.CeilToInt((5-Depth)/unit);z<=5/unit;z++)
                DiningTable.Part(grid.transform,new Vector3(0,.009f,z*unit),new Vector3(12,.007f,.014f),null);
        }
        void BeginCarry(BoxInput player,int type,Transform original)
        {
            Cancel();kind=type;carrier=player;moving=original;
            player.blocked=true;ShowGrid();
            var m=desk.GetComponent<SupplyPhone>().carton;
            parcel=new GameObject(names[type]);
            var hand=parcel.transform;
            hand.SetParent(player.view.transform,false);
            hand.localPosition=new Vector3(.18f,-.30f,.78f);
            hand.localScale=Vector3.one*.24f;
            if(type==4)
            {
                DiningTable.Part(hand,new Vector3(0,.30f,0),new Vector3(1.15f,.10f,.86f),m);
                DiningTable.Part(hand,new Vector3(0,-.10f,0),new Vector3(.24f,.7f,.24f),m);
                DiningTable.Part(hand,new Vector3(.3f,0,-.58f),new Vector3(.55f,.12f,.5f),m);
                DiningTable.Part(hand,new Vector3(.3f,.23f,-.82f),new Vector3(.55f,.5f,.08f),m);
            }
            else
            {
                DiningTable.Part(hand,Vector3.zero,new Vector3(Size.x,.82f,Size.z),m);
                DiningTable.Part(hand,Vector3.up*.45f,new Vector3(Size.x+.05f,.08f,Size.z+.05f),m);
            }
            preview=DiningTable.Part(null,Vector3.zero,new Vector3(Size.x,.035f,Size.z),m);
            marker=DiningTable.Part(null,Vector3.zero,new Vector3(.17f,.105f,.17f),m);
            if(moving)
            {
                heading=Mathf.RoundToInt(moving.eulerAngles.y/90)%4;
                moving.gameObject.SetActive(false);
            }
            startFrame=Time.frameCount;
        }
        int startFrame;
        
        void EndCarry()
        {
            if(moving) moving.gameObject.SetActive(true);
            if(unpacking && dock) dock.gameObject.SetActive(true);
            unpacking=false;
            if(grid) Destroy(grid);
            if(parcel) Destroy(parcel);if(preview) Destroy(preview);if(marker) Destroy(marker);
            if(carrier)
            {
                carrier.blocked=carrier.atCounter;
                carrier.skipClickFrame=Time.frameCount;
            }
            carrier=null;Cancel();
        }
        void OnDisable(){if(carrier) EndCarry();}
        void Update()
        {
            Ship();
            if(!carrier) return;
            if(!CanEdit || carrier.atCounter){EndCarry();return;}
            if(startFrame==Time.frameCount) return;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;var m=Mouse.current;
            if(k==null || m==null) return;
            bool cancel=m.rightButton.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame;
            bool rotate=k.rKey.wasPressedThisFrame,place=m.leftButton.wasPressedThisFrame;
#else
            bool cancel=Input.GetMouseButtonDown(1)||Input.GetKeyDown(KeyCode.Escape);
            bool rotate=Input.GetKeyDown(KeyCode.R),place=Input.GetMouseButtonDown(0);
#endif
            if(cancel){EndCarry();return;}
            if(rotate) RotatePreview();
            var eye=carrier.view.transform;
            var ray=new Ray(eye.position,eye.forward);
            picked=new Plane(Vector3.up,0).Raycast(ray,out float range) && range<5.5f;
            if(picked)
            {
                var snapped=Snap(ray.GetPoint(range),gridSize);
                if(target!=snapped || rotate) message="";
                target=snapped;
                if(Physics.Raycast(ray,out var hit,range-.04f,Physics.AllLayers,QueryTriggerInteraction.Ignore)) picked=false;
            }
            preview.SetActive(picked);marker.SetActive(picked);
            if(!picked) return;
            preview.transform.SetPositionAndRotation(Center+Vector3.up*.025f,Rotation);
            marker.transform.position=target+Rotation*Vector3.forward*(kind==3?.57f:-.56f)+Vector3.up*.085f;
            bool ok=Valid(carrier);
            var block=new MaterialPropertyBlock();
            block.SetColor("_Color",ok?Color.green:Color.red);block.SetColor("_BaseColor",ok?Color.green:Color.red);
            preview.GetComponent<Renderer>().SetPropertyBlock(block);
            if(!ok) message="가구 또는 사람과 겹치거나 설치 구역 밖입니다";
            if(place && ok)
            {
                if(moving) moving.gameObject.SetActive(true);
                Physics.SyncTransforms();
                Install(carrier);
                if(carrier && moving) moving.gameObject.SetActive(false);
            }
        }
#if UNITY_EDITOR
        internal void TestInstall(Vector3 at)
        {
            target=Snap(at,gridSize);picked=true;
            Install(carrier);
            if(carrier) throw new System.Exception(message);
        }
        internal void TestCancel()=>EndCarry();
#endif
        void OnGUI()
        {
            if(!carrier) return;
            var old=GUI.skin.font;if(desk.font) GUI.skin.font=desk.font;
            GUI.Box(new Rect(Screen.width/2-285,Screen.height-110,570,72),
                names[kind]+"    좌클릭 설치   R 회전   우클릭 취소\n"+(picked?message:"가까운 빈 바닥을 바라보세요"));
            GUI.Label(new Rect(Screen.width/2-6,Screen.height/2-12,20,24),"+");
            GUI.skin.font=old;
        }
    }
}
