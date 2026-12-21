using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(Rigidbody))]
public sealed class TemporaryMover : MonoBehaviour
{
    [SerializeField] private float _speed = 4f;
    private Rigidbody _body;
    private Vector2 _input;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        _body.useGravity = false;
        _body.isKinematic = false;
        _body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
    }

    public void SetInput(Vector2 input) => _input = Vector2.ClampMagnitude(input, 1f);

    public void SetSpeed(float speed) => _speed = Mathf.Max(0, speed);

    // 추가: 직접 입력한 한 물리 프레임의 이동만 검사하고 벽을 따라 미끄러지게 한다.
    private void FixedUpdate()
    {
        var position = _body.position;
        if (!NavMesh.SamplePosition(position, out var start, 0.5f, NavMesh.AllAreas))
        {
            _body.linearVelocity = Vector3.zero;
            return;
        }

        var step = new Vector3(_input.x, 0, _input.y) * (_speed * Time.fixedDeltaTime);
        var target = start.position + step;
        if (NavMesh.Raycast(start.position, target, out var edge, NavMesh.AllAreas))
        {
            var slide = Vector3.ProjectOnPlane(target - edge.position, edge.normal);
            target = edge.position + slide;
            if (NavMesh.Raycast(start.position, target, out var limit, NavMesh.AllAreas))
                target = limit.position;
        }
        target.y = position.y;
        _body.linearVelocity = (target - position) / Time.fixedDeltaTime;
    }

    private void OnDisable() => _input = Vector2.zero;
}
