using UnityEngine;

namespace RainbowBridge
{
    public sealed class SeatPoint : MonoBehaviour
    {
        public bool IsOccupied { get; private set; }
        public CustomerController CurrentCustomer { get; private set; }

        public bool Reserve(CustomerController customer)
        {
            if (IsOccupied) return false;
            IsOccupied = true;
            CurrentCustomer = customer;
            return true;
        }

        public void Release()
        {
            IsOccupied = false;
            CurrentCustomer = null;
        }
    }
}
