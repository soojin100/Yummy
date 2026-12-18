
using UnityEngine;

public class SeatPoint : MonoBehaviour
{
    public bool IsOccupied { get; private set; }

    private CustomerController currentCustomer;

    // ÁÂ¼® »ç¿ë
    public bool Reserve(CustomerController customer)
    {
        if (IsOccupied)
            return false;

        IsOccupied = true;
        currentCustomer = customer;

        return true;
    }

    // ÁÂ¼® ¹ÝÈ¯
    public void Release()
    {
        IsOccupied = false;
        currentCustomer = null;
    }
}
