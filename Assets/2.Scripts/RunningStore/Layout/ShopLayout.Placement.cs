#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        float Depth=>10+Level*4;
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
        void TogglePlacement()
        {
            aiming=!aiming;
            hideDuringPlacement=false;
            picked=false;dirtyPreview=true;nextPreview=0;
            ShowAccess(false);preview.HideModel(GridVisible);parcel.SetActive(!aiming);
        }
        public void RotatePreview(){if(kind>=0) heading=(heading+1)%4;}
        Vector3 ModelPosition=>target+Vector3.up*(kind==Bin?.5f:kind==ShopFixture.BasketStand?.75f:0);
        ShopFixture selectedFixture;
        Vector3 Size=>selectedFixture?selectedFixture.size:MovingRegister?new Vector3(1.2f,1.22f,1.55f):kind==Bin?new Vector3(.8f,1,.8f):IsStorage(kind)?new Vector3(.73f,2,.54f):IsRack(kind)?TrayRack.Size(Mobile(kind),Rank(kind)):kind==4?new Vector3(1.15f,1,1.84f):kind==3?new Vector3(1.15f,.92f,.86f):new Vector3(1.43f,1.1f,1.12f);
        Quaternion Rotation=>Quaternion.Euler(0,heading*90,0);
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
            // 내용물이 있는 진열대는 이동 중 원본 전체를 비활성화하므로
            // 떡이 사라진 것처럼 보인다. 비어 있을 때만 이동 대상으로 허용한다.
            if((s && (s.Reserved>0 || s.Count>0)) || (b && (b.reservedBy || (!b.fixture && b.Occupant))) || (table && !table.Free)) return true;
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
        internal string Hint=>MovingRegister?
            "계산대 이동   ·   좌클릭 설치   R 회전\n우클릭 / Esc / Q 원위치\n"+
            (picked?message:"가까운 빈 바닥을 바라보세요"):discardTime>0?
            (moving && moving.GetComponent<DisplaySlot>()?.Count>0?"진열대를 먼저 비워 주세요":
                $"가구 폐기   {Mathf.Min(100,(int)(100*discardTime/carrier.discardSeconds))}%"):
            Catalog[kind].Name+"   ·   1~5 전환   Q 원위치\n폐기함에서 E 꾹   ·   폐기\n"+
            (aiming?"좌클릭 설치   R 회전   우클릭 / Esc 취소\n<color=#FFCD42>가구 자리</color>   <color=#52EEFF>배치 금지</color>   <color=#FF7878>막힘</color>\n"+(picked || TargetBin()?message:"가까운 빈 바닥을 바라보세요"):
                "좌클릭 배치 재개");
    }
}
