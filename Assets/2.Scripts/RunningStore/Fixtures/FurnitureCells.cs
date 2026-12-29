using UnityEngine;
namespace Oisiku.Boxes
{
    // 격자 단위로 예약한 바닥 면적. 모델의 실제 콜라이더와 구분한다.
    public sealed class FurnitureCells : MonoBehaviour
    {
        public Bounds area;
        public static Vector3 RoundedSize(Vector3 size,float unit)
        {
            return new Vector3(Mathf.Ceil(size.x/unit)*unit,size.y,Mathf.Ceil(size.z/unit)*unit);
        }
        public static Vector3 Align(Vector3 p,Vector3 size,Quaternion rotation,float unit)
        {
            var span=rotation*RoundedSize(size,unit);
            float dx=Mathf.Abs(span.x)*.5f,dz=Mathf.Abs(span.z)*.5f;
            return new Vector3(Mathf.Round((p.x-dx)/unit)*unit+dx,0,Mathf.Round((p.z-dz)/unit)*unit+dz);
        }
    }
}
