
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

    [Header("회전 설정")]
    [SerializeField] private float rotationSpeed = 720f;

    [Header("청소 설정")]
    [SerializeField] private TrashManager trashManager;
    [SerializeField] private float cleaningTime = 3f;

    private TrashObject assignedTrash;
    private float cleaningTimer;
    private OrderData assignedOrder;
    private CookingStation assignedStation;
    private CustomerController assignedCustomer;

    private enum EmployeeWorkState
    {
        Idle,
        MoveToCookingStation,
        Cooking,
        MoveToFood,
        WaitingFoodPickupFacing,
        MoveToCustomer,
        WaitingFoodDropFacing,
        MoveToCashier,
        MoveToTrash,
        Cleaning
    }

    private EmployeeWorkState workState = EmployeeWorkState.Idle;

    private bool isTurning;
    private Quaternion targetRotation;

    private bool isAtCashierPosition;

    public bool HasReachedWorkPosition => isAtCashierPosition;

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
            agent.radius = 0.35f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            agent.avoidancePriority = 20;
            agent.autoRepath = true;
            agent.updateRotation = true;
        }

        if (carryPoint == null)
            carryPoint = transform.Find("CarryPoint");
    }

    private void Update()
    {
        if (isTurning)
        {
            UpdateRotation();
            return;
        }

        switch (workState)
        {
            case EmployeeWorkState.MoveToCookingStation:
                CheckCookingArrival();
                break;

            case EmployeeWorkState.MoveToFood:
                CheckFoodArrival();
                break;

            case EmployeeWorkState.WaitingFoodPickupFacing:
                PickUpFood();
                break;

            case EmployeeWorkState.MoveToCustomer:
                CheckCustomerArrival();
                break;

            case EmployeeWorkState.WaitingFoodDropFacing:
                PlaceFood();
                break;

            case EmployeeWorkState.MoveToCashier:
                CheckCashierArrival();
                break;
            case EmployeeWorkState.MoveToTrash:
                CheckTrashArrival();
                break;

            case EmployeeWorkState.Cleaning:
                UpdateCleaning();
                break;
        }
        if (jobType == EmployeeJobType.Cleaning &&
    workState == EmployeeWorkState.Idle)
        {
            StartCleaning();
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

        agent.updateRotation = true;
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
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;

        if (assignedStation == null || assignedOrder == null)
        {
            ClearAssignment();
            return;
        }

        FaceTarget(assignedStation.transform);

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

        agent.updateRotation = true;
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

        if (assignedStation == null ||
            assignedOrder == null ||
            assignedCustomer == null)
        {
            ClearAssignment();
            return;
        }

        Transform pickupPoint = assignedStation.FoodPickupPoint;

        if (pickupPoint == null)
        {
            ClearAssignment();
            return;
        }

        StopAgent();

        workState = EmployeeWorkState.WaitingFoodPickupFacing;
        StartFacingTarget(pickupPoint);
    }

    // 정면을 바라본 뒤 음식 가져오기
    private void PickUpFood()
    {
        if (assignedOrder == null ||
            assignedOrder.preparedFood == null ||
            assignedStation == null ||
            assignedCustomer == null)
        {
            ClearAssignment();
            return;
        }

        GameObject food = assignedOrder.preparedFood;

        Transform targetCarryPoint =
            carryPoint != null ? carryPoint : transform;

        food.transform.SetParent(targetCarryPoint, false);
        food.transform.localPosition = Vector3.zero;
        food.transform.localRotation = Quaternion.identity;

        if (!assignedStation.NotifyFoodPickedUp(assignedOrder, food))
        {
            Debug.LogError("조리대 음식 수령 처리가 실패했습니다.");
            ClearAssignment();
            return;
        }

        Transform standPoint =
            assignedCustomer.AssignedSeat.ServeStandPoint;

        workState = EmployeeWorkState.MoveToCustomer;

        agent.updateRotation = true;
        agent.isStopped = false;

        if (!agent.SetDestination(standPoint.position))
            ClearAssignment();
    }

    // 테이블 앞 도착 확인
    private void CheckCustomerArrival()
    {
        if (!HasReachedDestination())
            return;

        if (assignedCustomer == null ||
            assignedCustomer.AssignedSeat == null)
        {
            ClearAssignment();
            return;
        }

        Transform dropPoint =
            assignedCustomer.AssignedSeat.FoodDropPoint;

        if (dropPoint == null)
        {
            ClearAssignment();
            return;
        }

        StopAgent();

        workState = EmployeeWorkState.WaitingFoodDropFacing;
        StartFacingTarget(dropPoint);
    }

    // 정면을 바라본 뒤 음식 놓기
    private void PlaceFood()
    {
        if (assignedOrder == null ||
            assignedCustomer == null)
        {
            ClearAssignment();
            return;
        }

        Transform dropPoint =
            assignedCustomer.AssignedSeat.FoodDropPoint;

        if (dropPoint == null)
        {
            assignedOrder = null;
            assignedStation = null;
            assignedCustomer = null;

            workState = EmployeeWorkState.Idle;
            isTurning = false;

            if (agent != null)
            {
                agent.isStopped = true;
                agent.updateRotation = false;
            }
            return;
        }

        GameObject food = assignedOrder.preparedFood;

        if (food == null)
        {
            assignedOrder = null;
            assignedStation = null;
            assignedCustomer = null;

            workState = EmployeeWorkState.Idle;
            isTurning = false;

            if (agent != null)
            {
                agent.isStopped = true;
                agent.updateRotation = false;
            }
            return;
        }

        // 테이블에 음식 배치
        food.transform.SetParent(dropPoint, false);
        food.transform.localPosition = Vector3.zero;
        food.transform.localRotation = Quaternion.identity;

        assignedOrder.state = OrderState.Served;

        assignedCustomer.ReceiveFood(assignedOrder, food);

        Debug.Log(
            $"손님 {assignedCustomer.CustomerID}에게 음식 전달 완료"
        );

        ClearAssignment();
    }

    // 이동 정지
    private void StopAgent()
    {
        if (agent == null)
            return;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;
    }

    // 목표 위치를 바라보도록 회전 시작
    private void StartFacingTarget(Transform target)
    {
        if (target == null)
            return;

        Vector3 direction = target.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
        {
            isTurning = false;
            return;
        }

        targetRotation = Quaternion.LookRotation(direction);

        isTurning = true;

        if (agent != null)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            agent.updateRotation = false;
        }
    }

    // 조리대 등 일반 목표를 즉시 바라봄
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

    // 부드러운 회전
    private void UpdateRotation()
    {
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation,
            targetRotation,
            rotationSpeed * Time.deltaTime
        );

        if (Quaternion.Angle(transform.rotation, targetRotation) <= 0.5f)
        {
            transform.rotation = targetRotation;
            isTurning = false;
        }
    }

    // 목적지 도착 확인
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
        isTurning = false;

        if (agent != null)
        {
            agent.updateRotation = true;
            agent.isStopped = false;
        }
        if (assignedTrash != null)
        {
            assignedTrash.ReleaseReservation(this);
            assignedTrash = null;
        }
    }

    // 계산대 직원 이동
    public void MoveToCashierPosition(Transform target)
    {
        if (target == null || agent == null)
            return;

        if (isAtCashierPosition)
            return;

        isAtCashierPosition = false;
        workState = EmployeeWorkState.MoveToCashier;

        agent.updateRotation = true;
        agent.isStopped = false;
        agent.SetDestination(target.position);
    }

    // 계산대 도착 확인
    private void CheckCashierArrival()
    {
        if (!HasReachedDestination())
            return;

        StopAgent();

        isAtCashierPosition = true;
        workState = EmployeeWorkState.Idle;
    }
    // 계산대 방향 바라보기
    public void FaceCounter(Transform counterPoint)
    {
        if (counterPoint == null)
            return;

        Vector3 direction = counterPoint.position - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return;

        isTurning = false;

        if (agent != null)
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }

        transform.rotation = Quaternion.LookRotation(direction);
    }
    // 청소 업무 시작
    private void StartCleaning()
    {
        if (jobType != EmployeeJobType.Cleaning)
            return;

        if (agent == null || !agent.isOnNavMesh)
            return;

        if (trashManager == null)
            return;

        assignedTrash = trashManager.GetNearestTrash(transform.position);

        if (assignedTrash == null)
            return;

        if (!assignedTrash.TryReserve(this))
        {
            assignedTrash = null;
            return;
        }

        workState = EmployeeWorkState.MoveToTrash;

        agent.updateRotation = true;
        agent.isStopped = false;

        if (!agent.SetDestination(assignedTrash.transform.position))
        {
            assignedTrash.ReleaseReservation(this);
            assignedTrash = null;
            workState = EmployeeWorkState.Idle;
        }
    }

    // 쓰레기 위치 도착 확인
    private void CheckTrashArrival()
    {
        if (assignedTrash == null)
        {
            FinishCleaning();
            return;
        }

        if (!HasReachedDestination())
            return;

        StopAgent();

        FaceTarget(assignedTrash.transform);

        cleaningTimer = 0f;
        workState = EmployeeWorkState.Cleaning;
    }

    // 청소 진행
    private void UpdateCleaning()
    {
        if (assignedTrash == null)
        {
            FinishCleaning();
            return;
        }

        cleaningTimer += Time.deltaTime;

        if (cleaningTimer >= cleaningTime)
        {
            trashManager.CleanTrash(assignedTrash, this);

            assignedTrash = null;
            cleaningTimer = 0f;

            workState = EmployeeWorkState.Idle;
        }
    }

    // 청소 종료 및 예약 해제
    private void FinishCleaning()
    {
        if (assignedTrash != null)
        {
            assignedTrash.ReleaseReservation(this);
            assignedTrash = null;
        }

        cleaningTimer = 0f;
        workState = EmployeeWorkState.Idle;

        if (agent != null)
        {
            agent.isStopped = true;
            agent.updateRotation = false;
        }
    }
}
