using UnityEngine;
using UnityEngine.AI;
namespace Oisiku.Boxes
{
    public static class ShopTraffic
    {
        static int sequence;
        public static void Configure(NavMeshAgent agent)
        {
            agent.radius=.30f;
            agent.height=1.7f;
            agent.obstacleAvoidanceType=ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority=22+(sequence++%55);
            agent.autoBraking=true;
            agent.autoRepath=true;
            agent.acceleration=12;
            agent.angularSpeed=540;
        }
        public static bool Free(Vector3 at,NavMeshAgent self=null)
        {
            foreach(var a in Object.FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None))
            {
                if(a==self || !a.isActiveAndEnabled) continue;
                if((a.transform.position-at).sqrMagnitude<.81f) return false;
            }
            return true;
        }
        public static bool Entry(Transform door,out Vector3 at)
        {
            at=door.position;
            if(!NavMesh.SamplePosition(at,out var sample,.7f,NavMesh.AllAreas)) return false;
            at=sample.position;
            return Free(at);
        }
    }
}
