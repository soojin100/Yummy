using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class ExplorationManager : MonoBehaviour
{
    [SerializeField] private InvestigationManager _investigation;
    [SerializeField] private BattleManager _battle;
    [SerializeField] private GameObject[] _battleObjects;
#if UNITY_EDITOR
    [SerializeField] private bool _battleOnly;
#endif
    private readonly HashSet<(int, string)> _defeated = new();
    private EncounterData _pending;

    public BattleResult LastResult { get; private set; }
    public event Action<BattleResult> BattleEnded;

    private void Awake()
    {
        if (!_investigation || !_battle || _battleObjects == null || _battleObjects.Length == 0)
        {
            Debug.LogError("ExplorationManager의 탐사 및 전투 참조를 확인하세요.", this);
            enabled = false;
            return;
        }
#if UNITY_EDITOR
        if (_battleOnly)
        {
            _investigation.Suspend();
            return;
        }
#endif
        SetBattleActive(false);
    }

    private void SetBattleActive(bool active)
    {
        foreach (var obj in _battleObjects)
            obj.SetActive(active);
        _battle.gameObject.SetActive(active);
    }

    public bool IsDefeated(int mapID, string id) => _defeated.Contains((mapID, id));

    public bool TryEncounter(EncounterData data)
    {
        if (!isActiveAndEnabled || _pending != null || data == null ||
            string.IsNullOrWhiteSpace(data.EncounterID) || IsDefeated(data.MapID, data.EncounterID) ||
            !_investigation.CanSuspend(this))
            return false;

        _pending = data;
        _investigation.Suspend();
        SetBattleActive(true);
        if (_battle.Begin(data, HandleResult))
            return true;

        ReturnToMap(false);
        return false;
    }

    private void HandleResult(BattleResult result)
    {
        LastResult = result;
        // 추가: 패배해도 결과 확인 후 탐사로 복귀한다. 승리한 적만 제거한다.
        bool victory = result.Outcome == BattleResultType.Victory;
        if (victory) _defeated.Add((_pending.MapID, _pending.EncounterID));
        ReturnToMap(victory);
        BattleEnded?.Invoke(result);
    }

    private void ReturnToMap(bool victory)
    {
        _battle.ResetEncounter();
        SetBattleActive(false);
        _investigation.Resume(_pending, victory);
        _pending = null;
    }
}
