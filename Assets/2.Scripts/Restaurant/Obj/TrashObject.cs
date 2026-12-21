using UnityEngine;

public class TrashObject : MonoBehaviour
{
    private EmployeeController reservedEmployee;

    public bool IsReserved => reservedEmployee != null;

    public bool TryReserve(EmployeeController employee)
    {
        if (reservedEmployee != null || employee == null)
            return false;

        reservedEmployee = employee;
        return true;
    }

    public void ReleaseReservation(EmployeeController employee)
    {
        if (reservedEmployee == employee)
            reservedEmployee = null;
    }

    public void RemoveTrash()
    {
        Destroy(gameObject);
    }
}
