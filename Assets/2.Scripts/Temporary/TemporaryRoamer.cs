using UnityEngine;
using UnityEngine.AI;

// 추가: 이동은 에이전트가 담당하고 Rigidbody는 플레이어와의 충돌을 전달한다.
[RequireComponent(typeof(Rigidbody), typeof(NavMeshAgent))]
public sealed class TemporaryRoamer : MonoBehaviour
{
    [SerializeField] private InvestigationManager _investigation;
    [SerializeField] private string _encounterID;
    [SerializeField] private int[] _enemyIDs = { 1, 1, 1, 1, 2 };
    [SerializeField] private float _radius = 3f;
    [SerializeField] private float _changeInterval = 2f;
    private NavMeshAgent _agent;
    private NavMeshPath _path;
    private Vector3 _origin;
    private float _nextChange;

    // 추가: 순찰 중심은 추적 중에도 최초 생성 위치로 유지한다.
    private enum State { Patrol, Chase, Return }
    private State _state;
    private Transform _player;
    private float _detectionRadius;
    private float _patrolSpeed;
    private float _chaseSpeed;

    public void Configure(InvestigationManager investigation, string id, int[] enemies, float radius, float speed,
        Transform player, float detectionRadius, float chaseSpeed)
    {
        _investigation = investigation;
        _encounterID = id;
        _enemyIDs = enemies;
        _radius = radius;
        _player = player;
        _detectionRadius = detectionRadius;
        _patrolSpeed = speed;
        _chaseSpeed = chaseSpeed;
        _agent.speed = speed;
    }

    private void Awake()
    {
        var body = GetComponent<Rigidbody>();
        body.useGravity = false;
        body.isKinematic = true;
        _agent = GetComponent<NavMeshAgent>();
        _agent.updateRotation = false;
        _agent.stoppingDistance = 0.05f;
        _origin = transform.position;
        _path = new NavMeshPath();
    }

    // 추가: 전투 복귀 후 다시 경로를 찾고, 도달 가능한 목적지만 채택한다.
    private void OnEnable() => _nextChange = 0f;

    private void Update()
    {
        if (!_agent.isOnNavMesh)
        {
            if (Time.time < _nextChange) return;
            _nextChange = Time.time + 0.5f;
            if (NavMesh.SamplePosition(transform.position, out var nearby, 1f, _agent.areaMask))
                _agent.Warp(nearby.position);
            return;
        }

        // 추가: 순찰 대기 중에도 매 프레임 감지하고 추적 경로만 주기적으로 갱신한다.
        if (_state != State.Return && _player && InRange(_player.position, _detectionRadius))
        {
            if (_state != State.Chase)
            {
                _state = State.Chase;
                _agent.speed = _chaseSpeed;
                _nextChange = 0f;
            }
            if (Time.time < _nextChange) return;
            _nextChange = Time.time + 0.2f;
            if (TryMoveTo(_player.position)) return;
        }

        // 추가: 추적 종료 시 원점에 도착한 뒤 다시 감지와 순찰을 시작한다.
        if (_state == State.Chase)
        {
            _state = State.Return;
            _agent.speed = _patrolSpeed;
            _agent.ResetPath();
            _nextChange = 0f;
        }
        if (_state == State.Return)
        {
            if (!InRange(_origin, 0.2f))
            {
                if (Time.time >= _nextChange && (!_agent.hasPath || _agent.isPathStale ||
                    _agent.pathStatus != NavMeshPathStatus.PathComplete))
                {
                    _nextChange = Time.time + 0.5f;
                    TryMoveTo(_origin);
                }
                return;
            }
            _state = State.Patrol;
            _nextChange = 0f;
        }

        if (_radius <= 0 || Time.time < _nextChange) return;
        if (_agent.pathPending || (_agent.hasPath && !_agent.isPathStale &&
            _agent.pathStatus == NavMeshPathStatus.PathComplete &&
            _agent.remainingDistance > _agent.stoppingDistance)) return;

        _nextChange = Time.time + _changeInterval;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            var offset = Random.insideUnitCircle * _radius;
            var candidate = _origin + new Vector3(offset.x, 0, offset.y);
            if (!NavMesh.SamplePosition(candidate, out var hit, 0.5f, _agent.areaMask)) continue;
            if ((hit.position - _origin).sqrMagnitude > _radius * _radius ||
                (hit.position - transform.position).sqrMagnitude < 0.04f) continue;
            if (TryMoveTo(hit.position)) break;
        }
    }

    // 추가: 높이 차이를 제외한 거리로 감지하고 완전한 경로만 사용한다.
    private bool InRange(Vector3 target, float radius)
    {
        var delta = target - transform.position;
        delta.y = 0f;
        return radius > 0f && delta.sqrMagnitude <= radius * radius;
    }

    private bool TryMoveTo(Vector3 destination) =>
        _agent.CalculatePath(destination, _path) &&
        _path.status == NavMeshPathStatus.PathComplete && _agent.SetPath(_path);

    private void OnCollisionEnter(Collision collision)
    {
        if (_investigation && _investigation.IsPlayer(collision.rigidbody))
            _investigation.Encounter(gameObject, _encounterID, _enemyIDs);
    }
}
