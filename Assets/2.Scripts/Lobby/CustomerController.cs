using UnityEngine;
using UnityEngine.AI;

public class CustomerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private NavMeshAgent agent;

    [Header("Customer")]
    [SerializeField] private float seatWaitTime = 1.5f;
    [SerializeField] private float eatingTime = 5f;

    public CustomerState CurrentState { get; private set; }
    public SeatPoint AssignedSeat { get; private set; }

    public OrderData MyOrder { get; private set; }

    public int CustomerID { get; private set; }

    private static int nextCustomerID = 1;

    private SeatManager seatManager;
    private OrderManager orderManager;

    private float waitTimer;

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        CustomerID = nextCustomerID++;
    }

    public void Initialize(
        SeatManager seatManager,
        OrderManager orderManager)
    {
        this.seatManager = seatManager;
        this.orderManager = orderManager;

        ChangeState(CustomerState.FindSeat);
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
        }
    }

    // 빈 좌석 탐색
    private void FindSeat()
    {
        if (seatManager == null)
            return;

        if (seatManager.TryReserveSeat(this, out SeatPoint seat))
        {
            AssignedSeat = seat;

            MoveTo(seat.transform.position);
            ChangeState(CustomerState.MoveToSeat);
        }
        else
        {
            Debug.Log("빈 좌석이 없습니다.");
        }
    }

    // 목적지 이동
    private void MoveTo(Vector3 destination)
    {
        if (agent == null || !agent.isOnNavMesh)
            return;

        agent.isStopped = false;
        agent.SetDestination(destination);
    }

    // 좌석 도착 확인
    private void CheckSeatArrival()
    {
        if (agent.pathPending)
            return;

        if (agent.remainingDistance <= agent.stoppingDistance)
        {
            if (!agent.hasPath ||
                agent.velocity.sqrMagnitude < 0.01f)
            {
                agent.isStopped = true;
                ChangeState(CustomerState.Seated);
            }
        }
    }

    // 착석 후 주문 대기
    private void WaitForOrder()
    {
        waitTimer += Time.deltaTime;

        if (waitTimer >= seatWaitTime)
        {
            CreateOrder();
        }
    }

    // 주문 생성
    private void CreateOrder()
    {
        if (orderManager == null)
            return;

        MenuData selectedMenu = orderManager.GetRandomMenu();

        if (selectedMenu == null)
            return;

        int quantity = Random.Range(1, 3);

        MyOrder = orderManager.CreateOrder(
            CustomerID,
            selectedMenu,
            quantity
        );

        if (MyOrder != null)
        {
            Debug.Log(
                $"손님 {CustomerID} 주문: " +
                $"{selectedMenu.menuName} x {quantity}"
            );

            ChangeState(CustomerState.WaitingFood);
        }
    }

    // 음식 완성 대기
    private void WaitForFood()
    {
        if (MyOrder == null)
            return;

        if (MyOrder.state == OrderState.Ready)
        {
            Debug.Log("주문한 음식이 완성되었습니다.");
            ChangeState(CustomerState.Eating);
        }
    }

    // 식사 처리
    private void EatFood()
    {
        waitTimer += Time.deltaTime;

        if (waitTimer >= eatingTime)
        {
            Debug.Log($"손님 {CustomerID} 식사 완료");

            // 다음 단계에서 계산대 이동과 연결
            // ChangeState(CustomerState.MoveToCounter);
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

    private void OnDestroy()
    {
        ReleaseAssignedSeat();
    }
}
