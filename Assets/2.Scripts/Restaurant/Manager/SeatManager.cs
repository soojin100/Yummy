
using UnityEngine;
using System.Collections.Generic;

public class SeatManager : MonoBehaviour
{
    [Header("좌석")]
    [SerializeField] private List<SeatPoint> seats = new List<SeatPoint>();

    [Header("입구 대기 위치")]
    [SerializeField] private List<Transform> waitingPoints = new List<Transform>();

    [Header("대기 설정")]
    [SerializeField] private int maxWaitingCustomers = 5;

    private readonly Queue<CustomerController> waitingQueue =
        new Queue<CustomerController>();

    public int WaitingCount => waitingQueue.Count;

    public bool RegisterCustomer(CustomerController customer)
    {
        if (customer == null)
            return false;

        // 빈 좌석이 있으면 즉시 배정
        if (TryReserveSeat(customer, out SeatPoint seat))
        {
            customer.AssignSeatFromQueue(seat);
            return true;
        }

        // 대기열이 가득 찬 경우 입장 거절
        if (waitingQueue.Count >= maxWaitingCustomers ||
            waitingQueue.Count >= waitingPoints.Count)
        {
            Debug.Log($"손님 {customer.CustomerID}: 대기 인원 초과로 퇴장");
            return false;
        }

        waitingQueue.Enqueue(customer);
        UpdateWaitingPositions();

        Debug.Log($"손님 {customer.CustomerID}: 좌석 대기 등록 ({waitingQueue.Count}명)");

        return true;
    }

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

    public void ReleaseSeat(SeatPoint seat)
    {
        if (seat == null)
            return;

        seat.Release();

        AssignNextWaitingCustomer();
    }

    private void AssignNextWaitingCustomer()
    {
        while (waitingQueue.Count > 0)
        {
            CustomerController customer = waitingQueue.Peek();

            if (customer == null)
            {
                waitingQueue.Dequeue();
                continue;
            }

            if (!TryReserveSeat(customer, out SeatPoint seat))
                return;

            waitingQueue.Dequeue();

            customer.AssignSeatFromQueue(seat);

            Debug.Log($"손님 {customer.CustomerID}: 대기 종료, 좌석 배정");

            UpdateWaitingPositions();
            return;
        }
    }

    public void RemoveWaitingCustomer(CustomerController customer)
    {
        if (customer == null || waitingQueue.Count == 0)
            return;

        List<CustomerController> remaining = new List<CustomerController>();

        while (waitingQueue.Count > 0)
        {
            CustomerController current = waitingQueue.Dequeue();

            if (current != null && current != customer)
                remaining.Add(current);
        }

        foreach (CustomerController current in remaining)
            waitingQueue.Enqueue(current);

        UpdateWaitingPositions();
    }

    private void UpdateWaitingPositions()
    {
        int index = 0;

        foreach (CustomerController customer in waitingQueue)
        {
            if (customer == null)
                continue;

            if (index >= waitingPoints.Count)
                break;

            Transform point = waitingPoints[index];

            if (point != null)
                customer.MoveToWaitingPoint(point);

            index++;
        }
    }
}
