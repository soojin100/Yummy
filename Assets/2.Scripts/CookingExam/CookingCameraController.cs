// 추가: CookingScene 직접 조리 시험 전용 코드 (기존 매장 시스템과 분리).
using UnityEngine;

namespace RainbowBridge.CookingExam
{
    public sealed class CookingCameraController : MonoBehaviour
    {
        public Camera Lens;
        public Transform Points;
        private Vector3 _position;
        private Quaternion _rotation;
        private Rect _rect;
        private bool _ortho;
        private float _size;
        public void Capture()
        {
            _position = Lens.transform.position;
            _rotation = Lens.transform.rotation;
            _rect = Lens.rect;
            _ortho = Lens.orthographic;
            _size = Lens.orthographicSize;
        }
        public void Aim(string point)
        {
            var pose = Points.Find(point);
            Lens.transform.SetPositionAndRotation(pose.position, pose.rotation);
            Lens.orthographic = true;
        }
        public void Layout(Rect viewport)
        {
            Lens.rect = viewport;
            Lens.orthographicSize = Mathf.Max(3.45f, 3.05f / Lens.aspect);
        }
        public void Restore()
        {
            Lens.rect = _rect;
            Lens.transform.SetPositionAndRotation(_position, _rotation);
            Lens.orthographic = _ortho;
            Lens.orthographicSize = _size;
        }
    }
}
