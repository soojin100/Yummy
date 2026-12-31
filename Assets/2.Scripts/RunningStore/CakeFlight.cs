using UnityEngine;

namespace Oisiku.Boxes
{
    // 도착 칸의 모델을 직접 움직여 연속 적재 중에도 한 조각만 보이게 한다.
    public sealed class CakeFlight : MonoBehaviour
    {
        const float Duration = .26f;
        Vector3 origin, home, homeScale, startScale;
        Quaternion rotation, homeRotation;
        float elapsed;

        internal static void Stop(Renderer piece)
        {
            if (piece.TryGetComponent<CakeFlight>(out var flight)) flight.enabled = false;
        }

        internal static void Launch(Renderer target, Transform source)
        {
            if (!target.TryGetComponent<CakeFlight>(out var flight))
                flight = target.gameObject.AddComponent<CakeFlight>();
            else flight.enabled = false;
            var t = target.transform;
            flight.home = t.localPosition;
            flight.homeRotation = t.localRotation;
            flight.homeScale = t.localScale;
            flight.origin = source.position;
            flight.rotation = source.rotation;
            var scale = t.parent.lossyScale;
            var size = source.lossyScale;
            flight.startScale = new Vector3(size.x/scale.x, size.y/scale.y, size.z/scale.z);
            flight.elapsed = 0;
            flight.enabled = true;
            flight.Pose(0);
        }

        void LateUpdate()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration) enabled = false;
            else Pose(elapsed / Duration);
        }

        void Pose(float t)
        {
            var parent = transform.parent;
            var position = Vector3.Lerp(origin, parent.TransformPoint(home), t);
            position.y += .22f * 4 * t * (1-t);
            transform.SetPositionAndRotation(position, Quaternion.Slerp(rotation, parent.rotation * homeRotation, t));
            transform.localScale = Vector3.Lerp(startScale, homeScale, t);
        }

        void OnDisable()
        {
            transform.SetLocalPositionAndRotation(home, homeRotation);
            transform.localScale = homeScale;
        }
    }
}
