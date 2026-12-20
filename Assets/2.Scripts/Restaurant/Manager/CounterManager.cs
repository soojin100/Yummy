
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
    [SerializeField] private List<EmployeeController> employeeList = new List<EmployeeController>();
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
        UpdateQueuePositions();
        ProcessPayment();
    }

    // 계산 대기열 등록
    public void EnqueueCustomer(CustomerController customer)
    {
        if (customer == null)
            return;

        if (customer == currentCustomer)
            return;

        if (paymentQueue.Contains(customer))
            return;

        paymentQueue.Add(customer);

        UpdateQueuePositions();
    }

    // 대기열 위치 자동 계산
    private void UpdateQueuePositions()
    {
        if (counterPoint == null)
            return;

        // 카운터의 뒤쪽 방향
        Vector3 backward = -counterPoint.forward;

        // 결제 중인 손님이 있으면 그 뒤부터 대기
        int startIndex = currentCustomer != null ? 1 : 0;

        for (int i = paymentQueue.Count - 1; i >= 0; i--)
        {
            CustomerController customer = paymentQueue[i];

            if (customer == null)
            {
                paymentQueue.RemoveAt(i);
            }
        }

        for (int i = 0; i < paymentQueue.Count; i++)
        {
            CustomerController customer = paymentQueue[i];

            Vector3 queuePosition =
                counterPoint.position +
                backward * queueSpacing * (i + startIndex);

            customer.MoveToPaymentQueuePosition(queuePosition);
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

        // 첫 번째 대기 손님을 계산대로 이동
        paymentQueue.RemoveAt(0);
        currentCustomer = nextCustomer;

        currentCustomer.MoveToPaymentCounter(counterPoint);

        // 나머지 손님은 한 칸씩 앞으로 이동
        UpdateQueuePositions();
    }

    // 손님이 계산대에 도착하면 호출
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
    }

    // 결제 완료
    private void CompletePayment()
    {
        if (currentCustomer != null)
        {
            currentCustomer.PaymentCompleted();
        }

        currentCustomer = null;
        currentCashier = null;

        paymentTimer = 0f;
        isPaying = false;

        UpdateQueuePositions();
    }

    // 계산 직원 찾기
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

    // 대기열에서 손님 제거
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
