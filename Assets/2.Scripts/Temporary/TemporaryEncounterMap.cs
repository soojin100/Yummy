using System;
using System.Collections.Generic;
using UnityEngine;

// 기존 맵에 붙이는 임시 플레이어와 조우 지점. 전투 중에는 MapRoot와 함께 정지한다.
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

        var player = Spawn(_playerPrefab, _playerSpawn, _playerSpeed);
        player.AddComponent<TemporaryKeyboardInput>();
        _player = player.transform;
        _investigation.SetPlayer(_player);
        foreach (var patrol in _patrols)
        {
            var enemy = Spawn(_enemyPrefab, patrol.Spawn, _enemySpeed);
            enemy.name = patrol.ID.Trim();
            enemy.AddComponent<TemporaryRoamer>().Configure(
                _investigation, enemy.name, patrol.EnemyIDs, patrol.Radius);
        }
    }

    private GameObject Spawn(GameObject prefab, Transform point, float speed)
    {
        var unit = Instantiate(prefab, point.position, point.rotation, transform);
        unit.AddComponent<TemporaryMover>().SetSpeed(speed);
        return unit;
    }

    private void LateUpdate()
    {
        if (!_followPlayer || !_camera || !_player) return;
        _camera.transform.position = _player.position + _cameraOffset;
        _camera.transform.LookAt(_player.position);
    }
}
