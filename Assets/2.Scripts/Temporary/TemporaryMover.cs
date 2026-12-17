using UnityEngine;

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

    private void FixedUpdate()
    {
        _body.linearVelocity = new Vector3(_input.x, 0, _input.y) * _speed;
    }

    private void OnDisable() => _input = Vector2.zero;
}
