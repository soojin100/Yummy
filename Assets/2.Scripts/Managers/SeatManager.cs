using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public sealed class SeatManager : MonoBehaviour
    {
        [SerializeField] List<SeatPoint> _seats = new();

        void Awake()
        {
            if (_seats.Count == 0) _seats.AddRange(Object.FindObjectsByType<SeatPoint>(FindObjectsSortMode.None));
        }

        public bool TryReserveSeat(CustomerController customer, out SeatPoint seat)
        {
            foreach (var candidate in _seats)
            {
                if (candidate != null && candidate.Reserve(customer))
                {
                    seat = candidate;
                    return true;
                }
            }
            seat = null;
            return false;
        }

        public void ReleaseSeat(SeatPoint seat)
        {
            seat?.Release();
        }
    }
}
