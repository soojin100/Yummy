
using UnityEngine;
using UnityEngine.AI;

public class EmployeeController : MonoBehaviour
{
    [Header("직원 업무")]
    public EmployeeJobType jobType = EmployeeJobType.None;

    [Header("이동 설정")]
    [SerializeField] private NavMeshAgent agent;

    [Header("서빙 설정")]
    [SerializeField] private Transform carryPoint;

    private OrderData assignedOrder;
    private CookingStation assignedStation;
    private CustomerController assignedCustomer;

    private enum EmployeeWorkState
    {
        Idle,
        MoveToCookingStation,
        Cooking,
        MoveToFood,
        MoveToCustomer
    }

    private EmployeeWorkState workState = EmployeeWorkState.Idle;

    public bool IsAvailable =>
        assignedOrder == null &&
        workState == EmployeeWorkState.Idle &&
        (jobType == EmployeeJobType.Cooking ||
         jobType == EmployeeJobType.Serving);

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (agent != null)
        {
            agent.avoidancePriority = 20;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }

        if (carryPoint == null)
            carryPoint = transform.Find("CarryPoint");
    }

    private void Update()
    {
        switch (workState)
        {
            case EmployeeWorkState.MoveToCookingStation:
                CheckCookingArrival();
                break;

            case EmployeeWorkState.MoveToFood:
                CheckFoodArrival();
                break;

            case EmployeeWorkState.MoveToCustomer:
                CheckCustomerArrival();
                break;
        }
    }

    // 조리 업무 배정
    public bool AssignCookingOrder(
        OrderData order,
        CookingStation station)
    {
        if (jobType != EmployeeJobType.Cooking ||
            !IsAvailable ||
            order == null ||
            station == null)
            return false;

        if (agent == null || !agent.isOnNavMesh)
            return false;

        Transform standPoint = station.CookStandPoint;

        if (standPoint == null)
        {
            Debug.LogError($"{station.name}: CookStandPoint가 없습니다.");
            return false;
        }

        assignedOrder = order;
        assignedStation = station;

        workState = EmployeeWorkState.MoveToCookingStation;

        agent.isStopped = false;

        if (!agent.SetDestination(standPoint.position))
        {
            ClearAssignment();
            return false;
        }

        return true;
    }

    // 조리대 도착 확인
    private void CheckCookingArrival()
    {
        if (!HasReachedDestination())
            return;

        agent.isStopped = true;

        if (assignedStation == null || assignedOrder == null)
        {
            ClearAssignment();
            return;
        }

        workState = EmployeeWorkState.Cooking;

        if (!assignedStation.StartCooking(assignedOrder, this))
            ClearAssignment();
    }

    // 조리 완료
    public void FinishCooking()
    {
        if (workState != EmployeeWorkState.Cooking)
            return;

        ClearAssignment();
    }

    // 서빙 업무 배정
    public bool AssignServingOrder(
        OrderData order,
        CookingStation station)
    {
        if (jobType != EmployeeJobType.Serving ||
            !IsAvailable ||
            order == null ||
            station == null ||
            order.preparedFood == null)
            return false;

        if (agent == null || !agent.isOnNavMesh)
            return false;

        Transform pickupPoint = station.FoodPickupPoint;

        if (pickupPoint == null)
        {
            Debug.LogError($"{station.name}: FoodPickupPoint가 없습니다.");
            return false;
        }

        CustomerController customer =
            CustomerController.GetCustomerByID(order.customerID);

        if (customer == null || customer.AssignedSeat == null)
        {
            Debug.LogError("서빙할 손님 또는 좌석을 찾을 수 없습니다.");
            return false;
        }

        if (customer.AssignedSeat.ServeStandPoint == null)
        {
            Debug.LogError("테이블의 ServeStandPoint가 없습니다.");
            return false;
        }

        assignedOrder = order;
        assignedStation = station;
        assignedCustomer = customer;

        workState = EmployeeWorkState.MoveToFood;

        agent.isStopped = false;

        if (!agent.SetDestination(pickupPoint.position))
        {
            ClearAssignment();
            return false;
        }

        return true;
    }

    // 음식 수령 위치 도착
    private void CheckFoodArrival()
    {
        if (!HasReachedDestination())
            return;

        if (assignedOrder == null ||
            assignedOrder.preparedFood == null ||
            assignedCustomer == null ||
            assignedStation == null)
        {
            ClearAssignment();
            return;
        }

        agent.isStopped = true;

        GameObject food = assignedOrder.preparedFood;

        // 조리대에 있는 음식 수령
        Transform targetCarryPoint =
            carryPoint != null ? carryPoint : transform;

        food.transform.SetParent(targetCarryPoint, false);
        food.transform.localPosition = Vector3.zero;
        food.transform.localRotation = Quaternion.identity;

        // 조리대에 음식이 없어졌음을 알림
        if (!assignedStation.NotifyFoodPickedUp(assignedOrder, food))
        {
            Debug.LogError("조리대 음식 수령 처리가 실패했습니다.");
            ClearAssignment();
            return;
        }

        // 손님 테이블로 이동
        Transform standPoint =
            assignedCustomer.AssignedSeat.ServeStandPoint;

        workState = EmployeeWorkState.MoveToCustomer;

        agent.isStopped = false;

        if (!agent.SetDestination(standPoint.position))
            ClearAssignment();
    }

    // 테이블 앞 도착 확인
    private void CheckCustomerArrival()
    {
        if (!HasReachedDestination())
            return;

        agent.isStopped = true;

        if (assignedOrder == null ||
            assignedCustomer == null ||
            assignedCustomer.AssignedSeat == null)
        {
            ClearAssignment();
            return;
        }

        Transform dropPoint =
            assignedCustomer.AssignedSeat.FoodDropPoint;

        if (dropPoint == null)
        {
            Debug.LogError("테이블의 FoodDropPoint가 없습니다.");
            ClearAssignment();
            return;
        }

        GameObject food = assignedOrder.preparedFood;

        if (food == null)
        {
            ClearAssignment();
            return;
        }

        // 테이블에 음식 배치
        food.transform.SetParent(dropPoint, false);
        food.transform.localPosition = Vector3.zero;
        food.transform.localRotation = Quaternion.identity;

        assignedOrder.state = OrderState.Served;

        // 손님에게 음식 전달 알림
        assignedCustomer.ReceiveFood(assignedOrder, food);

        Debug.Log(
            $"손님 {assignedCustomer.CustomerID}에게 음식 전달 완료"
        );

        ClearAssignment();
    }

    private bool HasReachedDestination()
    {
        if (agent == null || !agent.isOnNavMesh)
            return false;

        if (agent.pathPending)
            return false;

        if (float.IsInfinity(agent.remainingDistance))
            return false;

        return agent.remainingDistance <=
               agent.stoppingDistance + 0.15f;
    }

    // 직원 업무 정리
    private void ClearAssignment()
    {
        assignedOrder = null;
        assignedStation = null;
        assignedCustomer = null;

        workState = EmployeeWorkState.Idle;

        if (agent != null)
            agent.isStopped = false;
    }
}
