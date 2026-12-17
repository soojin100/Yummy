using UnityEngine;

[RequireComponent(typeof(TemporaryMover))]
public sealed class TemporaryRoamer : MonoBehaviour
{
    [SerializeField] private InvestigationManager _investigation;
    [SerializeField] private string _encounterID;
    [SerializeField] private int[] _enemyIDs = { 1, 1, 1, 1, 2 };
    [SerializeField] private float _radius = 3f;
    [SerializeField] private float _changeInterval = 2f;
    private TemporaryMover _mover;
    private Vector2 _origin;
    private Vector2 _destination;
    private float _nextChange;

    private Vector2 Position => new Vector2(transform.position.x, transform.position.z);

    public void Configure(InvestigationManager investigation, string id, int[] enemies, float radius)
    {
        _investigation = investigation;
        _encounterID = id;
        _enemyIDs = enemies;
        _radius = radius;
    }

    private void Awake()
    {
        _mover = GetComponent<TemporaryMover>();
        _origin = Position;
    }

    private void Update()
    {
        if (Time.time >= _nextChange)
        {
            _destination = _origin + Random.insideUnitCircle * _radius;
            _nextChange = Time.time + _changeInterval;
        }
        _mover.SetInput(_destination - Position);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_investigation && _investigation.IsPlayer(collision.rigidbody))
            _investigation.Encounter(gameObject, _encounterID, _enemyIDs);
    }
}
