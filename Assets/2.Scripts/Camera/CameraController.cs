
using UnityEngine;

public class CameraController : MonoBehaviour
{
    [Header("Camera Settings")]
    [SerializeField] private float moveSpeed = 0.02f;
    [SerializeField] private float zoomSpeed = 0.01f;

    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 15f;

    [Header("Movement Limits")]
    [SerializeField]
    private Vector2 minPosition =
        new Vector2(-15f, -15f);

    [SerializeField]
    private Vector2 maxPosition =
        new Vector2(15f, 15f);

    private Camera cam;
    private Vector2 lastTouchPosition;

    private void Awake()
    {
        cam = GetComponent<Camera>();

        if (cam == null)
            cam = Camera.main;
    }

    private void Update()
    {
        if (Input.touchCount == 2)
        {
            HandlePinchZoom();
        }
        else if (Input.touchCount == 1)
        {
            HandleTouchMove();
        }

        HandleMouseInput();
    }

    private void HandleTouchMove()
    {
        Touch touch = Input.GetTouch(0);

        if (touch.phase == TouchPhase.Began)
        {
            lastTouchPosition = touch.position;
        }
        else if (touch.phase == TouchPhase.Moved)
        {
            Vector2 delta =
                touch.position - lastTouchPosition;

            MoveCamera(delta);

            lastTouchPosition = touch.position;
        }
    }

    private void HandlePinchZoom()
    {
        Touch touch0 = Input.GetTouch(0);
        Touch touch1 = Input.GetTouch(1);

        Vector2 previous0 =
            touch0.position - touch0.deltaPosition;

        Vector2 previous1 =
            touch1.position - touch1.deltaPosition;

        float previousDistance =
            Vector2.Distance(previous0, previous1);

        float currentDistance =
            Vector2.Distance(
                touch0.position,
                touch1.position
            );

        float difference =
            currentDistance - previousDistance;

        ZoomCamera(difference);
    }

    private void HandleMouseInput()
    {
        if (Input.touchCount > 0)
            return;

        if (Input.GetMouseButtonDown(0))
        {
            lastTouchPosition = Input.mousePosition;
        }

        if (Input.GetMouseButton(0))
        {
            Vector2 current =
                Input.mousePosition;

            Vector2 delta =
                current - lastTouchPosition;

            MoveCamera(delta);

            lastTouchPosition = current;
        }

        float scroll = Input.mouseScrollDelta.y;

        if (scroll != 0)
            ZoomCamera(scroll * 100f);
    }

    private void MoveCamera(Vector2 delta)
    {
        Vector3 movement =
            new Vector3(-delta.x, 0, -delta.y)
            * moveSpeed;

        transform.Translate(
            movement,
            Space.Self
        );

        Vector3 position = transform.position;

        position.x = Mathf.Clamp(
            position.x,
            minPosition.x,
            maxPosition.x
        );

        position.z = Mathf.Clamp(
            position.z,
            minPosition.y,
            maxPosition.y
        );

        transform.position = position;
    }

    private void ZoomCamera(float amount)
    {
        if (cam == null)
            return;

        cam.orthographicSize -=
            amount * zoomSpeed;

        cam.orthographicSize = Mathf.Clamp(
            cam.orthographicSize,
            minZoom,
            maxZoom
        );
    }
}
