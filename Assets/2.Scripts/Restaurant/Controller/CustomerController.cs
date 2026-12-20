
using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;

public class CustomerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private NavMeshAgent agent;

    [Header("Customer")]
    [SerializeField] private float seatWaitTime = 1.5f;
    [SerializeField] private float eatingTime = 5f;

    [Header("Order Settings")]
    [SerializeField] private int minMenuTypes = 1;
    [SerializeField] private int maxMenuTypes = 4;
    [SerializeField] private int maxTotalFoodCount = 5;

    [Header("Managers")]
    [SerializeField] private KitchenManager kitchenManager;

    [Header("Customer UI")]
    [SerializeField] private CustomerFoodOrderUI foodOrderUI;

    public CustomerState CurrentState { get; private set; }
    public SeatPoint AssignedSeat { get; private set; }
    public OrderData MyOrder { get; private set; }
    public int CustomerID { get; private set; }

    private static int nextCustomerID = 1;

    private SeatManager seatManager;
    private OrderManager orderManager;
    private CounterManager counterManager;

    private float waitTimer;

    private static Dictionary<int, CustomerController> activeCustomers =
        new Dictionary<int, CustomerController>();

    private List<OrderData> myOrders = new List<OrderData>();
    private int currentOrderIndex;
    private bool checkoutQueued;

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (agent != null)
        {
            agent.avoidancePriority = 50;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }
        if (foodOrderUI == null)
            foodOrderUI = GetComponentInChildren<CustomerFoodOrderUI>(true);

        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        CustomerID = nextCustomerID++;
        activeCustomers[CustomerID] = this;
    }

    public void Initialize(
        SeatManager seatManager,
        OrderManager orderManager,
        CounterManager counterManager,
        KitchenManager kitchenManager)
    {
        this.seatManager = seatManager;
        this.orderManager = orderManager;
        this.counterManager = counterManager;
        this.kitchenManager = kitchenManager;

        if (seatManager == null || !seatManager.RegisterCustomer(this))
        {
            LeaveRestaurant();
            return;
        }
    }


    private void Update()
    {
        switch (CurrentState)
        {
            case CustomerState.FindSeat:
                FindSeat();
                break;

            case CustomerState.MoveToSeat:
                CheckSeatArrival();
                break;

            case CustomerState.Seated:
                WaitForOrder();
                break;

            case CustomerState.WaitingFood:
                WaitForFood();
                break;

            case CustomerState.Eating:
                EatFood();
                break;

            case CustomerState.MoveToCounter:
                CheckCounterArrival();
                break;

            case CustomerState.Exit:
                CheckExitArrival();
                break;
        }
    }

    private void FindSeat()
    {
        if (seatManager == null)
            return;

        if (!seatManager.TryReserveSeat(this, out SeatPoint seat))
            return;

        AssignedSeat = seat;

        MoveTo(seat.transform.position);
        ChangeState(CustomerState.MoveToSeat);
    }

    private void MoveTo(Vector3 destination)
    {
        if (agent == null || !agent.isOnNavMesh)
        {
            Debug.LogError($"손님 {CustomerID}: NavMeshAgent가 유효하지 않습니다.");
            return;
        }

        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    private bool HasReachedDestination()
    {
        if (agent == null ||
            !agent.isOnNavMesh ||
            agent.pathPending ||
            float.IsInfinity(agent.remainingDistance))
            return false;

        return agent.remainingDistance <= agent.stoppingDistance + 0.1f &&
               (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f);
    }

    private void CheckSeatArrival()
    {
        if (!HasReachedDestination())
            return;

        agent.isStopped = true;
        ChangeState(CustomerState.Seated);
    }

    private void WaitForOrder()
    {
        waitTimer += Time.deltaTime;

        if (waitTimer >= seatWaitTime)
            CreateOrder();
    }

    private void CreateOrder()
    {
        if (orderManager == null)
        {
            Debug.LogError("OrderManager가 연결되지 않았습니다.");
            return;
        }

        myOrders.Clear();
        currentOrderIndex = 0;

        int menuLimit = Mathf.Max(
            1,
            Mathf.Min(maxMenuTypes, maxTotalFoodCount)
        );

        int requestedMenuCount = Random.Range(
            Mathf.Clamp(minMenuTypes, 1, menuLimit),
            menuLimit + 1
        );

        List<MenuData> selectedMenus =
            orderManager.GetRandomMenus(requestedMenuCount);

        if (selectedMenus == null || selectedMenus.Count == 0)
        {
            Debug.LogWarning($"손님 {CustomerID}: 주문 가능한 메뉴가 없습니다.");
            return;
        }

        int actualMenuCount = selectedMenus.Count;

        int totalFoodCount = Random.Range(
            actualMenuCount,
            Mathf.Max(actualMenuCount, maxTotalFoodCount) + 1
        );

        List<int> quantities = new List<int>();

        for (int i = 0; i < actualMenuCount; i++)
            quantities.Add(1);

        int remainingCount = totalFoodCount - actualMenuCount;

        for (int i = 0; i < remainingCount; i++)
        {
            int randomIndex = Random.Range(0, quantities.Count);
            quantities[randomIndex]++;
        }

        for (int i = 0; i < actualMenuCount; i++)
        {
            OrderData order = orderManager.CreateOrder(
                CustomerID,
                selectedMenus[i],
                quantities[i]
            );

            if (order != null)
                myOrders.Add(order);
        }

        if (myOrders.Count == 0)
            return;

        Debug.Log(
            $"손님 {CustomerID}: 총 {GetTotalFoodCount()}개 음식 주문"
        );

        foreach (OrderData order in myOrders)
        {
            Debug.Log($"{order.menu.menuName} x {order.quantity}");
        }

        RequestNextFood();
    }

    private int GetTotalFoodCount()
    {
        int total = 0;

        foreach (OrderData order in myOrders)
        {
            if (order != null)
                total += order.quantity;
        }

        return total;
    }

    private void RequestNextFood()
    {
        if (currentOrderIndex >= myOrders.Count)
        {
            if (foodOrderUI != null)
                foodOrderUI.HideOrder();

            Debug.Log($"손님 {CustomerID}: 모든 음식 식사 완료");
            MoveToCounter();
            return;
        }

        if (kitchenManager == null)
        {
            Debug.LogError("KitchenManager가 연결되지 않았습니다.");
            return;
        }

        MyOrder = myOrders[currentOrderIndex];

        // 다음 주문 음식 이미지 표시
        if (foodOrderUI != null)
            foodOrderUI.ShowOrder(MyOrder.menu.menuImage);

        ChangeState(CustomerState.WaitingFood);

        kitchenManager.RequestCooking(MyOrder);

        Debug.Log(
            $"손님 {CustomerID}: 음식 요청 {currentOrderIndex + 1}/{myOrders.Count} - " +
            $"{MyOrder.menu.menuName} x {MyOrder.quantity}"
        );
    }

    private void WaitForFood()
    {
        // ReceiveFood에서 음식 수령 처리
    }

    public void ReceiveFood(OrderData order, GameObject food)
    {
        if (order == null || food == null)
            return;

        if (order != MyOrder)
            return;

        if (CurrentState != CustomerState.WaitingFood)
            return;

        // 음식을 받으면 주문 UI 숨김
        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        MyOrder.preparedFood = food;

        Debug.Log(
            $"손님 {CustomerID}: 음식 수령 - {order.menu.menuName} x {order.quantity}"
        );

        ChangeState(CustomerState.Eating);
    }

    private void EatFood()
    {
        waitTimer += Time.deltaTime;

        if (waitTimer < eatingTime)
            return;

        if (MyOrder != null)
        {
            if (MyOrder.preparedFood != null)
            {
                Destroy(MyOrder.preparedFood);
                MyOrder.preparedFood = null;
            }

            MyOrder.state = OrderState.Completed;

            Debug.Log(
                $"손님 {CustomerID}: {MyOrder.menu.menuName} x {MyOrder.quantity} 식사 완료"
            );
        }

        currentOrderIndex++;
        RequestNextFood();
    }

    private void MoveToCounter()
    {
        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        // 계산 대기 전에 테이블 반환
        ReleaseAssignedSeat();

        if (counterManager == null || counterManager.CounterPoint == null)
        {
            Debug.LogError("CounterManager 또는 CounterPoint가 설정되지 않았습니다.");
            return;
        }

        checkoutQueued = false;

        MoveTo(counterManager.CounterPoint.position);
        ChangeState(CustomerState.MoveToCounter);
    }


    private void CheckCounterArrival()
    {
        if (!HasReachedDestination())
            return;

        agent.isStopped = true;
        ChangeState(CustomerState.Paying);

        if (counterManager != null)
        {
            counterManager.StartPayment(this);
        }
    }


    public void PaymentCompleted()
    {
        Debug.Log($"손님 {CustomerID}: 결제 완료");

        ReleaseAssignedSeat();

        if (counterManager == null || counterManager.ExitPoint == null)
        {
            Debug.LogError("CounterManager 또는 ExitPoint가 설정되지 않았습니다.");
            return;
        }

        MoveTo(counterManager.ExitPoint.position);
        ChangeState(CustomerState.Exit);
    }

    private void CheckExitArrival()
    {
        if (!HasReachedDestination())
            return;

        Debug.Log($"손님 {CustomerID}: 퇴장 완료");

        Destroy(gameObject);
    }

    public void ChangeState(CustomerState newState)
    {
        CurrentState = newState;
        waitTimer = 0f;

        Debug.Log($"손님 {CustomerID} 상태 변경: {newState}");
    }

    public void ReleaseAssignedSeat()
    {
        if (AssignedSeat == null || seatManager == null)
            return;

        seatManager.ReleaseSeat(AssignedSeat);
        AssignedSeat = null;
    }
    private void OnDestroy()
    {
        if (seatManager != null)
            seatManager.RemoveWaitingCustomer(this);

        ReleaseAssignedSeat();

        if (activeCustomers.TryGetValue(CustomerID, out CustomerController customer)
            && customer == this)
        {
            activeCustomers.Remove(CustomerID);
        }
    }

    public static CustomerController GetCustomerByID(int id)
    {
        if (activeCustomers.TryGetValue(id, out CustomerController customer))
            return customer;

        return null;
    }

    public int GetTotalOrderPrice()
    {
        int totalPrice = 0;

        foreach (OrderData order in myOrders)
        {
            if (order != null)
                totalPrice += order.TotalPrice;
        }

        return totalPrice;
    }
    public void AssignSeatFromQueue(SeatPoint seat)
    {
        if (seat == null)
            return;

        AssignedSeat = seat;

        MoveTo(seat.transform.position);
        ChangeState(CustomerState.MoveToSeat);
    }

    public void MoveToWaitingPoint(Transform point)
    {
        if (point == null || agent == null || !agent.isOnNavMesh)
            return;

        agent.isStopped = false;
        agent.SetDestination(point.position);
    }

    // 계산대 앞으로 이동
    public void MoveToPaymentCounter(Transform target)
    {
        if (target == null || agent == null)
            return;

        agent.isStopped = false;
        agent.SetDestination(target.position);
        ChangeState(CustomerState.MoveToCounter);
    }

    private void LeaveRestaurant()
    {
        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        if (counterManager == null || counterManager.ExitPoint == null)
        {
            Destroy(gameObject);
            return;
        }

        MoveTo(counterManager.ExitPoint.position);
        ChangeState(CustomerState.Exit);
    }
    // 계산대 대기열 위치로 이동
    public void MoveToPaymentQueuePosition(Vector3 position)
    {
        if (agent == null)
            return;

        agent.isStopped = false;
        agent.SetDestination(position);
    }


}
