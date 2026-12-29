using UnityEngine;

namespace Oisiku.Boxes
{
    // Offsets are in metres on the floor, independent of the model's scale.
    [DisallowMultipleComponent]
    public sealed class FurnitureAccess : MonoBehaviour
    {
        public enum Role { Main, Service, Pickup }
        [System.Serializable]
        public struct Zone
        {
            public string name;
            [HideInInspector] public Role role;
            [InspectorName("접근 위치 (X, Z)"), Tooltip("가구 중심 기준 좌우 X, 앞뒤 Z (m). 가구와 함께 회전합니다.")]
            public Vector2 localXZ;
            [InspectorName("금지 영역 (폭, 깊이)"), Tooltip("접근점을 중심으로 한 전체 폭과 깊이 (m). 계산 대기열은 각 손님의 공간을 연결합니다.")]
            public Vector2 size;
            public Vector3 Offset => new Vector3(localXZ.x,0,localXZ.y);
            public Vector3 Point(Vector3 origin,Quaternion rotation)
            {
                origin.y=0;
                return origin+rotation*Offset;
            }
            public Bounds Area(Vector3 point,Vector3 forward,float span=0)
                => PlacementSpace.Front(point-forward*(span*.5f),forward,size.x,size.y+span);
        }
        [InspectorName("이용 공간")] public Zone[] zones = System.Array.Empty<Zone>();
        internal static int Revision {get;private set;}

        internal static Vector3 Offset(Transform root,Vector3 fallback,Role role=Role.Main)
        {
            if(root && root.TryGetComponent<FurnitureAccess>(out var settings))
                foreach(var zone in settings.zones)
                    if(zone.role==role) return zone.Offset;
            return fallback;
        }

        internal static Vector3 Point(Transform root,Vector3 fallback,Role role=Role.Main)
        {
            if(root && root.TryGetComponent<FurnitureAccess>(out var settings))
                foreach(var zone in settings.zones)
                    if(zone.role==role) return zone.Point(root.position,root.rotation);
            return fallback;
        }

        void OnValidate()
        {
            for(int i=0;i<zones.Length;i++)
                zones[i].size=Vector2.Max(zones[i].size,Vector2.one*.01f);
            Revision++;
        }

        void OnDrawGizmosSelected()
        {
            var desk=GetComponent<TakeoutCounter>();
            var old=Gizmos.matrix;
            var color=Gizmos.color;
            foreach(var zone in zones)
            {
                bool line=desk && desk.first && zone.role==Role.Main;
                var rotation=line?desk.first.rotation:transform.rotation;
                var p=zone.Point(transform.position,transform.rotation);
                float span=line?Mathf.Max(0,desk.maxGuests-1)*desk.spacing:0;
                Gizmos.matrix=Matrix4x4.TRS(p+Vector3.up*.04f,rotation,Vector3.one);
                Gizmos.color=Color.cyan;
                Gizmos.DrawWireCube(Vector3.back*(span*.5f),new Vector3(zone.size.x,.015f,zone.size.y+span));
                Gizmos.color=Color.yellow;
                for(int i=0;i<(line?desk.maxGuests:1);i++)
                    Gizmos.DrawSphere(Vector3.back*(i==0?0:i*desk.spacing),.055f);
            }
            Gizmos.color=color;
            Gizmos.matrix=old;
        }
    }
}
