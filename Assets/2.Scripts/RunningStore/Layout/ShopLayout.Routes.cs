using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    public sealed partial class ShopLayout
    {
        int used;
        static void Paint(GameObject o,Color color)
        {
            var block=new MaterialPropertyBlock();
            block.SetColor("_Color",color);block.SetColor("_BaseColor",color);
            o.GetComponent<Renderer>().SetPropertyBlock(block);
        }
        void Pad(Vector3 at,Color color,bool warning)
        {
            if(used==pads.Count) pads.Add(DiningTable.Part(zones.transform,Vector3.zero,Vector3.one,desk.GetComponent<SupplyPhone>().carton));
            var pad=pads[used++];
            pad.SetActive(true);
            pad.transform.position=new Vector3(at.x,warning?.115f:.08f,at.z);
            pad.transform.localScale=new Vector3(.61f,.025f,.61f);
            Paint(pad,color);
        }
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
                alerts.Add((start,"출입구"));Pad(start,Color.red,true);
            }
            foreach(var point in Proposed())
            {
                bool free=Route(start+offset,point.pos+offset);
                if(!free) alerts.Add(point);
                Pad(point.pos,!free?Color.red:point.title.StartsWith("직원")?new Color(1,.59f,.04f):Color.cyan,!free);
            }
            foreach(var point in Existing())
            {
                if(!Route(start,point.pos) || Route(start+offset,point.pos+offset)) continue;
                alerts.Add(point);Pad(point.pos,Color.red,true);
            }
        }
        void RefreshRoutes()
        {
            alerts.Clear();used=0;
            var size=kind==4?new Vector3(1.15f,.8f,.86f):Size;
            bool built=desk.navigation.Preview(target+Vector3.up*(size.y*.5f),size,Rotation,Inspect);
            for(int i=used;i<pads.Count;i++) pads[i].SetActive(false);
            routesOK=built && alerts.Count==0;
            routeHint=!built?"보행 영역을 생성하지 못했습니다":alerts.Count==0?"설치 가능":
                alerts[0].title+" 접근 불가 · 빨간 구역을 비우세요";
            dirtyPreview=false;
            nextPreview=Time.unscaledTime+.14f;
        }
        static bool Route(Vector3 start,Vector3 end)
        {
            if(!NavMesh.SamplePosition(start,out var a,.6f,NavMesh.AllAreas) ||
               !NavMesh.SamplePosition(end,out var b,.34f,NavMesh.AllAreas)) return false;
            var path=new NavMeshPath();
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
            if(desk.basketRack) yield return (desk.basketRack.position+desk.basketRack.forward*.83f-Vector3.up*.75f,"장바구니 거치대");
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
            Vector3 size=Footprint;
            var area=Reservation;
            foreach(var item in player.GetComponent<FiveBoxInventory>().furniture)
            {
                if(item==null || !item.original || item.original==moving) continue;
                foreach(var c in item.original.GetComponentsInChildren<BoxCollider>(true))
                {
                    var sizeInWorld=Vector3.Scale(c.size,c.transform.lossyScale);
                    var bounds=new Bounds(c.transform.TransformPoint(c.center),sizeInWorld);
                    if(area.Intersects(bounds)) return false;
                }
            }
            foreach(var cells in FindObjectsByType<FurnitureCells>(FindObjectsSortMode.None))
                if(cells.transform!=moving && cells.gameObject.scene==gameObject.scene && area.Intersects(cells.area)) return false;
            Vector3 center=Center;
            float w=(heading%2==0?size.x:size.z)/2, h=(heading%2==0?size.z:size.x)/2;
            if(Mathf.Abs(center.x)+w>6.001f || center.z+h>5.001f || center.z-h<5-Depth-.001f) return false;
            if((player.transform.position-center).sqrMagnitude<1.3f) return false;
            foreach(var a in FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
                if(a.gameObject.scene==gameObject.scene && (a.transform.position-center).sqrMagnitude<2.4f) return false;
            // 의자는 착석을 위해 콜라이더가 없으므로 가구 배치 시 따로 검사한다.
            foreach(var t in FindObjectsByType<DiningTable>(FindObjectsSortMode.None))
            {
                if(t.transform==moving || t.gameObject.scene!=gameObject.scene) continue;
                Vector3 delta=t.Seat-center;
                if(Mathf.Abs(delta.x)<w+.32f && Mathf.Abs(delta.z)<h+.32f) return false;
            }
            var delivery=desk.GetComponent<SupplyPhone>().Point;
            if(Mathf.Abs(center.x-delivery.x)<w+.46f && Mathf.Abs(center.z-delivery.z)<h+.4f) return false;
            foreach(var cart in FindObjectsByType<TrayRack>(FindObjectsSortMode.None))
            {
                if(!cart.mobile || cart.gameObject.scene!=gameObject.scene) continue;
                var parking=cart.Parking;
                var handle=parking-cart.ParkRotation*Vector3.forward*.77f;
                if(Mathf.Abs(center.x-parking.x)<w+.36f && Mathf.Abs(center.z-parking.z)<h+.36f) return false;
                if(Mathf.Abs(center.x-handle.x)<w+.31f && Mathf.Abs(center.z-handle.z)<h+.31f) return false;
            }
            var register=desk.GetComponent<ShopStaff>().RegisterPoint;
            if(Mathf.Abs(center.x-register.x)<w+.32f && Mathf.Abs(center.z-register.z)<h+.32f) return false;
            foreach(var c in Physics.OverlapBox(center+Vector3.up*(size.y/2+.03f),size/2-Vector3.one*.004f,Rotation,Physics.AllLayers,QueryTriggerInteraction.Ignore))
                if(!moving || !c.transform.IsChildOf(moving)) return false;
            return true;
        }
    }
}
