using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public sealed class TemporaryEncounterMap : MonoBehaviour
{
    [Serializable]
    private sealed class Patrol
    {
        public string ID;
        public Transform Spawn;
        [Min(0)] public float Radius = 2f;
        public int[] EnemyIDs = { 1, 1, 1, 1, 2 };
    }

    [SerializeField] private InvestigationManager _investigation;
    [SerializeField] private Transform _playerSpawn;
    [SerializeField] private GameObject _playerPrefab;
    [SerializeField] private GameObject _enemyPrefab;
    [SerializeField] private Patrol[] _patrols;
    [SerializeField, Min(0)] private float _playerSpeed = 4f;
    [SerializeField, Min(0)] private float _enemySpeed = 1.2f;
    // 추가: 적 중심의 감지 반경과 추적 중 이동 속도.
    [SerializeField, Min(0)] private float _detectionRadius = 3f;
    [SerializeField, Min(0)] private float _chaseSpeed = 3f;
    [SerializeField] private bool _followPlayer = true;
    [SerializeField] private Vector3 _cameraOffset = new Vector3(0, 10, -7);
    private Camera _camera;
    private Transform _player;

    private void Start()
    {
        if (!_investigation || !_playerSpawn || !_playerPrefab || !_enemyPrefab ||
            _patrols == null || _patrols.Length == 0)
        {
            Debug.LogError("탐사 매니저, 프리팹, 플레이어 및 적군 시작 지점을 확인하세요.", this);
            enabled = false;
            return;
        }

        var ids = new HashSet<string>();
        foreach (var patrol in _patrols)
        {
            if (patrol == null || !patrol.Spawn || string.IsNullOrWhiteSpace(patrol.ID) ||
                !ids.Add(patrol.ID.Trim()) || patrol.EnemyIDs == null || patrol.EnemyIDs.Length == 0)
            {
                Debug.LogError("Patrols에 고유한 ID, Spawn 및 Enemy IDs를 지정하세요.", this);
                enabled = false;
                return;
            }
        }

        _camera = GetComponentInChildren<Camera>();
        if (!_camera && Camera.main)
        {
            Debug.LogWarning("탐사 카메라를 MapRoot 아래에 배치하세요. 전투 중 외부 카메라는 계속 활성화됩니다.", this);
        }
        else if (!_camera && _followPlayer)
        {
            var view = new GameObject("ExplorationCamera");
            view.transform.SetParent(transform, false);
            view.tag = "MainCamera";
            _camera = view.AddComponent<Camera>();
            view.AddComponent<AudioListener>();
        }

        // 추가: 유닛 콜라이더가 포함되지 않도록 생성 전에 탐사 지형만 굽는다.
        if (!BuildNavigation()) return;
        var player = Instantiate(_playerPrefab, _playerSpawn.position, _playerSpawn.rotation, transform);
        player.AddComponent<TemporaryMover>().SetSpeed(_playerSpeed);
        player.AddComponent<TemporaryKeyboardInput>();
        _player = player.transform;
        _investigation.SetPlayer(_player);
        foreach (var patrol in _patrols)
        {
            var enemy = Instantiate(_enemyPrefab, patrol.Spawn.position, patrol.Spawn.rotation, transform);
            enemy.name = patrol.ID.Trim();
            enemy.AddComponent<TemporaryRoamer>().Configure(
                _investigation, enemy.name, patrol.EnemyIDs, patrol.Radius, _enemySpeed,
                _player, _detectionRadius, _chaseSpeed);
        }
    }

    // 추가: 현재 맵의 바닥은 MeshCollider, 벽과 기둥은 BoxCollider다.
    private bool BuildNavigation()
    {
        int blocked = NavMesh.GetAreaFromName("Not Walkable");
        foreach (var box in GetComponentsInChildren<BoxCollider>())
        {
            if (box.isTrigger || box.TryGetComponent<NavMeshModifier>(out _)) continue;
            var modifier = box.gameObject.AddComponent<NavMeshModifier>();
            modifier.overrideArea = true;
            modifier.area = blocked;
        }

        var surface = gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        if (surface.navMeshData && NavMesh.SamplePosition(_playerSpawn.position, out _, 0.5f, NavMesh.AllAreas))
            return true;

        Debug.LogError("탐사 시작 지점에 이동 가능한 NavMesh가 없습니다.", this);
        return false;
    }

    private void LateUpdate()
    {
        if (!_followPlayer || !_camera || !_player) return;
        _camera.transform.position = _player.position + _cameraOffset;
        _camera.transform.LookAt(_player.position);
    }
}
