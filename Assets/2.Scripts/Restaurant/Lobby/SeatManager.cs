
using UnityEngine;
using System.Collections.Generic;

public class SeatManager : MonoBehaviour
{
    [SerializeField]
    private List<SeatPoint> seats = new List<SeatPoint>();

    // 사용 가능한 좌석 검색
    public bool TryReserveSeat(
        CustomerController customer,
        out SeatPoint selectedSeat)
    {
        selectedSeat = null;

        foreach (SeatPoint seat in seats)
        {
            if (seat == null || seat.IsOccupied)
                continue;

            if (seat.Reserve(customer))
            {
                selectedSeat = seat;
                return true;
            }
        }

        return false;
    }

    // 좌석 반환
    public void ReleaseSeat(SeatPoint seat)
    {
        if (seat == null)
            return;

        seat.Release();
    }
}
