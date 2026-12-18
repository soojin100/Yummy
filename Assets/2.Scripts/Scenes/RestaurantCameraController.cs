using UnityEngine;
using UnityEngine.InputSystem;

namespace RainbowBridge
{
    public sealed class RestaurantCameraController : MonoBehaviour
    {
        [SerializeField] float _moveSpeed = 0.02f;
        [SerializeField] float _zoomSpeed = 0.01f;
        [SerializeField] float _minZoom = 5f;
        [SerializeField] float _maxZoom = 15f;
        [SerializeField] Vector2 _minPosition = new(-15f, -15f);
        [SerializeField] Vector2 _maxPosition = new(15f, 15f);
        Camera _camera;
        Vector2 _lastPointerPosition;

        void Awake()
        {
            _camera = GetComponent<Camera>();
        }

        void Update()
        {
            if (Touchscreen.current != null && Touchscreen.current.touches.Count > 0)
            {
                HandleTouch();
                return;
            }
            HandleMouse();
        }

        void HandleTouch()
        {
            var touch = Touchscreen.current.primaryTouch;
            if (touch.press.wasPressedThisFrame) _lastPointerPosition = touch.position.ReadValue();
            if (touch.press.isPressed) Move(touch.position.ReadValue() - _lastPointerPosition);
            _lastPointerPosition = touch.position.ReadValue();
        }

        void HandleMouse()
        {
            if (Mouse.current == null) return;
            var position = Mouse.current.position.ReadValue();
            if (Mouse.current.leftButton.wasPressedThisFrame) _lastPointerPosition = position;
            if (Mouse.current.leftButton.isPressed) Move(position - _lastPointerPosition);
            _lastPointerPosition = position;
            var scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) Zoom(scroll * 0.01f);
        }

        void Move(Vector2 delta)
        {
            transform.Translate(new Vector3(-delta.x, 0f, -delta.y) * _moveSpeed, Space.Self);
            var position = transform.position;
            position.x = Mathf.Clamp(position.x, _minPosition.x, _maxPosition.x);
            position.z = Mathf.Clamp(position.z, _minPosition.y, _maxPosition.y);
            transform.position = position;
        }

        void Zoom(float amount)
        {
            if (_camera == null) return;
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize - amount * _zoomSpeed, _minZoom, _maxZoom);
        }
    }
}
