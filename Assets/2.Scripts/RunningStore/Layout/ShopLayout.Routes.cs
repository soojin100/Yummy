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
    }
}
