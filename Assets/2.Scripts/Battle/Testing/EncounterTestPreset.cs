#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Yummy/Battle/Encounter Test Preset", fileName = "EncounterTest")]
public sealed class EncounterTestPreset : ScriptableObject
{
    [Serializable]
    private sealed class GuardSlot
    {
        [Tooltip("EmployeeTable의 CharacterID. 같은 동물도 여러 번 배치할 수 있습니다.")]
        [SerializeField] private int _characterID;
        [Tooltip("비우면 프리셋의 조우 ID와 슬롯 번호로 생성합니다.")]
        [SerializeField] private string _employeeUID;
        [Tooltip("비우면 EmployeeTable의 이름을 사용합니다.")]
        [SerializeField] private string _name;

        public GuardSlot(int characterID) => _characterID = characterID;

        public EmployeeData Create(string encounterID, int slot)
        {
            string uid = string.IsNullOrWhiteSpace(_employeeUID)
                ? $"test-{encounterID}-{slot}" : _employeeUID.Trim();
            return new EmployeeData(uid, _characterID, EmployeeJob.Guard)
            {
                Name = _name?.Trim()
            };
        }
    }

    [Header("Encounter")]
    [SerializeField] private int _mapID = 1;
    [SerializeField] private string _encounterID = "Editor_01";
    [SerializeField] private Vector3 _playerPosition;
    [SerializeField] private Vector3 _playerEulerAngles;

    [Header("Party")]
    [Tooltip("아군 SpawnPoint 순서로 경비 직원 3명을 지정합니다.")]
    [SerializeField] private GuardSlot[] _guards = { new(1), new(2), new(3) };
    [Tooltip("EnemyTable의 EnemyID를 한 마리당 하나씩 입력합니다. 중복 가능합니다.")]
    [SerializeField] private int[] _enemyIDs = { 1, 1, 1, 1, 2 };

    public bool TryCreate(out EncounterData encounter, out string error)
    {
        encounter = null;
        if (string.IsNullOrWhiteSpace(_encounterID))
        {
            error = "Encounter ID를 입력하세요.";
            return false;
        }
        if (_guards == null || _guards.Length != GuardEmployeeManager.PartySize)
        {
            error = $"Guards에 경비 직원 {GuardEmployeeManager.PartySize}명을 지정하세요.";
            return false;
        }
        if (_enemyIDs == null || _enemyIDs.Length == 0)
        {
            error = "Enemy IDs에 적군을 한 마리 이상 지정하세요.";
            return false;
        }

        string id = _encounterID.Trim();
        var guards = new EmployeeData[_guards.Length];
        var uids = new HashSet<string>();
        for (int i = 0; i < guards.Length; i++)
        {
            if (_guards[i] == null)
            {
                error = $"Guards[{i}] 설정이 비어 있습니다.";
                return false;
            }
            guards[i] = _guards[i].Create(id, i + 1);
            if (!uids.Add(guards[i].EmployeeUID))
            {
                error = $"Guards[{i}] 직원 UID가 중복됩니다. {guards[i].EmployeeUID}";
                return false;
            }
        }

        // 실행 중 바뀐 데이터가 다음 전투의 원본에 남지 않도록 매번 생성한다.
        encounter = new EncounterData
        {
            MapID = _mapID,
            EncounterID = id,
            PlayerPosition = _playerPosition,
            PlayerRotation = Quaternion.Euler(_playerEulerAngles),
            Guards = guards,
            EnemyIDs = (int[])_enemyIDs.Clone()
        };
        error = null;
        return true;
    }

    [ContextMenu("Validate Encounter")]
    private void ValidateEncounter()
    {
        if (!TryCreate(out var data, out string error))
        {
            Debug.LogError(error, this);
            return;
        }

        // 공용 TableManager의 등록 상태를 변경하지 않는다.
        var employees = new EmployeeTable();
        var enemies = new EnemyTable();
        if (!employees.Load() || !enemies.Load()) return;
        for (int i = 0; i < data.Guards.Length; i++)
        {
            int id = data.Guards[i].CharacterID;
            if (employees.GetData(id)?.Stats?.IsValid == true) continue;
            Debug.LogError($"Guards[{i}] CharacterID {id}의 테이블 행과 스탯을 확인하세요.", this);
            return;
        }
        for (int i = 0; i < data.EnemyIDs.Length; i++)
        {
            int id = data.EnemyIDs[i];
            if (enemies.GetData(id)?.Stats?.IsValid == true) continue;
            Debug.LogError($"Enemy IDs[{i}] EnemyID {id}의 테이블 행과 스탯을 확인하세요.", this);
            return;
        }
        Debug.Log($"[{data.EncounterID}] 데이터 확인 완료. 아군 {data.Guards.Length}명, 적군 {data.EnemyIDs.Length}마리. 씬 배치 지점 수는 별도로 확인하세요.", this);
    }
}
#endif
