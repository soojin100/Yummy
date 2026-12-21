
using UnityEngine;
using System.Collections.Generic;

public class CounterManager : MonoBehaviour
{
    [Header("Counter Position")]
    [SerializeField] private Transform counterPoint;
    [SerializeField] private Transform exitPoint;

    [Header("Queue Settings")]
    [SerializeField] private float queueSpacing = 1.5f;

    [Header("Payment")]
    [SerializeField]
    private List<EmployeeController> employeeList =
        new List<EmployeeController>();

    [SerializeField] private float paymentTime = 2f;

    private readonly List<CustomerController> paymentQueue =
        new List<CustomerController>();

    private CustomerController currentCustomer;
    private EmployeeController currentCashier;

    private float paymentTimer;
    private bool isPaying;

    public Transform CounterPoint => counterPoint;
    public Transform ExitPoint => exitPoint;

    private void Update()
    {
        ProcessPayment();
    }

    // 대기열 등록
    public void EnqueueCustomer(CustomerController customer)
    {
        if (customer == null)
            return;

        if (customer == currentCustomer)
            return;

        if (paymentQueue.Contains(customer))
            return;

        paymentQueue.Add(customer);

        Debug.Log($"손님 {customer.CustomerID}: 계산 대기열 등록");

        UpdateQueuePositions();
    }

    // 대기열 위치 갱신
    private void UpdateQueuePositions()
    {
        if (counterPoint == null)
            return;

        // 카운터 뒤쪽 방향
        Vector3 backward = Vector3.right;

        // 결제 중인 손님이 있으면 그 뒤부터 대기
        int startIndex = currentCustomer != null ? 1 : 0;

        // 파괴된 손님 제거
        for (int i = paymentQueue.Count - 1; i >= 0; i--)
        {
            if (paymentQueue[i] == null)
                paymentQueue.RemoveAt(i);
        }

        // 대기 순서대로 위치 계산
        for (int i = 0; i < paymentQueue.Count; i++)
        {
            CustomerController customer = paymentQueue[i];

            Vector3 targetPosition =
                counterPoint.position +
                backward * queueSpacing * (i + startIndex);

            customer.MoveToPaymentQueuePosition(targetPosition);
        }
    }

    // 결제 처리
    private void ProcessPayment()
    {
        if (isPaying)
        {
            paymentTimer += Time.deltaTime;

            if (paymentTimer >= paymentTime)
            {
                CompletePayment();
            }

            return;
        }

        // 현재 결제 중인 손님이 있으면 대기
        if (currentCustomer != null)
            return;

        if (paymentQueue.Count == 0)
            return;

        currentCashier = FindAvailableCashier();

        if (currentCashier == null)
            return;

        CustomerController nextCustomer = paymentQueue[0];

        if (nextCustomer == null)
        {
            paymentQueue.RemoveAt(0);
            UpdateQueuePositions();
            return;
        }

        // 대기열에서 첫 번째 손님 꺼내기
        paymentQueue.RemoveAt(0);

        currentCustomer = nextCustomer;

        Debug.Log($"손님 {currentCustomer.CustomerID}: 계산대로 이동");

        // 카운터로 이동
        currentCustomer.MoveToPaymentCounter(counterPoint);

        // 나머지 손님들 앞으로 이동
        UpdateQueuePositions();
    }

    // 손님이 카운터에 도착했을 때 호출
    public void StartPayment(CustomerController customer)
    {
        if (customer == null)
            return;

        if (customer != currentCustomer)
            return;

        if (isPaying)
            return;

        isPaying = true;
        paymentTimer = 0f;

        Debug.Log($"손님 {customer.CustomerID}: 결제 시작");
    }

    // 결제 완료
    private void CompletePayment()
    {
        if (currentCustomer != null)
        {
            Debug.Log($"손님 {currentCustomer.CustomerID}: 결제 완료");

            currentCustomer.PaymentCompleted();
        }

        currentCustomer = null;
        currentCashier = null;

        paymentTimer = 0f;
        isPaying = false;

        // 다음 대기 손님 위치 갱신
        UpdateQueuePositions();
    }

    // 계산 직원 확인
    private EmployeeController FindAvailableCashier()
    {
        foreach (EmployeeController employee in employeeList)
        {
            if (employee == null)
                continue;

            if (employee.jobType == EmployeeJobType.Cashier)
                return employee;
        }

        return null;
    }

    // 손님 제거
    public void RemoveCustomer(CustomerController customer)
    {
        if (customer == null)
            return;

        paymentQueue.Remove(customer);

        if (currentCustomer == customer)
        {
            currentCustomer = null;
            currentCashier = null;

            isPaying = false;
            paymentTimer = 0f;
        }

        UpdateQueuePositions();
    }
}
