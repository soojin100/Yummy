
using UnityEngine;

public class SeatPoint : MonoBehaviour
{
    [Header("직원 위치")]
    [SerializeField] private Transform serveStandPoint;

    [Header("음식 배치 위치")]
    [SerializeField] private Transform foodDropPoint;

    public Transform ServeStandPoint => serveStandPoint;
    public Transform FoodDropPoint => foodDropPoint;

    public bool IsOccupied { get; private set; }
    public CustomerController CurrentCustomer { get; private set; }

    private void Awake()
    {
        if (serveStandPoint == null)
            serveStandPoint = transform.Find("ServeStandPoint");

        if (foodDropPoint == null)
            foodDropPoint = transform.Find("FoodDropPoint");
    }

    // 좌석 예약
    public bool Reserve(CustomerController customer)
    {
        if (IsOccupied)
            return false;

        IsOccupied = true;
        CurrentCustomer = customer;

        return true;
    }

    // 좌석 반환
    public void Release()
    {
        IsOccupied = false;
        CurrentCustomer = null;
    }
}
