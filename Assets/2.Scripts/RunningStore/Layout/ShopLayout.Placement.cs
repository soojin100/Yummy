using UnityEngine;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        float Depth=>10+Level*4;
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
        void TogglePlacement()
        {
            aiming=!aiming;
            picked=false;dirtyPreview=true;nextPreview=0;
            grid.SetActive(aiming);preview.SetActive(false);marker.SetActive(false);zones.SetActive(false);
        }
        public void RotatePreview(){if(kind>=0) heading=(heading+1)%4;}
        Vector3 Size=>IsRack(kind)?TrayRack.Size(Mobile(kind),Rank(kind)):kind==4?new Vector3(1.15f,1,1.84f):kind==3?new Vector3(1.15f,.92f,.86f):new Vector3(1.43f,1.1f,1.12f);
        Quaternion Rotation=>Quaternion.Euler(0,heading*90,0);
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
        Vector3 Center=>target+Rotation*Vector3.back*(kind==4?.49f:0);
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
            var bag=player.GetComponent<FiveBoxInventory>();
            bag.furniture[bag.Selected]=new FiveBoxInventory.Furniture{
                layout=this,type=type,label=names[type],original=original};
            Cancel();kind=type;carrier=player;moving=original;
            player.blocked=true;ShowGrid();
            zones=new GameObject("손님 및 직원 접근 영역");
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
            preview=DiningTable.Part(null,Vector3.zero,new Vector3(Footprint.x,.035f,Footprint.z),m);
            for(int i=1;i<Mathf.RoundToInt(Footprint.x/Unit);i++)
                DiningTable.Part(preview.transform,new Vector3(i*Unit/Footprint.x-.5f,.58f,0),new Vector3(.009f,.1f,1),null);
            for(int i=1;i<Mathf.RoundToInt(Footprint.z/Unit);i++)
                DiningTable.Part(preview.transform,new Vector3(0,.58f,i*Unit/Footprint.z-.5f),new Vector3(1,.1f,.009f),null);
            marker=DiningTable.Part(null,Vector3.zero,new Vector3(.17f,.105f,.17f),m);
            if(moving)
            {
                heading=Mathf.RoundToInt(moving.eulerAngles.y/90)%4;
                moving.gameObject.SetActive(false);
            }
            startFrame=Time.frameCount;
        }
        internal void Resume(BoxInput player)
        {
            var item=player.GetComponent<FiveBoxInventory>().SelectedFurniture;
            unpacking=!item.original;
            BeginCarry(player,item.type,item.original);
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
            if(moving) moving.gameObject.SetActive(true);
            if(unpacking && dock) dock.gameObject.SetActive(true);
            unpacking=false;
            pads.Clear();alerts.Clear();aiming=false;
            if(zones) Destroy(zones);
            if(grid){grid.SetActive(false);Destroy(grid);}
            if(parcel) Destroy(parcel);if(preview) Destroy(preview);if(marker) Destroy(marker);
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
        internal string Hint=>discardTime>0?
            (moving && moving.GetComponent<DisplaySlot>()?.Count>0?"진열대를 먼저 비워 주세요":
                $"가구 폐기   {Mathf.Min(100,(int)(100*discardTime/carrier.discardSeconds))}%"):
            names[kind]+"   1~5 전환   폐기함에서 E 꾹   Q 원위치\n"+
            (aiming?"좌클릭 설치   R 회전   우클릭 취소\n"+(picked?message:"가까운 빈 바닥을 바라보세요"):
                "좌클릭 배치 재개");
    }
}
