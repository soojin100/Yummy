using UnityEngine;

public class EmployeeBase : MonoBehaviour
{
    public EmployeeData Data { get; private set; }

    protected void Initialize(EmployeeData data)
    {
        Data = data;
    }
}
