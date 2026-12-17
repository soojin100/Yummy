using UnityEngine;

public sealed class EncounterData
{
    public int MapID { get; set; }
    public string EncounterID { get; set; }
    public Vector3 PlayerPosition { get; set; }
    public Quaternion PlayerRotation { get; set; } = Quaternion.identity;
    public EmployeeData[] Guards { get; set; }
    public int[] EnemyIDs { get; set; }
}
