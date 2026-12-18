using System.Collections.Generic;
using RainbowBridge;
using UnityEngine;

public sealed class GuardEmployeeManager : BattleGroup<GuardEmployee>
{
    internal const int PartySize = 3;
    [SerializeField] private GuardEmployee[] _prefabs;

    public bool Spawn(EmployeeData[] guards, EmployeeTable table)
    {
        if (guards == null || guards.Length != PartySize ||
            _prefabs.Length < PartySize || _points.Length < PartySize)
            return false;

        var ids = new HashSet<string>();
        var rows = new EmployeeTable.Row[PartySize];
        for (int i = 0; i < PartySize; i++)
        {
            var data = guards[i];
            if (data == null || data.Job != EmployeeJob.Guard ||
                string.IsNullOrWhiteSpace(data.EmployeeUID) || !ids.Add(data.EmployeeUID) ||
                !_prefabs[i] || !_points[i])
                return false;

            rows[i] = table.GetData(data.CharacterID);
            if (rows[i]?.Stats?.IsValid != true)
                return false;
        }

        for (int i = 0; i < PartySize; i++)
        {
            SpawnAt(_prefabs[i], _points[i]).Bind(guards[i], rows[i]);
        }
        return true;
    }

}
