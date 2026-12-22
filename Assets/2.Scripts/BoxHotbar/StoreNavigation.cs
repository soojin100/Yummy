using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

namespace Oisiku.Boxes
{
    // 데모 씬은 고정 설비와 바닥의 BoxCollider에서 보행 영역을 생성한다.
    public sealed class StoreNavigation : MonoBehaviour
    {
        public bool useExistingNavMesh;
        public Transform geometryRoot;
        NavMeshData data;
        NavMeshDataInstance handle;
        public bool Build()
        {
            if(useExistingNavMesh || handle.valid) return true;
            if(NavMesh.GetSettingsCount()==0) return false;
            var list=new List<NavMeshBuildSource>();
            Bounds bounds=new Bounds(transform.position,Vector3.one);
            var roots=geometryRoot?new[]{geometryRoot.gameObject}:gameObject.scene.GetRootGameObjects();
            foreach(var root in roots)
            foreach(var c in root.GetComponentsInChildren<BoxCollider>())
            {
                if(!c.enabled || c.GetComponent<FurnitureParcel>() || c.GetComponent<CheckoutPiece>() || c.GetComponentInParent<NavMeshAgent>() || c.isTrigger || c.GetComponentInParent<CarryBox>() ||
                    c.GetComponentInParent<FiveBoxInventory>() || c.attachedRigidbody) continue;
                bounds.Encapsulate(c.bounds);
                list.Add(new NavMeshBuildSource{
                    shape=NavMeshBuildSourceShape.Box,
                    transform=Matrix4x4.TRS(c.transform.TransformPoint(c.center),c.transform.rotation,Vector3.one),
                    size=Vector3.Scale(c.size,c.transform.lossyScale), area=0
                });
            }
            if(list.Count==0) return false;
            bounds.Expand(4);
            var settings=NavMesh.GetSettingsByIndex(0);
            settings.agentRadius=.30f;
            settings.overrideVoxelSize=true;
            settings.voxelSize=.075f;
            settings.minRegionArea=0;
            data=NavMeshBuilder.BuildNavMeshData(settings,list,bounds,Vector3.zero,Quaternion.identity);
            if(!data) return false;
            handle=NavMesh.AddNavMeshData(data);
            return handle.valid;
        }
        // 동기 재생성 중에는 에이전트만 일시 중단한다. 주문과 대기열 컴포넌트는 유지한다.
        public bool Rebuild(System.Func<bool> validate=null)
        {
            if(useExistingNavMesh) return false;
            var saved=new List<(NavMeshAgent agent,Vector3 point,bool moving,Vector3 goal,bool stopped)>();
            foreach(var a in FindObjectsOfType<NavMeshAgent>())
            {
                if(a.gameObject.scene!=gameObject.scene || !a.enabled || !a.isOnNavMesh) continue;
                saved.Add((a,a.transform.position,a.hasPath || a.pathPending,a.destination,a.isStopped));
                a.enabled=false;
            }
            var original=data;
            if(handle.valid) handle.Remove();
            handle=default;data=null;
            Physics.SyncTransforms();
            bool ok=false;
            try
            {
                ok=Build() && (validate==null || validate());
                if(ok) foreach(var entry in saved)
                    if(!NavMesh.SamplePosition(entry.point,out var sample,.6f,NavMesh.AllAreas)){ok=false;break;}
            }
            finally
            {
                if(!ok)
                {
                    if(handle.valid) handle.Remove();
                    if(data) Destroy(data);
                    data=original;
                    if(data) handle=NavMesh.AddNavMeshData(data);
                }
                else if(original) Destroy(original);
                foreach(var entry in saved)
                {
                    var a=entry.agent;
                    if(!a) continue;
                    if(NavMesh.SamplePosition(entry.point,out var hit,.6f,NavMesh.AllAreas))
                        a.transform.position=hit.position;
                    a.enabled=true;
                    if(!a.isOnNavMesh) continue;
                    if(entry.moving && !entry.stopped) a.SetDestination(entry.goal);
                    a.isStopped=entry.stopped;
                }
            }
            return ok;
        }
        void OnDestroy()
        {
            if(handle.valid) handle.Remove();
            if(data) Destroy(data);
        }
    }
}
