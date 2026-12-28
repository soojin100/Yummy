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
        readonly string[] names={"상온 진열대","냉장 진열대","냉동 진열대","상자 거치대","식탁 + 의자",
            "쟁반 거치대 4칸","운반대 2칸","쟁반 거치대 8칸","운반대 4칸","쟁반 거치대 12칸","운반대 6칸","빈 쟁반"};
        static readonly int[] rackUnlock={0,100,100,250,250,500,0};
        static readonly int[] rackCost={3000,5000,6500,9500,11000,16000,500};
        const int LooseTray=11;
        static int Rank(int type)=>1+(type-5)/2;
        static bool Mobile(int type)=>type%2==0;
        static bool IsRack(int type)=>type>=5 && type<LooseTray;
        int peak;
        int Offer(int type)
        {
            while(type+2<LooseTray && peak>=rackUnlock[type+2-5]) type+=2;
            return type;
        }
        int kind=-1,heading;
        Transform moving;
        Vector3 target;
        bool picked;
        string message="";
        float Depth=>10+Level*4;
        bool aiming,dirtyPreview;
        public bool Placing=>carrier && aiming;
        float nextPreview;
        bool routesOK;
        string routeHint;
        readonly List<(Vector3 pos,string title)> alerts=new List<(Vector3 pos,string title)>();
        float Unit=>Mathf.Max(.1f,gridSize);
        Vector3 Footprint=>FurnitureCells.RoundedSize(Size,Unit);
        Vector3 Offset=>Rotation*Vector3.forward*(kind==4?.49f:0);
        Vector3 RootAt(Vector3 aim)=>FurnitureCells.Align(aim,Size,Rotation,Unit)+Offset;
        Bounds Reservation
        {
            get
            {
                var s=Rotation*Footprint;
                return new Bounds(Center,new Vector3(Mathf.Abs(s.x)-.005f,1,Mathf.Abs(s.z)-.005f));
            }
        }
        readonly List<Bounds> conflicts=new List<Bounds>();
        IEnumerable<(Vector3 pos,string title)> Proposed()
        {
            var forward=Rotation*Vector3.forward;
            if(kind==4)
            {
                yield return (target-forward*1.12f,"손님 좌석");
                yield return (target+forward*1.12f,"직원 서빙");
            }
            else if(IsRack(kind)) yield return (target+forward*(Mobile(kind)?-.77f:.95f),"쟁반 수령");
            else if(kind==3) yield return (target+forward*1.05f,"직원 수령");
            else yield return (target-forward*1.1f,"손님·직원 진열대");
        }
        void Inspect(Vector3 offset)
        {
            var start=desk.entrance.position;
            if(!NavMesh.SamplePosition(start+offset,out var entry,.34f,NavMesh.AllAreas))
            {
                alerts.Add((start,"출입구"));
            }
            var path=new NavMeshPath();
            foreach(var point in Proposed())
                if(!Route(start+offset,point.pos+offset,path)) alerts.Add(point);
            foreach(var point in Existing())
                if(Route(start,point.pos,path) && !Route(start+offset,point.pos+offset,path))
                    alerts.Add(point);
        }

        readonly List<(Bounds area,string name)> fixedAccess=new List<(Bounds,string)>();
        readonly List<Bounds> proposedAccess=new List<Bounds>();
        readonly List<Bounds> blockedAccess=new List<Bounds>();
        string clearanceHint;

        readonly List<Bounds> equipmentAccess=new List<Bounds>();

        void CollectAccess()
        {
            fixedAccess.Clear();
            equipmentAccess.Clear();
            foreach(var stand in FindObjectsByType<BoxStand>(FindObjectsSortMode.None))
                if(!stand.rack && stand.transform!=moving && stand.gameObject.scene==gameObject.scene)
                    equipmentAccess.Add(PlacementSpace.Front(stand.transform.position+stand.transform.forward*1.05f,
                        stand.transform.forward,1.15f,.8f));
            foreach(var rack in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
                if(!rack.mobile && rack.transform!=moving && rack.gameObject.scene==gameObject.scene)
                    equipmentAccess.Add(PlacementSpace.Front(rack.Access,rack.transform.forward,.8f,.8f));
            if(desk.first && desk.maxGuests>0)
                fixedAccess.Add((PlacementSpace.Queue(desk.first.position,desk.first.forward,
                    desk.maxGuests,desk.spacing),"계산 대기줄"));
            if(desk.basketRack)
                fixedAccess.Add((PlacementSpace.Front(desk.BasketDrop,desk.basketRack.forward,1.25f,.9f),"장바구니 거치대 앞"));
            foreach(var shelf in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
                if(shelf.transform!=moving && shelf.visitPoint)
                    fixedAccess.Add((PlacementSpace.Shelf(shelf.visitPoint.position,shelf.transform.forward),"진열대 앞"));
            foreach(var table in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
            {
                if(table.transform==moving || table.gameObject.scene!=gameObject.scene) continue;
                fixedAccess.Add((PlacementSpace.Chair(table.Seat,table.transform.forward),"의자 앞"));
                fixedAccess.Add((PlacementSpace.Service(table.Service,table.transform.forward),"식탁 서빙"));
            }
        }

        // Keep non-physical reservations in one list for validation and display.
        readonly List<Bounds> reservations=new List<Bounds>();
        readonly List<Bounds> obstacles=new List<Bounds>();
        float nextObstacleScan;

        void CollectReservations(BoxInput player)
        {
            reservations.Clear();
            void Reserve(Vector3 point,float x,float z)
                =>reservations.Add(new Bounds(new Vector3(point.x,0,point.z),new Vector3(2*x,1,2*z)));
            foreach(var item in player.GetComponent<FiveBoxInventory>().furniture)
            {
                if(item==null || !item.original || item.original==moving) continue;
                foreach(var c in item.original.GetComponentsInChildren<BoxCollider>(true))
                    reservations.Add(new Bounds(c.transform.TransformPoint(c.center),Vector3.Scale(c.size,c.transform.lossyScale)));
            }
            foreach(var cells in FindObjectsByType<FurnitureCells>(FindObjectsSortMode.None))
                if(cells.transform!=moving && cells.gameObject.scene==gameObject.scene) reservations.Add(cells.area);
            var staff=desk.GetComponent<ShopStaff>();
            foreach(var spot in staff.messes) Reserve(spot.Position,.2f,.2f);
            Reserve(desk.GetComponent<SupplyPhone>().Point,.46f,.4f);
            Reserve(staff.RegisterPoint,.32f,.32f);
            foreach(var cart in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
            {
                if(!cart.mobile || cart.gameObject.scene!=gameObject.scene) continue;
                Reserve(cart.Parking,.36f,.36f);
                Reserve(cart.Parking-cart.ParkRotation*Vector3.forward*.77f,.31f,.31f);
            }
        }

        void ScanObstacles()
        {
            // Same height, layers and trigger policy as the final placement overlap.
            // Include child colliders even for scene furniture without FurnitureCells.
            obstacles.Clear();
            float height=Footprint.y;
            var center=new Vector3(0,height*.5f+.03f,5-Depth*.5f);
            var half=new Vector3(6,height*.5f-.004f,Depth*.5f);
            foreach(var c in Physics.OverlapBox(center,half,Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {
                if(moving && c.transform.IsChildOf(moving)) continue;
                obstacles.Add(c.bounds);
            }
            nextObstacleScan=Time.unscaledTime+.15f;
        }

        void ShowAccess(bool includeProposed)
        {
            if(Time.unscaledTime>=nextObstacleScan) ScanObstacles();
            preview.ClearAccess();
            foreach(var area in obstacles) preview.MarkAccess(area,false,false);
            foreach(var area in reservations) preview.MarkAccess(area,false,false);
            foreach(var area in equipmentAccess) preview.MarkAccess(area,false,false);
            foreach(var entry in fixedAccess) preview.MarkAccess(entry.area,false,false);
            if(!includeProposed) return;
            foreach(var area in proposedAccess) preview.MarkAccess(area,false);
            foreach(var area in blockedAccess) preview.MarkAccess(area,true);
            if(dirtyPreview) return;
            foreach(var alert in alerts)
            {
                var point=new Vector3(alert.pos.x,.5f,alert.pos.z);
                foreach(var area in equipmentAccess)
                    if(area.Contains(point)) preview.MarkAccess(area,true);
                foreach(var entry in fixedAccess)
                    if(entry.area.Contains(point)) preview.MarkAccess(entry.area,true);
                foreach(var area in proposedAccess)
                    if(area.Contains(point)) preview.MarkAccess(area,true);
            }
        }

        void RefreshRoutes()
        {
            alerts.Clear();
            var size=kind==4?new Vector3(1.15f,.8f,.86f):Size;
            bool built=desk.navigation.Preview(target+Vector3.up*(size.y*.5f),size,Rotation,Inspect);
            routesOK=built && alerts.Count==0;
            routeHint=!built?"보행 영역을 생성하지 못했습니다":alerts.Count==0?"설치 가능":
                alerts[0].title+" 접근 불가 · 통로를 비워 주세요";
            dirtyPreview=false;
            nextPreview=Time.unscaledTime+.14f;
        }
        void TogglePlacement()
        {
            aiming=!aiming;
            picked=false;dirtyPreview=true;nextPreview=0;
            preview.HideModel(aiming);parcel.SetActive(!aiming);
        }
        bool CanEdit=>(desk.day.Phase==DayPhase.Preparation || desk.day.Phase==DayPhase.Open) && !desk.navigation.useExistingNavMesh;
        public void RotatePreview(){if(kind>=0) heading=(heading+1)%4;}
        readonly Dictionary<BoxStorage,DisplaySlot> templates=new Dictionary<BoxStorage,DisplaySlot>();
        void Start()
        {
            foreach(var shelf in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
            {
                if(templates.ContainsKey(shelf.storage)) continue;
                var template=Instantiate(shelf,transform);
                template.gameObject.SetActive(false);
                templates.Add(shelf.storage,template);
            }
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
        Vector3 Size=>IsRack(kind)?TrayRack.Size(Mobile(kind),Rank(kind)):kind==4?new Vector3(1.15f,1,1.84f):kind==3?new Vector3(1.15f,.92f,.86f):new Vector3(1.43f,1.1f,1.12f);
        Quaternion Rotation=>Quaternion.Euler(0,heading*90,0);
        static bool Route(Vector3 start,Vector3 end,NavMeshPath path=null)
        {
            if(!NavMesh.SamplePosition(start,out var a,.6f,NavMesh.AllAreas) ||
               !NavMesh.SamplePosition(end,out var b,.34f,NavMesh.AllAreas)) return false;
            path??=new NavMeshPath();
            return NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
        }
        IEnumerable<(Vector3 pos,string title)> AccessPoints(Transform root)
        {
            var rack=root.GetComponent<TrayRack>();
            if(rack) yield return (rack.mobile?rack.Handle:rack.Access,"쟁반 수령");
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
            yield return (desk.entrance.position,"입구");
            yield return (desk.exit.position,"출구");
            if(desk.basketRack) yield return (desk.BasketDrop,"장바구니 거치대");
            var staff=desk.GetComponent<ShopStaff>();
            Vector3 register;
            if(staff.TryRegister(out register)) yield return (register,"계산 직원 자리");
            for(int i=0;i<desk.maxGuests;i++)
                yield return (desk.first.position-desk.first.forward*i*desk.spacing,"계산 대기열 "+(i+1));
            foreach(var stand in FindObjectsByType<BoxStand>(FindObjectsSortMode.None))
                if(!stand.rack && stand.transform!=moving && stand.gameObject.scene==gameObject.scene)
                    foreach(var pt in AccessPoints(stand.transform)) yield return pt;
            foreach(var rack in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
                if(!rack.mobile && rack.transform!=moving && rack.gameObject.scene==gameObject.scene)
                    yield return (rack.Access,"쟁반 수령");
            foreach(var s in desk.shelfRoot.GetComponentsInChildren<DisplaySlot>())
                if(s.transform!=moving) foreach(var pt in AccessPoints(s.transform)) yield return pt;
            foreach(var table in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
                if(table.transform!=moving && table.gameObject.scene==gameObject.scene)
                    foreach(var pt in AccessPoints(table.transform)) yield return pt;
            foreach(var a in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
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
            conflicts.Clear();
            void Block(Vector3 point,float x,float z)
                =>conflicts.Add(new Bounds(point,new Vector3(2*x,1,2*z)));
            Vector3 size=Footprint;
            var area=Reservation;
            CollectReservations(player);
            foreach(var reserved in reservations)
                if(area.Intersects(reserved)) conflicts.Add(reserved);
            Vector3 center=Center;
            float w=(heading%2==0?size.x:size.z)/2, h=(heading%2==0?size.z:size.x)/2;
            if(Mathf.Abs(center.x)+w>6.001f) Block(new Vector3(Mathf.Sign(center.x)*11,0,0),5,30);
            if(center.z+h>5.001f) Block(new Vector3(0,0,10),30,5);
            if(center.z-h<5-Depth-.001f) Block(new Vector3(0,0,-Depth),30,5);
            if((player.transform.position-center).sqrMagnitude<1.3f) Block(player.transform.position,.4f,.4f);
            foreach(var a in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
                if(a.gameObject.scene==gameObject.scene && (a.transform.position-center).sqrMagnitude<2.4f) Block(a.transform.position,.4f,.4f);
            clearanceHint=null;
            foreach(var entry in fixedAccess)
            {
                if(!area.Intersects(entry.area)) continue;
                conflicts.Add(entry.area);
                clearanceHint??=entry.name+" 공간을 비워 주세요";
            }
            proposedAccess.Clear();
            blockedAccess.Clear();
            var forward=Rotation*Vector3.forward;
            if(kind==4)
            {
                proposedAccess.Add(PlacementSpace.Chair(target-forward*1.12f,forward));
                proposedAccess.Add(PlacementSpace.Service(target+forward*1.12f,forward));
            }
            else if(kind<3) proposedAccess.Add(PlacementSpace.Shelf(target-forward*1.1f,forward));
            foreach(var use in proposedAccess)
            {
                // Leave the queue and basket pickup clear even of the new interaction area.
                foreach(var entry in fixedAccess)
                {
                    if(!use.Intersects(entry.area)) continue;
                    var overlap=new Bounds();
                    overlap.SetMinMax(Vector3.Max(use.min,entry.area.min),Vector3.Min(use.max,entry.area.max));
                    if(overlap.size.x<.001f || overlap.size.z<.001f) continue;
                    blockedAccess.Add(overlap);
                    conflicts.Add(overlap);
                    clearanceHint??=entry.name+" 공간과 겹칩니다";
                }
                foreach(var c in Physics.OverlapBox(use.center,use.extents,Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
                {
                    if(moving && c.transform.IsChildOf(moving)) continue;
                    blockedAccess.Add(use);
                    conflicts.Add(use);
                    clearanceHint??="가구 앞 이용 공간이 막혀 있습니다";
                    break;
                }
            }
            foreach(var c in Physics.OverlapBox(center+Vector3.up*(size.y/2+.03f),size/2-Vector3.one*.004f,Rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(!moving || !c.transform.IsChildOf(moving)) conflicts.Add(c.bounds);
            return conflicts.Count==0;
        }
        Transform Create()
        {
            if(IsRack(kind))
            {
                var rack=new GameObject(names[kind]).AddComponent<TrayRack>();
                rack.mobile=Mobile(kind);
                rack.tier=Rank(kind);
                rack.Build(desk.kitchen.Carton);
                return rack.transform;
            }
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
            if(templates.TryGetValue((BoxStorage)kind,out var s))
            {
                var copy=Instantiate(s,desk.shelfRoot);
                copy.gameObject.SetActive(true);copy.name=names[kind];copy.ResetForPurchase(desk.pricing);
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
            if(t.TryGetComponent<TrayRack>(out var cart) && cart.mobile)
                cart.SetParking();
            else
            {
                var cells=t.GetComponent<FurnitureCells>();
                if(!cells) cells=t.gameObject.AddComponent<FurnitureCells>();
                cells.area=Reservation;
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
        public void DrawExpansion(BoxBarUI ui)
        {
            ui.Label("Level",$"매장 {Level+1}단계     12 × {Depth} m     면적 {12*Depth} m²");
            if(Level>=2){ui.Label("Max","최대 규모에 도달했습니다.");return;}
            int cost=expansionCosts[Level];
            ui.Label("Upgrade",$"다음 단계    뒤쪽 4m 확장   /   +48 m²    {cost:N0}원");
            ui.Label("Goal",$"누적 판매 {desk.day.LifetimePieces} / {requiredPieces[Level]}조각      평판 {desk.Reputation} / {requiredReputation[Level]}");
            if(ui.Button("Expand","확장 구매")) Expand();
            ui.Label("Result",message);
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
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 먼저 선택하세요";
            if(!box.Opened){box.Open();return "상자 개봉 완료 · 다시 좌클릭해서 가구 꺼내기";}
            if(box.kind==LooseTray)
            {
                var tray=desk.kitchen.EmptyTray(box.transform.position);
                if(!player.GetComponent<FiveBoxInventory>().TryPickUp(tray))
                {
                    Destroy(tray.gameObject);
                    return "빈 슬롯을 선택하세요";
                }
                box.gameObject.SetActive(false);
                Destroy(box.gameObject);
                dock=null;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
                return "빈 쟁반 수령";
            }
            unpacking=true;
            box.gameObject.SetActive(false);
            BeginCarry(player,box.kind,null);
            return "";
        }
        BoxInput carrier;
        GameObject parcel;
        FurniturePreview preview;
        Vector3 Center=>target+Rotation*Vector3.back*(kind==4?.49f:0);
        public bool Carrying=>carrier;
        internal int Cost(int i)=>i>=5?rackCost[i-5]:i==4?diningPrice:prices[i];
        internal int CatalogType(int slot)=>slot==7?LooseTray:slot>=5?Offer(slot):slot;
        internal string FurnitureName(int type)=>names[type];
        internal string PurchaseBlock(int type)
        {
            if(type<0 || type>=names.Length || (type>=5 && !desk.kitchen)) return "취급하지 않는 상품";
            if(type>=5 && peak<rackUnlock[type-5]) return $"평판 {rackUnlock[type-5]}에 해금";
            return CanEdit ? "" : "영업 상태와 매장 이동 설정 확인";
        }
        internal string NextTier(int type)=>IsRack(type) && Rank(type)<3 ? $"다음 단계 평판 {rackUnlock[type-3]}" : "";
        internal int DeliveryCount=>shipments.Count+(dock?1:0);
        internal string DeliveryInfo=>dock ? dock.label+" 도착 · 입고 구역에서 수령" :
            shipments.Count==0 ? "가구 배송 대기 없음" :
            $"{names[shipments.Peek().type]}  {Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))}초  ·  대기 {shipments.Count}건  {deliveryStatus}";
        internal void QueuePaid(int type,int count)
        {
            var due=Time.time+desk.GetComponent<SupplyPhone>().delay;
            for(int n=0;n<count;n++) shipments.Enqueue(new Delivery{type=type,due=due});
        }
        public void DrawFurniture(BoxBarUI ui)
        {
            ui.Label("Delivery","재료 입고 구역으로 배송됩니다. 좌클릭으로 개봉 후 다시 클릭해 꺼내세요.");
            for(int i=0;i<(desk.kitchen?8:5);i++)
            {
                int type=CatalogType(i);
                int need=type>=5?rackUnlock[type-5]:0;
                string action=peak<need?$"평판 {need}에 해금":
                    IsRack(type) && Rank(type)<3?$"구매  ·  다음 단계 평판 {rackUnlock[type-3]}":"구매 및 배송 요청";
                ui.Label("Name"+i,$"{names[type]}      {Cost(type):N0}원");
                if(ui.Button("Buy"+i,action)) OrderFurniture(type);
            }
            string info=dock?dock.label+" 도착 · 입고 구역에서 수령":shipments.Count==0?"배송 대기 없음":
                names[shipments.Peek().type]+"  "+Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))+"초  "+deliveryStatus;
            ui.Label("Shipment",message+"\n"+info+"    대기 "+shipments.Count+"건");
        }
        internal void OrderFurniture(int i)
        {
            if(i<0 || i>=names.Length || (i>=5 && (!desk.kitchen || peak<rackUnlock[i-5])))
            {message="해금 평판을 확인하세요";return;}
            if(!CanEdit) message="영업 상태와 실시간 NavMesh 설정 확인";
            else if(!desk.day.Spend(Cost(i))) message="잔액 부족";
            else
            {
                QueuePaid(i,1);
                message=names[i]+" 주문 완료";
            }
        }
        bool Busy(Transform t)
        {
            var s=t.GetComponent<DisplaySlot>();
            var rack=t.GetComponent<TrayRack>();
            if(rack && (rack.Driver || rack.Reserved || (!rack.mobile && rack.Loaded))) return true;
            var b=t.GetComponent<BoxStand>();
            var table=t.GetComponent<DiningTable>();
            if((s && (s.Reserved>0 || (s.ingredients && s.ingredients.Count>0))) || (b && (b.reservedBy || b.Occupant)) || (table && !table.Free)) return true;
            foreach(var a in FindObjectsByType<CustomerController>(FindObjectsSortMode.None)) if(a.Uses(t)) return true;
            foreach(var a in FindObjectsByType<StoreWorker>(FindObjectsSortMode.None)) if(a.Uses(t)) return true;
            return false;
        }
        public string Lift(BoxInput player,Transform t)
        {
            if(!CanEdit || Carrying || !t) return "지금은 옮길 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 선택하세요";
            if(t.TryGetComponent<TrayRack>(out var holder))
            {
                if(holder.mobile) return "운반대는 빈손으로 E를 눌러 미세요";
                if(holder.Reserved) return "직원이 쟁반을 사용 중입니다";
                if(!holder.mobile && holder.Loaded) return "고정 거치대의 쟁반을 먼저 꺼내세요";
            }
            if(Busy(t)) return "사용 중인 가구입니다. 상자와 식탁을 비워 주세요";
            var slot=t.GetComponent<DisplaySlot>();
            var rack=t.GetComponent<TrayRack>();
            BeginCarry(player,rack?5+2*(rack.tier-1)+(rack.mobile?1:0):slot?(int)slot.storage:t.GetComponent<BoxStand>()?3:4,t);
            return "";
        }
        void BeginCarry(BoxInput player,int type,Transform original)
        {
            var bag=player.GetComponent<FiveBoxInventory>();
            bag.furniture[bag.Selected]=new FiveBoxInventory.Furniture{
                layout=this,type=type,label=names[type],original=original};
            Cancel();kind=type;carrier=player;moving=original;
            player.blocked=true;
            aiming=true;dirtyPreview=true;nextPreview=0;
            var m=desk.GetComponent<SupplyPhone>().carton;
            parcel=new GameObject(names[type]);
            var hand=parcel.transform;
            hand.SetParent(player.view.transform,false);
            hand.localPosition=new Vector3(.18f,-.30f,.78f);
            hand.localScale=Vector3.one*.24f;
            if(IsRack(type))
            {
                hand.localScale=Vector3.one*.16f;
                TrayRack.Frame(hand,m,Mobile(type),Rank(type));
                if(original)
                    foreach(var stand in original.GetComponentsInChildren<BoxStand>(true))
                        if(stand.Occupant)
                        {
                            var pos=stand.transform.localPosition;
                            DiningTable.Part(hand,pos,new Vector3(.52f,.02f,.36f),m);
                            if(stand.Occupant.Quantity>0)
                                DiningTable.Part(hand,pos+Vector3.up*.04f,new Vector3(.48f,.05f,.32f),m);
                        }
            }
            else if(type==4)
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
            parcel.SetActive(false);
            var floorArea=new Bounds(new Vector3(0,0,5-Depth*.5f),new Vector3(12,0,Depth));
            preview=new FurniturePreview(floorArea,Unit);
            var model=preview.root.transform;
            if(original) preview.CopyModel(original);
            else if(IsRack(type)) TrayRack.Frame(model,preview.Material,Mobile(type),Rank(type));
            else if(type==4) DiningTable.Frame(model,preview.Material);
            else if(templates.TryGetValue((BoxStorage)type,out var shelf) && type<3) preview.CopyModel(shelf.transform);
            if(model.childCount==0) DiningTable.Part(model,Vector3.up*(Size.y*.5f),Size,preview.Material);
            preview.FinishModel();
            CollectAccess();
            CollectReservations(player);
            nextObstacleScan=0;
            ShowAccess(false);
            preview.HideModel(true);
            if(moving)
            {
                heading=Mathf.RoundToInt(moving.eulerAngles.y/90)%4;
                moving.gameObject.SetActive(false);
            }
            startFrame=Time.frameCount;
        }
        int startFrame;
        
        internal void Resume(BoxInput player)
        {
            var item=player.GetComponent<FiveBoxInventory>().SelectedFurniture;
            unpacking=!item.original;
            BeginCarry(player,item.type,item.original);
        }
        float discardTime;
        internal void SwitchSlot(int index)
        {
            var bag=carrier.GetComponent<FiveBoxInventory>();
            if(index==bag.Selected) return;
            var player=carrier;
            moving=null;
            unpacking=false;
            EndCarry(true);
            bag.Select(index);
            if(bag.SelectedFurniture!=null) Resume(player);
        }
        void EndCarry(bool storing=false)
        {
            if(moving) moving.gameObject.SetActive(true);
            if(unpacking && dock) dock.gameObject.SetActive(true);
            unpacking=false;
            alerts.Clear();aiming=false;
            preview?.Dispose();preview=null;
            if(parcel) Destroy(parcel);
            if(carrier)
            {
                var bag=carrier.GetComponent<FiveBoxInventory>();
                if(!storing) bag.furniture[bag.Selected]=null;
                discardTime=0;
                carrier.blocked=carrier.atCounter;
                carrier.skipClickFrame=Time.frameCount;
            }
            carrier=null;Cancel();
        }
        void OnDisable(){if(carrier) EndCarry();}
        void Update()
        {
            if(desk && desk.day) peak=Mathf.Max(peak,desk.Reputation);
            Ship();
            if(!carrier) return;
            if(!CanEdit || carrier.atCounter){EndCarry();return;}
            if(startFrame==Time.frameCount) return;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;var m=Mouse.current;
            if(k==null || m==null) return;
            int slotIndex=-1;
            for(int i=0;i<5;i++) if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame) slotIndex=i;
            bool discard=k.eKey.isPressed;
            bool restore=k.gKey.wasPressedThisFrame;
            bool cancel=m.rightButton.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame;
            bool rotate=k.rKey.wasPressedThisFrame,place=m.leftButton.wasPressedThisFrame;
#else
            int slotIndex=-1;
            for(int i=0;i<5;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))) slotIndex=i;
            bool discard=Input.GetKey(KeyCode.E);
            bool restore=Input.GetKeyDown(KeyCode.G);
            bool cancel=Input.GetMouseButtonDown(1)||Input.GetKeyDown(KeyCode.Escape);
            bool rotate=Input.GetKeyDown(KeyCode.R),place=Input.GetMouseButtonDown(0);
#endif
            if(slotIndex>=0){SwitchSlot(slotIndex);return;}
            if(discard && Physics.Raycast(carrier.view.transform.position,carrier.view.transform.forward,
                out var binHit,carrier.distance,carrier.targetMask,QueryTriggerInteraction.Ignore)
                && binHit.collider.GetComponentInParent<WasteBin>())
            {
                discardTime+=Time.deltaTime;
                if(discardTime>=carrier.discardSeconds)
                {
                    if(moving)
                    {
                        var rack=moving.GetComponent<TrayRack>();
                        if(rack && rack.Loaded){message="쟁반을 먼저 꺼내세요";return;}
                        var shelf=moving.GetComponent<DisplaySlot>();
                        if(shelf && shelf.Count>0){message="진열대를 먼저 비워 주세요";return;}
                        Destroy(moving.gameObject);
                        moving=null;
                        desk.navigation.Rebuild();
                    }
                    else if(unpacking && dock)
                    {
                        Destroy(dock.gameObject);dock=null;unpacking=false;
                        desk.GetComponent<SupplyPhone>().dockReserved=false;
                    }
                    EndCarry();
                }
                return;
            }
            discardTime=0;
            if(restore){EndCarry();return;}
            if(cancel){if(aiming) TogglePlacement();return;}
            if(!aiming){if(place) TogglePlacement();return;}
            if(rotate) RotatePreview();
            var eye=carrier.view.transform;
            var ray=new Ray(eye.position,eye.forward);
            bool pickedLast=picked;
            picked=new Plane(Vector3.up,0).Raycast(ray,out float range) && range<5.5f;
            if(picked)
            {
                var snapped=RootAt(ray.GetPoint(range));
                if(!pickedLast || target!=snapped || rotate)
                {
                    message="";dirtyPreview=true;
                    target=snapped;
                }
            }
            if(!picked)
            {
                if(Time.unscaledTime>=nextObstacleScan) CollectReservations(carrier);
                ShowAccess(false);preview.HideModel(true);return;
            }
            bool obscured=Physics.Raycast(ray,out var hit,range-.04f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            bool fits=Valid(carrier);
            if(obscured) conflicts.Add(hit.collider.bounds);
            if(fits && !obscured && ((dirtyPreview && (Time.unscaledTime>=nextPreview || place)) || Time.unscaledTime>=nextPreview+.65f))
                RefreshRoutes();
            bool blocked=!fits || obscured || (!dirtyPreview && !routesOK);
            bool ok=!blocked && !dirtyPreview;
            ShowAccess(true);
            preview.Draw(target,Rotation,Reservation,blocked,conflicts);
            message=!fits?(clearanceHint??"다른 가구, 사람 또는 입고 구역과 겹칩니다"):obscured?"시야가 막혀 있습니다":dirtyPreview?"동선 확인 중":routeHint;
            if(place && ok)
            {
                if(moving) moving.gameObject.SetActive(true);
                Physics.SyncTransforms();
                Install(carrier);
                if(carrier && moving) moving.gameObject.SetActive(false);
            }
        }
#if UNITY_EDITOR
        internal bool TestBlocked(Vector3 at)
        {
            target=RootAt(at);picked=true;RefreshRoutes();
            return !routesOK && alerts.Count>0;
        }
        internal void TestInstall(Vector3 at)
        {
            target=RootAt(at);picked=true;
            RefreshRoutes();
            if(!routesOK) throw new System.Exception(routeHint);
            Install(carrier);
            if(carrier) throw new System.Exception(message);
        }
        internal void TestCancel()=>TogglePlacement();
        internal void TestReturn()=>EndCarry();
#endif
        internal string Hint=>discardTime>0?
            (moving && moving.GetComponent<DisplaySlot>()?.Count>0?"진열대를 먼저 비워 주세요":
                $"가구 폐기   {Mathf.Min(100,(int)(100*discardTime/carrier.discardSeconds))}%"):
            names[kind]+"   ·   1~5 전환   G 원위치\n폐기함에서 E 꾹   ·   폐기\n"+
            (aiming?"좌클릭 설치   R 회전   우클릭 / Esc 취소\n<color=#FFCD42>가구 자리</color>   <color=#52EEFF>배치 금지</color>   <color=#FF7878>막힘</color>\n"+(picked?message:"가까운 빈 바닥을 바라보세요"):
                "좌클릭 배치 재개");
    }
}
