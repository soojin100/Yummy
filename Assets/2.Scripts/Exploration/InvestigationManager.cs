using UnityEngine;

public sealed class InvestigationManager : MonoBehaviour
{
    [SerializeField] private ExplorationManager _exploration;
    [SerializeField] private GameObject _mapRoot;
    [SerializeField] private Transform _player;
    [SerializeField] private int _mapID = 1;
    [SerializeField] private int[] _sampleGuardIDs = { 1, 2, 3 };
    private EmployeeData[] _guards;
    private GameObject _contact;
    // 추가: 복귀 시 겹쳐 있던 적과 즉시 재전투하는 것을 방지한다.
    private GameObject _recentOpponent;
    private float _retryAt;

    private void Awake() => _guards = EmployeeData.CreateSampleGuards(_sampleGuardIDs);

    public void SetPlayer(Transform player) => _player = player;

    public bool IsPlayer(Rigidbody body) => body && body.transform == _player;

    public void Encounter(GameObject contact, string id, int[] enemies)
    {
        if (!_mapRoot || !_mapRoot.activeInHierarchy || !contact || !_player || !_exploration ||
            _contact || (contact == _recentOpponent && Time.time < _retryAt) || enemies == null || enemies.Length == 0)
            return;

        if (_exploration.IsDefeated(_mapID, id))
        {
            contact.SetActive(false);
            return;
        }

        var data = new EncounterData
        {
            MapID = _mapID,
            EncounterID = id,
            PlayerPosition = _player.position,
            PlayerRotation = _player.rotation,
            Guards = _guards,
            EnemyIDs = (int[])enemies.Clone()
        };
        if (_exploration.TryEncounter(data))
            _contact = contact;
    }

    public bool CanSuspend(ExplorationManager owner)
    {
        return _mapRoot && _player && _exploration == owner &&
            !owner.transform.IsChildOf(_mapRoot.transform) &&
            _player.IsChildOf(_mapRoot.transform);
    }

    public void Suspend() => _mapRoot.SetActive(false);

    public void Resume(EncounterData data, bool victory)
    {
        if (victory && _contact)
            _contact.SetActive(false);

        _recentOpponent = victory ? null : _contact;
        _retryAt = Time.time + 1f;
        _contact = null;
        _player.SetPositionAndRotation(data.PlayerPosition, data.PlayerRotation);
        _mapRoot.SetActive(true);
    }
}
