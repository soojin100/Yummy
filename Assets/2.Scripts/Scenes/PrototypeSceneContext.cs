using UnityEngine;

namespace RainbowBridge
{
    public sealed class PrototypeSceneContext : MonoBehaviour
    {
        [SerializeField] Transform _worldRoot;
        [SerializeField] Transform _contentRoot;
        [SerializeField] Canvas _uiCanvas;

        public Transform WorldRoot => _worldRoot;
        public Transform ContentRoot => _contentRoot;
        public Canvas UiCanvas => _uiCanvas;

        public void Configure(Transform worldRoot, Transform contentRoot, Canvas uiCanvas)
        {
            _worldRoot = worldRoot;
            _contentRoot = contentRoot;
            _uiCanvas = uiCanvas;
        }
    }
}
