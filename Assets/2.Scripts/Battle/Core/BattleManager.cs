using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(GuardEmployeeManager), typeof(EnemyManager), typeof(BattleUIManager))]
public sealed class BattleManager : MonoBehaviour
{
#if UNITY_EDITOR
    [Tooltip("에디터에서 전투 씬만 열고 실행할 때 테스트 데이터를 사용합니다.")]
    [SerializeField] private bool _editorTestMode = true;
    [Tooltip("직접 실행 시 이 프리셋을 우선 사용합니다. 비우면 아래 ID 배열을 사용합니다.")]
    [SerializeField] private EncounterTestPreset _testPreset;
    [Header("Fallback IDs (No Preset)")]
    [SerializeField] private int[] _guardIDs = { 1, 2, 3 };
    [SerializeField] private int[] _enemyIDs = { 1, 1, 1, 1, 2 };
#endif
    private bool _started;
    private EncounterData _encounter;
    private Action<BattleResult> _onComplete;
    private BattleActionController _actions;
    private BattleConfigTable.Row _config;

    public BattleTurnController Turns { get; private set; } = new();
    public GuardEmployeeManager Allies { get; private set; }
    public EnemyManager Enemies { get; private set; }
    public BattleResult Result { get; private set; }
    public bool CanAttack => Turns.Phase == BattlePhase.Allies &&
        Turns.CanAct(Allies.Selected) && Enemies.Selected && Enemies.Selected.Stats.Alive;

    private void Start()
    {
        if (_started)
            return;

#if UNITY_EDITOR
        int sceneCount = UnityEngine.SceneManagement.SceneManager.sceneCount;
        if (sceneCount != 1)
        {
            Debug.LogError($"씬 {sceneCount}개가 열려 있고 탐사에서 EncounterData를 전달받지 못했습니다. 독립 테스트는 BattleScene만 열고 실행하세요.", this);
            return;
        }
        if (!_editorTestMode)
        {
            Debug.LogError("EncounterData가 없고 Editor Test Mode가 꺼져 있습니다. 독립 테스트는 BattleManager에서 Editor Test Mode를 켜세요.", this);
            return;
        }
        if (_testPreset)
        {
            if (_testPreset.TryCreate(out var encounter, out string error))
                Begin(encounter, null);
            else
                Debug.LogError($"[{_testPreset.name}] {error}", _testPreset);
            return;
        }
        Begin(new EncounterData
        {
            EncounterID = "Editor",
            Guards = EmployeeData.CreateSampleGuards(_guardIDs),
            EnemyIDs = (int[])_enemyIDs.Clone()
        }, null);
#else
        Debug.LogError("EncounterData가 없어 전투를 시작하지 않았습니다.", this);
#endif
    }

    public bool Begin(EncounterData encounter, Action<BattleResult> onComplete)
    {
        if (_started || encounter == null)
            return false;

        _started = true;
        _encounter = encounter;
        _onComplete = onComplete;
        Allies = GetComponent<GuardEmployeeManager>();
        Enemies = GetComponent<EnemyManager>();

        var tables = TableManager.Instance;
        if (!tables.EnsureTable<EmployeeTable>() || !tables.EnsureTable<EnemyTable>() ||
            !tables.EnsureTable<BattleConfigTable>())
            return false;

        _config = tables.GetTable<BattleConfigTable>().GetData(1);
        if (_config == null || _config.MinimumDamage < 1 || _config.EnemyAttackInterval < 0 ||
            !Allies.Spawn(encounter.Guards, tables.GetTable<EmployeeTable>()) ||
            !Enemies.Spawn(encounter.EnemyIDs, tables.GetTable<EnemyTable>()))
        {
            Debug.LogError("전투 설정, 참가자 ID, 스탯, 프리팹 및 배치 지점을 확인하세요.");
            return false;
        }

        _actions = new BattleActionController(_config.MinimumDamage);
        Turns.BeginAllies();
        return true;
    }

    public void SelectGuard(GuardEmployee guard)
    {
        if (Turns.CanAct(guard))
            Allies.Select(guard);
    }

    public void SelectEnemy(EnemyBase enemy)
    {
        if (Turns.Phase == BattlePhase.Allies)
            Enemies.Select(enemy);
    }

    public void Attack()
    {
        if (!CanAttack)
            return;

        var guard = Allies.Selected;
        var enemy = Enemies.Selected;
        if (!_actions.Attack(guard.Stats, enemy.Stats))
            return;

        Allies.Select(null);
        Enemies.RemoveIfDefeated(enemy);

        if (!Enemies.HasSurvivor)
        {
            Finish(BattleResultType.Victory);
            return;
        }

        Turns.CompleteAction(guard, Allies.Members);
        if (Turns.Phase == BattlePhase.Enemies)
            StartCoroutine(EnemyTurn());
    }

    private IEnumerator EnemyTurn()
    {
        foreach (var enemy in Enemies.Members)
        {
            if (!enemy.Stats.Alive)
                continue;

            yield return new WaitForSeconds(_config.EnemyAttackInterval);
            var guard = Allies.RandomSurvivor();
            _actions.Attack(enemy.Stats, guard.Stats);
            Allies.RemoveIfDefeated(guard);

            if (!Allies.HasSurvivor)
            {
                Finish(BattleResultType.Defeat);
                yield break;
            }
        }
        Turns.BeginAllies();
    }

    private void Finish(BattleResultType outcome)
    {
        Result = new BattleResult(_encounter, outcome);
        Turns.Finish();
    }

    public void ResetEncounter()
    {
        StopAllCoroutines();
        GetComponent<BattleUIManager>().ResetEncounter();
        Allies.ClearMembers();
        Enemies.ClearMembers();
        Turns = new BattleTurnController();
        _encounter = null;
        _onComplete = null;
        Result = null;
        _started = false;
    }

    public void Confirm()
    {
        if (Turns.Phase != BattlePhase.Result)
            return;

        Turns.Close();
        _onComplete?.Invoke(Result);
    }
}
