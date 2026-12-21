
using UnityEngine;
using System.Collections.Generic;

public class CounterManager : MonoBehaviour
{
    [Header("Counter Position")]
    [SerializeField] private Transform counterPoint;
    [SerializeField] private Transform exitPoint;

    [Header("Cashier Position")]
    [SerializeField] private Transform cashierStandPoint;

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
    private bool cashierFacingCounter;

    public Transform CounterPoint => counterPoint;
    public Transform ExitPoint => exitPoint;

    public Transform CurrentCashierTransform =>
        currentCashier != null ? currentCashier.transform : null;

    private void Start()
    {
        PrepareCashier();
    }

    private void Update()
    {
        ProcessPayment();
    }

    // 게임 시작 시 캐셔 배치
    private void PrepareCashier()
    {
        if (currentCashier != null)
            return;

        if (cashierStandPoint == null)
        {
            Debug.LogError("CashierStandPoint가 지정되지 않았습니다.");
            return;
        }

        currentCashier = FindAvailableCashier();

        if (currentCashier == null)
        {
            Debug.LogWarning("캐셔 직원을 찾을 수 없습니다.");
            return;
        }

        cashierFacingCounter = false;

        currentCashier.MoveToCashierPosition(cashierStandPoint);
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

        Vector3 backward = Vector3.right;

        int startIndex = currentCustomer != null ? 1 : 0;

        for (int i = paymentQueue.Count - 1; i >= 0; i--)
        {
            if (paymentQueue[i] == null)
                paymentQueue.RemoveAt(i);
        }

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
                CompletePayment();

            return;
        }

        // 캐셔가 없으면 다시 찾기
        if (currentCashier == null)
        {
            PrepareCashier();
            return;
        }

        // 캐셔가 도착할 때까지 대기
        if (!currentCashier.HasReachedWorkPosition)
            return;

        // 캐셔가 손님 방향을 바라보도록 한 번만 회전
        if (!cashierFacingCounter)
        {
            currentCashier.FaceCounter(counterPoint);
            cashierFacingCounter = true;
        }

        if (currentCustomer != null || paymentQueue.Count == 0)
            return;

        CustomerController nextCustomer = paymentQueue[0];

        if (nextCustomer == null)
        {
            paymentQueue.RemoveAt(0);
            UpdateQueuePositions();
            return;
        }

        paymentQueue.RemoveAt(0);

        currentCustomer = nextCustomer;

        Debug.Log($"손님 {currentCustomer.CustomerID}: 계산대로 이동");

        currentCustomer.MoveToPaymentCounter(counterPoint);

        UpdateQueuePositions();
    }

    // 손님이 카운터에 도착했을 때 호출
    public void StartPayment(CustomerController customer)
    {
        if (customer == null || customer != currentCustomer)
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

        paymentTimer = 0f;
        isPaying = false;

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
            isPaying = false;
            paymentTimer = 0f;
        }

        UpdateQueuePositions();
    }
}
