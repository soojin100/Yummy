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
            // 손님 사이의 최소 간격
            agent.radius = 0.35f;

            // 이동 회피 설정
            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType.HighQualityObstacleAvoidance;

            agent.avoidancePriority = 50;

            // 경로 자동 갱신
            agent.autoRepath = true;

            // 이동 중 회전
            agent.updateRotation = true;
        }

        if (foodOrderUI == null)
            foodOrderUI = GetComponentInChildren<CustomerFoodOrderUI>(true);

        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        CustomerID = nextCustomerID++;
        activeCustomers[CustomerID] = this;
    }

    // 초기화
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
        // 이동 중에는 이동 방향을 바라보게 함
        if (agent != null &&
            agent.enabled &&
            agent.isOnNavMesh &&
            agent.velocity.sqrMagnitude > 0.05f)
        {
            Vector3 direction = agent.velocity;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);

                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    10f * Time.deltaTime
                );
            }
        }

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

    // 좌석 찾기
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

    // 목적지 이동
    private void MoveTo(Vector3 destination)
    {
        if (agent == null || !agent.isOnNavMesh)
        {
            Debug.LogError(
                $"손님 {CustomerID}: NavMeshAgent가 유효하지 않습니다."
            );
            return;
        }

        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    // 목적지 도착 확인
    private bool HasReachedDestination()
    {
        if (agent == null ||
            !agent.isOnNavMesh ||
            agent.pathPending ||
            float.IsInfinity(agent.remainingDistance))
        {
            return false;
        }

        return agent.remainingDistance <= agent.stoppingDistance + 0.1f &&
               (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f);
    }

    // 좌석 도착
    private void CheckSeatArrival()
    {
        if (!HasReachedDestination())
            return;

        if (agent != null)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updateRotation = false;
        }

        if (AssignedSeat != null && AssignedSeat.FoodDropPoint != null)
            FaceTarget(AssignedSeat.FoodDropPoint);

        ChangeState(CustomerState.Seated);
    }

    // 주문 대기
    private void WaitForOrder()
    {
        waitTimer += Time.deltaTime;

        if (waitTimer >= seatWaitTime)
            CreateOrder();
    }

    // 주문 생성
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
            Debug.LogWarning(
                $"손님 {CustomerID}: 주문 가능한 메뉴가 없습니다."
            );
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
            Debug.Log(
                $"{order.menu.menuName} x {order.quantity}"
            );
        }

        RequestNextFood();
    }

    // 총 주문 수량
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

    // 다음 음식 요청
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

        // 주문 메뉴 이미지 표시
        if (foodOrderUI != null)
            foodOrderUI.ShowOrder(MyOrder.menu.menuImage);

        ChangeState(CustomerState.WaitingFood);

        kitchenManager.RequestCooking(MyOrder);

        Debug.Log(
            $"손님 {CustomerID}: 음식 요청 " +
            $"{currentOrderIndex + 1}/{myOrders.Count} - " +
            $"{MyOrder.menu.menuName} x {MyOrder.quantity}"
        );
    }

    // 음식 대기
    private void WaitForFood()
    {
        // ReceiveFood에서 음식 수령 처리
    }

    // 음식 수령
    public void ReceiveFood(OrderData order, GameObject food)
    {
        if (order == null || food == null)
            return;

        if (order != MyOrder)
            return;

        if (CurrentState != CustomerState.WaitingFood)
            return;

        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        MyOrder.preparedFood = food;

        Debug.Log(
            $"손님 {CustomerID}: 음식 수령 - " +
            $"{order.menu.menuName} x {order.quantity}"
        );

        ChangeState(CustomerState.Eating);
    }

    // 식사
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
                $"손님 {CustomerID}: " +
                $"{MyOrder.menu.menuName} x {MyOrder.quantity} 식사 완료"
            );
        }

        currentOrderIndex++;

        RequestNextFood();
    }

    // 계산대 대기열 등록
    private void MoveToCounter()
    {
        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        // 계산 전에 테이블 반환
        ReleaseAssignedSeat();

        if (counterManager == null ||
            counterManager.CounterPoint == null)
        {
            Debug.LogError(
                "CounterManager 또는 CounterPoint가 설정되지 않았습니다."
            );
            return;
        }

        // 중복 등록 방지
        if (checkoutQueued)
            return;

        checkoutQueued = true;

        // 대기 중에는 Paying 상태 유지
        ChangeState(CustomerState.Paying);

        // CounterManager 대기열에 등록
        counterManager.EnqueueCustomer(this);

        Debug.Log(
            $"손님 {CustomerID}: 계산대 대기열 등록"
        );
    }

    // 계산대 도착 확인
    private void CheckCounterArrival()
    {
        if (!HasReachedDestination())
            return;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;

        // 실제 캐셔 직원 바라보기
        Transform cashier = counterManager.CurrentCashierTransform;

        if (cashier != null)
        {
            Vector3 direction = cashier.position - transform.position;
            direction.y = 0f;

            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        ChangeState(CustomerState.Paying);

        counterManager.StartPayment(this);
    }

    // 결제 완료
    public void PaymentCompleted()
    {
        Debug.Log($"손님 {CustomerID}: 결제 완료");

        ReleaseAssignedSeat();

        if (counterManager == null ||
            counterManager.ExitPoint == null)
        {
            Debug.LogError(
                "CounterManager 또는 ExitPoint가 설정되지 않았습니다."
            );
            return;
        }

        MoveTo(counterManager.ExitPoint.position);

        ChangeState(CustomerState.Exit);
    }

    // 퇴장 확인
    private void CheckExitArrival()
    {
        if (counterManager == null || counterManager.ExitPoint == null)
            return;

        // 출구 주변에 도착하면 퇴장 처리
        float exitDistance = Vector3.Distance(
            transform.position,
            counterManager.ExitPoint.position
        );

        if (exitDistance <= 1.5f)
        {
            if (agent != null)
                agent.isStopped = true;

            Destroy(gameObject);
        }
    }

    // 상태 변경
    public void ChangeState(CustomerState newState)
    {
        CurrentState = newState;
        waitTimer = 0f;

        Debug.Log(
            $"손님 {CustomerID} 상태 변경: {newState}"
        );
    }

    // 좌석 반환
    public void ReleaseAssignedSeat()
    {
        if (AssignedSeat == null || seatManager == null)
            return;

        seatManager.ReleaseSeat(AssignedSeat);

        AssignedSeat = null;
    }

    // 오브젝트 제거
    private void OnDestroy()
    {
        if (counterManager != null)
            counterManager.RemoveCustomer(this);

        if (seatManager != null)
            seatManager.RemoveWaitingCustomer(this);

        ReleaseAssignedSeat();

        if (activeCustomers.TryGetValue(
            CustomerID,
            out CustomerController customer) &&
            customer == this)
        {
            activeCustomers.Remove(CustomerID);
        }
    }

    // 고객 ID로 손님 찾기
    public static CustomerController GetCustomerByID(int id)
    {
        if (activeCustomers.TryGetValue(
            id,
            out CustomerController customer))
        {
            return customer;
        }

        return null;
    }

    // 전체 주문 가격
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

    // 대기열에서 좌석 배정
    public void AssignSeatFromQueue(SeatPoint seat)
    {
        if (seat == null)
            return;

        AssignedSeat = seat;

        MoveTo(seat.transform.position);

        ChangeState(CustomerState.MoveToSeat);
    }

    // 좌석 대기 위치로 이동
    public void MoveToWaitingPoint(Transform point)
    {
        if (point == null || agent == null || !agent.isOnNavMesh)
            return;

        agent.isStopped = false;
        agent.SetDestination(point.position);
    }

    // 계산 차례가 되었을 때 카운터로 이동
    public void MoveToPaymentCounter(Transform target)
    {
        if (target == null || agent == null || !agent.isOnNavMesh)
            return;

        agent.isStopped = false;
        agent.SetDestination(target.position);

        ChangeState(CustomerState.MoveToCounter);
    }

    // 계산대 뒤 대기 위치로 이동
    public void MoveToPaymentQueuePosition(Vector3 position)
    {
        if (agent == null || !agent.isOnNavMesh)
            return;

        // 결제 중인 손님은 대기 위치 명령을 받지 않음
        if (CurrentState == CustomerState.MoveToCounter ||
            CurrentState == CustomerState.Exit)
        {
            return;
        }

        agent.isStopped = false;
        agent.SetDestination(position);
    }

    // 식당 입장 거부 및 퇴장
    private void LeaveRestaurant()
    {
        if (foodOrderUI != null)
            foodOrderUI.HideOrder();

        if (counterManager == null ||
            counterManager.ExitPoint == null)
        {
            Destroy(gameObject);
            return;
        }

        MoveTo(counterManager.ExitPoint.position);

        ChangeState(CustomerState.Exit);
    }
    private void FaceTarget(Transform target)
    {
        if (target == null)
            return;

        Vector3 direction = target.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(direction);
    }
}
