using System;
using RainbowBridge;

public sealed class EmployeeData
{
    public string EmployeeUID { get; }
    public int CharacterID { get; }
    public EmployeeJob Job { get; set; }
    public string Name { get; set; }

    public EmployeeData(string uid, int characterID, EmployeeJob job)
    {
        EmployeeUID = uid;
        CharacterID = characterID;
        Job = job;
    }

    public static EmployeeData[] CreateSampleGuards(int[] ids)
    {
        return Array.ConvertAll(ids, id =>
            new EmployeeData(Guid.NewGuid().ToString("N"), id, EmployeeJob.Guard));
    }
}
