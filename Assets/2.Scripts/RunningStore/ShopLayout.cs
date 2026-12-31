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
        public int[] expansionCosts={9000,16000};
        public int[] requiredPieces={4,48};
        public int[] requiredReputation={0,20};
        public int Level {get;private set;}
        const int LooseTray=11, Bin=12, FirstStorage=13, Register=100;
        bool MovingRegister=>kind==Register;
        static FurnitureTable.Row[] Catalog=>FurnitureTable.Data.Rows;
        internal int CatalogCount=>desk.kitchen?Catalog.Length:5;
        static bool IsStorage(int type)=>type>=FirstStorage && type<=15;
        static int Rank(int type)=>1+(type-5)/2;
        static bool Mobile(int type)=>type%2==0;
        static bool IsRack(int type)=>type>=5 && type<LooseTray;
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
        bool WallShelf=>(kind>=0 && kind<3) || IsStorage(kind);
        float SnapUnit=>WallShelf?FurnitureCells.Step(Unit):Unit;
        Vector3 Footprint=>FurnitureCells.RoundedSize(Size,SnapUnit);
        // Use the rear edge of the rounded cells, keeping all clearance on the working side.
        float RearShift=>kind==4?.49f:(WallShelf || (kind>=ShopFixture.FirstStation && !MovingRegister))
            ?Mathf.Max(0,(Footprint.z-Size.z)*.5f-.003f)*(kind==ShopFixture.FirstStation+6?-1:1):0;
        Vector3 Offset=>Rotation*Vector3.forward*RearShift;
        Vector3 edgeCorrection;
        Vector3 RootAt(Vector3 aim)
        {
            var grid=FurnitureCells.Align(aim,Size,Rotation,SnapUnit);
            var model=grid+Offset;
            edgeCorrection=Vector3.zero;
            if(!WallShelf) return model;
            // Wall centres sit on the floor boundary. Use their inner faces, not the
            // outside grid edge, and leave the interaction side facing the aisle.
            var extent=Rotation*Size*.5f;
            var outward=Rotation*Vector3.forward;
            var room=FloorArea;
            foreach(var wall in roomWalls)
            {
                if(!wall || !wall.enabled) continue;
                var b=wall.bounds;
                if(b.size.x>b.size.z)
                {
                    if(outward.z>=-.001f && b.center.z>room.center.z && grid.z+ReservationHalfZ>=room.max.z-.001f)
                        edgeCorrection.z=b.min.z-.003f-Mathf.Abs(extent.z)-model.z;
                    if(outward.z<=.001f && b.center.z<room.center.z && grid.z-ReservationHalfZ<=room.min.z+.001f)
                        edgeCorrection.z=b.max.z+.003f+Mathf.Abs(extent.z)-model.z;
                }
                else
                {
                    if(outward.x>=-.001f && b.center.x>0 && grid.x+ReservationHalfX>=room.max.x-.001f)
                        edgeCorrection.x=b.min.x-.003f-Mathf.Abs(extent.x)-model.x;
                    if(outward.x<=.001f && b.center.x<0 && grid.x-ReservationHalfX<=room.min.x+.001f)
                        edgeCorrection.x=b.max.x+.003f+Mathf.Abs(extent.x)-model.x;
                }
            }
            return model+edgeCorrection;
        }
        float ReservationHalfX=>Mathf.Abs((Rotation*Footprint).x)*.5f;
        float ReservationHalfZ=>Mathf.Abs((Rotation*Footprint).z)*.5f;
        readonly List<BoxCollider> roomWalls=new();
        Bounds Reservation
        {
            get
            {
                var s=Rotation*Footprint;
                return new Bounds(Center,new Vector3(Mathf.Abs(s.x)-.005f,1,Mathf.Abs(s.z)-.005f));
            }
        }
        readonly List<Bounds> conflicts=new List<Bounds>();
        struct Space
        {
            public Bounds area;
            public string name;
            public Vector3 point, step;
            public int count;
            public bool exclusive;
        }
        readonly List<Space> fixedAccess=new();
        readonly List<Space> proposedAccess=new();
        readonly List<Bounds> blockedAccess=new();
        string clearanceHint;
        int accessRevision;
        FurnitureAccess selectedAccess;

        void AddSpaces(List<Space> list,FurnitureAccess settings,Vector3 origin,Quaternion rotation)
        {
            if(!settings) return;
            bool register=settings.transform==desk.transform;
            bool basket=settings.TryGetComponent<ShopFixture>(out var fixture) && fixture.IsBasket;
            bool table=settings.TryGetComponent<DiningTable>(out _);
            bool bin=settings.TryGetComponent<WasteBin>(out _);
            foreach(var zone in settings.zones)
            {
                bool queue=register && zone.role==FurnitureAccess.Role.Main;
                if(queue && (!desk.first || desk.maxGuests<=0)) continue;
                if(register && zone.role==FurnitureAccess.Role.Pickup && !desk.returns) continue;
                var forward=queue?rotation*desk.transform.InverseTransformDirection(desk.first.forward):rotation*Vector3.forward;
                var point=zone.Point(origin,rotation);
                int count=queue?desk.maxGuests:1;
                list.Add(new Space{
                    point=point, count=bin?0:count, step=queue?-forward*desk.spacing:Vector3.zero,
                    area=zone.Area(point,forward,(count-1)*desk.spacing),
                    name=zone.name, exclusive=register || basket || table
                });
            }
        }
        static IEnumerable<(Vector3 pos,string title)> Points(List<Space> spaces)
        {
            foreach(var space in spaces)
                for(int i=0;i<space.count;i++)
                    yield return (space.point+space.step*i,space.name);
        }
        void CollectAccess()
        {
            accessRevision=FurnitureAccess.Revision;
            fixedAccess.Clear();
            foreach(var item in FindObjectsByType<FurnitureAccess>(FindObjectsSortMode.None))
            {
                if(item.transform==moving || item.gameObject.scene!=gameObject.scene) continue;
                if(item.TryGetComponent<TrayRack>(out var cart) && cart.mobile)
                    AddSpaces(fixedAccess,item,cart.Parking,cart.ParkRotation);
                else AddSpaces(fixedAccess,item,item.transform.position,item.transform.rotation);
            }
        }
        void CollectProposed()
        {
            proposedAccess.Clear();
            AddSpaces(proposedAccess,selectedAccess,target,Rotation);
        }
        void Inspect(Vector3 offset)
        {
            var start=desk.entrance.position;
            if(!NavMesh.SamplePosition(start+offset,out var entry,.34f,NavMesh.AllAreas))
            {
                alerts.Add((start,"출입구"));
            }
            var path=new NavMeshPath();
            foreach(var point in Points(proposedAccess))
                if(!Route(start+offset,point.pos+offset,path)) alerts.Add(point);
            foreach(var point in Existing())
                if(Route(start,point.pos,path) && !Route(start+offset,point.pos+offset,path))
                    alerts.Add(point);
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
            if(!MovingRegister)
            {
                if(desk.returns) Reserve(desk.returns.position,.32f,.32f);
            }
            foreach(var cart in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
            {
                if(!cart.mobile || cart.transform==moving || cart.gameObject.scene!=gameObject.scene) continue;
                Reserve(cart.Parking,.36f,.36f);
            }
        }

        void ScanObstacles()
        {
            // Same height, layers and trigger policy as the final placement overlap.
            // Include child colliders even for scene furniture without FurnitureCells.
            obstacles.Clear();
            float height=carrier?Footprint.y:1.1f;
            var center=new Vector3(0,height*.5f+.03f,5-Depth*.5f);
            var half=new Vector3(6,height*.5f-.004f,Depth*.5f);
            foreach(var c in Physics.OverlapBox(center,half,Quaternion.identity,Physics.AllLayers,QueryTriggerInteraction.Ignore))
            {
                if(moving && c.transform.IsChildOf(moving)) continue;
                if(WallShelf && c is BoxCollider wall && roomWalls.Contains(wall)) continue;
                obstacles.Add(c.bounds);
            }
            nextObstacleScan=Time.unscaledTime+.15f;
        }

        void ShowAccess(bool includeProposed)
        {
            var grid=carrier?preview:inspection;
            if(Time.unscaledTime>=nextObstacleScan) ScanObstacles();
            grid.ClearAccess();
            foreach(var area in obstacles) grid.MarkAccess(area,false,false);
            foreach(var area in reservations) grid.MarkAccess(area,false,false);
            foreach(var entry in fixedAccess) grid.MarkAccess(entry.area,false,false);
            if(!includeProposed) return;
            foreach(var space in proposedAccess) grid.MarkAccess(space.area,false);
            foreach(var area in blockedAccess) grid.MarkAccess(area,true);
            if(dirtyPreview) return;
            foreach(var alert in alerts)
            {
                var point=new Vector3(alert.pos.x,.5f,alert.pos.z);
                // Highlight the actual destination, even for an entrance or an agent.
                grid.MarkAccess(new Bounds(point,new Vector3(.4f,1,.4f)),true);
                foreach(var entry in fixedAccess)
                    if(entry.area.Contains(point)) grid.MarkAccess(entry.area,true);
                foreach(var entry in proposedAccess)
                    if(entry.area.Contains(point)) grid.MarkAccess(entry.area,true);
            }
        }

        void RefreshRoutes()
        {
            CollectProposed();
            alerts.Clear();
            var model=moving?moving:Catalog[kind].Model.transform;
            bool built=desk.navigation.Preview(model,ModelPosition,Rotation,Inspect);
            routesOK=built && alerts.Count==0;
            routeHint=!built?"보행 영역을 생성하지 못했습니다":alerts.Count==0?"설치 가능":
                alerts[0].title+" 진입로 막힘 · 빨간 곳까지 통로를 남겨 주세요";
            dirtyPreview=false;
            nextPreview=Time.unscaledTime+.14f;
        }
        void TogglePlacement()
        {
            aiming=!aiming;
            hideDuringPlacement=false;
            picked=false;dirtyPreview=true;nextPreview=0;
            ShowAccess(false);preview.HideModel(GridVisible);parcel.SetActive(!aiming);
        }
        bool CanEdit=>(desk.day.Phase==DayPhase.Preparation || desk.day.Phase==DayPhase.Open) && !desk.navigation.useExistingNavMesh;
        public void RotatePreview(){if(kind>=0) heading=(heading+1)%4;}
        void Start()
        {
            // 이전 버전의 데모 씬은 기본 블록 위치로 참조를 찾는다.
            foreach(var go in gameObject.scene.GetRootGameObjects())
            {
                var t=go.transform;
                if(!go.TryGetComponent<BoxCollider>(out var wall)) continue;
                if(wall.bounds.size.y>3f && (wall.bounds.size.x>=10f || wall.bounds.size.z>=10f))
                    roomWalls.Add(wall);
                if(!floor && t.position==new Vector3(0,-.1f,0)) floor=t;
                if(!backWall && t.position==new Vector3(0,1.6f,-5)) backWall=t;
                if(!leftWall && t.position==new Vector3(-6,1.6f,0)) leftWall=t;
                if(!rightWall && t.position==new Vector3(6,1.6f,0)) rightWall=t;
            }
        }
        public void Cancel(){selectedFixture=null;selectedAccess=null;kind=-1;moving=null;picked=false;heading=0;message="";}
        Vector3 ModelPosition=>target+Vector3.up*(kind==Bin?.5f:kind==ShopFixture.BasketStand?.75f:0);
        ShopFixture selectedFixture;
        Vector3 Size=>selectedFixture?selectedFixture.size:MovingRegister?new Vector3(1.2f,1.22f,1.55f):kind==Bin?new Vector3(.8f,1,.8f):IsStorage(kind)?new Vector3(.73f,2,.54f):IsRack(kind)?TrayRack.Size(Mobile(kind),Rank(kind)):kind==4?new Vector3(1.15f,1,1.84f):kind==3?new Vector3(1.15f,.92f,.86f):new Vector3(1.43f,1.1f,1.12f);
        Quaternion Rotation=>Quaternion.Euler(0,heading*90,0);
        static bool Route(Vector3 start,Vector3 end,NavMeshPath path=null)
        {
            if(!NavMesh.SamplePosition(start,out var a,.6f,NavMesh.AllAreas) ||
               !NavMesh.SamplePosition(end,out var b,.34f,NavMesh.AllAreas)) return false;
            path??=new NavMeshPath();
            return NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path) && path.status==NavMeshPathStatus.PathComplete;
        }
        IEnumerable<(Vector3 pos,string title)> Existing()
        {
            yield return (desk.entrance.position,"입구");
            yield return (desk.exit.position,"출구");
            foreach(var point in Points(fixedAccess)) yield return point;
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
            blockedAccess.Clear();
            foreach(var entry in fixedAccess)
            {
                if(!area.Intersects(entry.area)) continue;
                conflicts.Add(entry.area);
                blockedAccess.Add(entry.area);
                clearanceHint??=entry.name+" 공간을 비워 주세요";
            }
            CollectProposed();
            foreach(var space in proposedAccess)
            {
                var use=space.area;
                // Aisles can be shared. A chair, queue or basket station needs its own space.
                foreach(var entry in fixedAccess)
                {
                    if((!space.exclusive && !entry.exclusive) || !use.Intersects(entry.area)) continue;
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
                    clearanceHint??=space.name+" 이용 공간이 막혀 있습니다";
                    break;
                }
            }
            if(WallShelf && edgeCorrection!=Vector3.zero)
            {
                center=target;
                size=Size;
            }
            foreach(var c in Physics.OverlapBox(center+Vector3.up*(size.y/2+.03f),size/2-Vector3.one*.004f,Rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(!moving || !c.transform.IsChildOf(moving)) conflicts.Add(c.bounds);
            return conflicts.Count==0;
        }
        Transform Create()
        {
            var row=Catalog[kind];
            var prefab=row.Model;
            if(!prefab) return null;
            var obj=Instantiate(prefab,kind<3?desk.shelfRoot:null,false);
            obj.name=row.Name;
            if(obj.TryGetComponent<DisplaySlot>(out var shelf)) shelf.ResetForPurchase(desk.pricing);
            if(obj.TryGetComponent<TrayRack>(out var rack)) rack.Build(desk.kitchen.Carton);
            return obj.transform;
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
            if(!t){message="가구 프리팹을 확인하세요";return;}
            var pos=t.position;var rot=t.rotation;
            required.AddRange(Points(proposedAccess));
            t.SetPositionAndRotation(ModelPosition,Rotation);
            message="바닥 보행 영역을 갱신하지 못했습니다";
            if(!desk.navigation.Rebuild(()=>CheckRoutes(required)))
            {
                if(fresh){t.gameObject.SetActive(false);Destroy(t.gameObject);}
                else t.SetPositionAndRotation(pos,rot);
                Physics.SyncTransforms();return;
            }
            if(fresh && IsStorage(kind)) desk.kitchen.RegisterStorage(t);
            if(fresh && kind==Bin) t.GetComponent<WasteBin>().account=desk.waste;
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
            dock=FurnitureParcel.Deliver(this,next.type,Catalog[next.type].Name,point,supply.carton);
            supply.dockReserved=true;
            shipments.Dequeue();
            deliveryStatus="";
        }
        public string Receive(BoxInput player,FurnitureParcel box)
        {
            if(!box || box!=dock || !box.gameObject.activeInHierarchy || !CanEdit || Carrying) return "지금은 설치할 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 먼저 선택하세요";
            if(!box.Opened){box.Open();return "상자 개봉 완료 · 다시 좌클릭해서 가구 꺼내기";}
            if(box.kind==LooseTray || box.kind==ShopFixture.Basket)
            {
                var item=box.kind==LooseTray?desk.kitchen.EmptyTray(box.transform.position):
                    Instantiate(Catalog[box.kind].Model,box.transform.position,Quaternion.identity).GetComponent<CarryBox>();
                if(!player.GetComponent<FiveBoxInventory>().TryPickUp(item))
                {
                    Destroy(item.gameObject);
                    return "빈 슬롯을 선택하세요";
                }
                box.gameObject.SetActive(false);
                Destroy(box.gameObject);
                dock=null;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
                return item.kind==BoxKind.Basket?"장바구니 수령 · 거치대에 좌클릭으로 반납":"빈 쟁반 수령";
            }
            unpacking=true;
            box.gameObject.SetActive(false);
            BeginCarry(player,box.kind,null);
            return "";
        }
        BoxInput carrier;
        GameObject parcel;
        FurniturePreview preview,inspection;
        bool pinned,hideDuringPlacement;
        float inspectionDepth;
        BoxInput observer;
        internal bool GridVisible=>carrier?(aiming?!hideDuringPlacement:pinned):pinned;
        Bounds FloorArea=>new Bounds(new Vector3(0,0,5-Depth*.5f),new Vector3(12,0,Depth));

        internal void ToggleGrid(BoxInput player)
        {
            if(!player || !isActiveAndEnabled) return;
            observer=player;
            if(Placing)
            {
                hideDuringPlacement=!hideDuringPlacement;
                preview.SetGridVisible(!hideDuringPlacement);
                return;
            }
            pinned=!pinned;
            if(carrier)
            {
                ShowAccess(false);
                preview.HideModel(pinned);
            }
            else UpdateInspection();
        }

        void UpdateInspection()
        {
            if(!pinned || !observer)
            {
                inspection?.Dispose();inspection=null;
                return;
            }
            if(inspection==null || inspectionDepth!=Depth)
            {
                inspection?.Dispose();
                inspectionDepth=Depth;
                inspection=new FurniturePreview(FloorArea,Unit);
                CollectAccess();
                nextObstacleScan=0;
            }
            if(Time.unscaledTime<nextObstacleScan) return;
            CollectReservations(observer);
            ShowAccess(false);
            inspection.HideModel(true);
        }
        Vector3 Center=>target-Offset-edgeCorrection;
        public bool Carrying=>carrier;
        internal int Cost(int i)=>Catalog[i].Price;
        internal string FurnitureName(int type)=>Catalog[type].Name;
        internal string PurchaseBlock(int type)
        {
            if(type<0 || type>=CatalogCount) return "취급하지 않는 상품";
            if(!Catalog[type].Model) return "프리팹 누락";
            if(desk.Reputation<Catalog[type].RequiredReputation) return $"평판 {Catalog[type].RequiredReputation}부터 구매 가능";
            return CanEdit ? "" : "영업 상태와 매장 이동 설정 확인";
        }
        internal int DeliveryCount=>shipments.Count+(dock?1:0);
        internal string DeliveryInfo=>dock ? dock.label+" 도착 · 입고 구역에서 수령" :
            shipments.Count==0 ? "가구 배송 대기 없음" :
            $"{Catalog[shipments.Peek().type].Name}  {Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))}초  ·  대기 {shipments.Count}건  {deliveryStatus}";
        internal void QueuePaid(int type,int count)
        {
            var due=Time.time+desk.GetComponent<SupplyPhone>().delay;
            for(int n=0;n<count;n++) shipments.Enqueue(new Delivery{type=type,due=due});
        }
        public void DrawFurniture(BoxBarUI ui)
        {
            ui.Label("Delivery","재료 입고 구역으로 배송됩니다. 좌클릭으로 개봉 후 다시 클릭해 꺼내세요.");
            for(int i=0;i<Mathf.Min(8,CatalogCount);i++)
            {
                ui.Label("Name"+i,$"{Catalog[i].Name}      {Cost(i):N0}원");
                if(ui.Button("Buy"+i,"구매 및 배송 요청")) OrderFurniture(i);
            }
            string info=dock?dock.label+" 도착 · 입고 구역에서 수령":shipments.Count==0?"배송 대기 없음":
                Catalog[shipments.Peek().type].Name+"  "+Mathf.Max(0,Mathf.CeilToInt(shipments.Peek().due-Time.time))+"초  "+deliveryStatus;
            ui.Label("Shipment",message+"\n"+info+"    대기 "+shipments.Count+"건");
        }
        internal void OrderFurniture(int i)
        {
            message=PurchaseBlock(i);
            if(message.Length>0) return;
            if(!desk.day.Spend(Cost(i))) message="잔액 부족";
            else
            {
                QueuePaid(i,1);
                message=Catalog[i].Name+" 주문 완료";
            }
        }
        bool Busy(Transform t)
        {
            if(t==desk.transform) return desk.InUse;
            if(t.TryGetComponent<ShopFixture>(out var unit))
            {
                if(unit.Reserved || (unit.IsKitchen && desk.kitchen.StationBusy(unit))) return true;
            }
            else foreach(var slot in t.GetComponentsInChildren<IngredientContainer>(true))
                if(slot.Count>0 || slot.worker) return true;
            var s=t.GetComponent<DisplaySlot>();
            var rack=t.GetComponent<TrayRack>();
            if(rack && (rack.Driver || rack.Reserved)) return true;
            var b=t.GetComponent<BoxStand>();
            var table=t.GetComponent<DiningTable>();
            if((s && s.Reserved>0) || (b && (b.reservedBy || (!b.fixture && b.Occupant))) || (table && !table.Free)) return true;
            foreach(var a in FindObjectsByType<CustomerController>(FindObjectsSortMode.None)) if(a.Uses(t)) return true;
            foreach(var a in FindObjectsByType<StoreWorker>(FindObjectsSortMode.None)) if(a.Uses(t)) return true;
            return false;
        }
        public string Lift(BoxInput player,Transform t)
        {
            if(!CanEdit || Carrying || !t) return "지금은 옮길 수 없습니다";
            if(player.GetComponent<FiveBoxInventory>().Occupied) return "빈 슬롯을 선택하세요";
            if(t==desk.transform)
            {
                if(desk.InUse) return "계산과 대기줄 처리가 끝나면 옮길 수 있습니다";
                BeginCarry(player,Register,t);
                return "";
            }
            if(t.TryGetComponent<TrayRack>(out var holder))
            {
                if(holder.Driver) return "운반대 손잡이를 먼저 놓아 주세요";
                if(holder.Reserved) return "직원이 쟁반을 사용 중입니다";
            }
            if(Busy(t)) return t.GetComponent<ShopFixture>() || t.GetComponent<TrayRack>()
                ?"작업이 끝나면 옮길 수 있습니다":"사용 중인 가구입니다. 내용물을 먼저 비워 주세요";
            var slot=t.GetComponent<DisplaySlot>();
            var rack=t.GetComponent<TrayRack>();
            var storage=t.GetComponentInChildren<IngredientContainer>();
            int type=t.TryGetComponent<ShopFixture>(out var unit)?unit.id:t.GetComponent<WasteBin>()?Bin:storage?FirstStorage+(int)storage.storage:
                rack?5+2*(rack.tier-1)+(rack.mobile?1:0):slot?(int)slot.storage:t.GetComponent<BoxStand>()?3:4;
            BeginCarry(player,type,t);
            return "";
        }
        void BeginCarry(BoxInput player,int type,Transform original)
        {
            var bag=player.GetComponent<FiveBoxInventory>();
            string label=type==Register?"계산대":Catalog[type].Name;
            bag.furniture[bag.Selected]=new FiveBoxInventory.Furniture{
                layout=this,type=type,label=label,original=original};
            Cancel();kind=type;carrier=player;moving=original;
            player.blocked=true;
            aiming=true;dirtyPreview=true;nextPreview=0;
            var m=desk.GetComponent<SupplyPhone>().carton;
            parcel=new GameObject(label);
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
            inspection?.Dispose();inspection=null;
            hideDuringPlacement=false;
            preview=new FurniturePreview(FloorArea,Unit);
            var model=preview.root.transform;
            var source=original?original:Catalog[type].Model.transform;
            selectedAccess=source.GetComponent<FurnitureAccess>();
            selectedFixture=source.GetComponent<ShopFixture>();
            preview.CopyModel(source);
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
                ShowOriginal(false);
            }
            startFrame=Time.frameCount;
        }
        // The register also hosts the shop managers. Hide only its physical parts.
        void ShowOriginal(bool visible)
        {
            if(!moving) return;
            if(!MovingRegister){moving.gameObject.SetActive(visible);return;}
            foreach(Transform child in moving)
                if(child.GetComponent<MeshRenderer>() && child.GetComponent<BoxCollider>())
                    child.gameObject.SetActive(visible);
        }
        int startFrame;
        
        internal void Resume(BoxInput player)
        {
            var item=player.GetComponent<FiveBoxInventory>().SelectedFurniture;
            unpacking=!item.original;
            BeginCarry(player,item.type,item.original);
        }
        WasteBin TargetBin()
        {
            var eye=carrier.view.transform;
            if(!Physics.Raycast(eye.position,eye.forward,out var hit,Mathf.Max(5.5f,carrier.distance),
                carrier.targetMask,QueryTriggerInteraction.Ignore)) return null;
            return hit.collider.GetComponentInParent<WasteBin>();
        }

        bool CanDiscard(ShopFixture item)
        {
            if(!item.IsBasket && !item.IsKitchen) return true;
            foreach(var other in FindObjectsByType<ShopFixture>(FindObjectsSortMode.None))
            {
                if(other==item || other.id!=item.id || other.Reserved) continue;
                if(item.IsBasket && item.transform==desk.basketRack) desk.basketRack=other.transform;
                if(item.IsKitchen && desk.kitchen.Linked(item)) other.ExchangeWorktop(item);
                return true;
            }
            return false;
        }
        void DiscardFurniture(WasteBin bin)
        {
            if(moving)
            {
                if(moving.TryGetComponent<ShopFixture>(out var unit))
                {
                    if(unit.Loaded || Busy(moving) || !CanDiscard(unit))
                    {
                        message=unit.Loaded?"거치대를 먼저 비워 주세요":"사용 가능한 같은 종류의 설비를 하나 이상 남겨 주세요";
                        discardTime=0;
                        return;
                    }
                }
                if(Busy(moving) || (moving.TryGetComponent<TrayRack>(out var rack) && rack.Loaded)
                    || (moving.TryGetComponent<DisplaySlot>(out var shelf) && shelf.Count>0))
                {
                    message="사용 중인 가구입니다. 먼저 비워 주세요";
                    discardTime=0;
                    return;
                }
                if(moving.TryGetComponent<WasteBin>(out var old)) old.TransferAccount(bin,desk);
                if(IsStorage(kind)) desk.kitchen.UnregisterStorage(moving);
                Destroy(moving.gameObject);
                moving=null;
                desk.navigation.Rebuild();
            }
            else if(unpacking && dock)
            {
                Destroy(dock.gameObject);dock=null;unpacking=false;
                desk.GetComponent<SupplyPhone>().dockReserved=false;
            }
            var player=carrier;
            EndCarry();
            player.Say("가구를 폐기했습니다");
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
            ShowOriginal(true);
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
        void OnDisable(){if(carrier) EndCarry();inspection?.Dispose();inspection=null;}
        void Update()
        {
            Ship();
            if((carrier || inspection!=null) && accessRevision!=FurnitureAccess.Revision)
            {
                CollectAccess();
                dirtyPreview=true;
                nextPreview=nextObstacleScan=0;
            }
            if(!carrier){UpdateInspection();return;}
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
            if(MovingRegister && (cancel || restore || desk.InUse)){EndCarry();return;}
            if(!MovingRegister && slotIndex>=0){SwitchSlot(slotIndex);return;}
            var disposal=MovingRegister?null:TargetBin();
            if(disposal)
            {
                if(discard)
                {
                    discardTime+=Time.deltaTime;
                    if(discardTime>=carrier.discardSeconds) DiscardFurniture(disposal);
                    return;
                }
                discardTime=0;
                message="쓰레기통 · E를 길게 눌러 폐기";
                if(aiming){picked=false;ShowAccess(false);preview.HideModel(GridVisible);}
                if(!restore && !cancel) return;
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
                ShowAccess(false);preview.HideModel(GridVisible);return;
            }
            bool obscured=Physics.Raycast(ray,out var hit,range-.04f,Physics.AllLayers,QueryTriggerInteraction.Ignore);
            bool fits=Valid(carrier);
            if(obscured) conflicts.Add(hit.collider.bounds);
            if(fits && !obscured && ((dirtyPreview && (Time.unscaledTime>=nextPreview || place)) || Time.unscaledTime>=nextPreview+.65f))
                RefreshRoutes();
            bool blocked=!fits || obscured || (!dirtyPreview && !routesOK);
            bool ok=!blocked && !dirtyPreview;
            ShowAccess(true);
            preview.Draw(ModelPosition,Rotation,Reservation,blocked,conflicts);
            message=!fits?(clearanceHint??"다른 가구, 사람 또는 입고 구역과 겹칩니다"):obscured?"시야가 막혀 있습니다":dirtyPreview?"동선 확인 중":routeHint;
            if(place && ok)
            {
                ShowOriginal(true);
                Physics.SyncTransforms();
                Install(carrier);
                if(carrier && moving) ShowOriginal(false);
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
            ShowOriginal(true);
            Physics.SyncTransforms();
            Install(carrier);
            if(carrier){ShowOriginal(false);throw new System.Exception(message);}
        }
        internal void TestCancel()=>TogglePlacement();
        internal void TestReturn()=>EndCarry();
#endif
        internal string Hint=>MovingRegister?
            "계산대 이동   ·   좌클릭 설치   R 회전\n우클릭 / Esc / G 원위치\n"+
            (picked?message:"가까운 빈 바닥을 바라보세요"):discardTime>0?
            (moving && moving.GetComponent<DisplaySlot>()?.Count>0?"진열대를 먼저 비워 주세요":
                $"가구 폐기   {Mathf.Min(100,(int)(100*discardTime/carrier.discardSeconds))}%"):
            Catalog[kind].Name+"   ·   1~5 전환   G 원위치\n폐기함에서 E 꾹   ·   폐기\n"+
            (aiming?"좌클릭 설치   R 회전   우클릭 / Esc 취소\n<color=#FFCD42>가구 자리</color>   <color=#52EEFF>배치 금지</color>   <color=#FF7878>막힘</color>\n"+(picked || TargetBin()?message:"가까운 빈 바닥을 바라보세요"):
                "좌클릭 배치 재개");
    }
}
