using UnityEngine;
using UnityEngine.AI;

namespace RainbowBridge
{
    public sealed class CustomerController : MonoBehaviour
    {
        enum FlowState { FindSeat, MoveToCounter, Pay, MoveToSeat, Seated, WaitingFood, Eating, Leaving }

        [SerializeField] NavMeshAgent _agent;
        [SerializeField] float _orderWait = 1.5f;
        [SerializeField] float _eatingTime = 5f;
        SeatManager _seatManager;
        OrderManager _orderManager;
        SeatPoint _seat;
        Transform _counter;
        Transform _exit;
        RestaurantOrder _order;
        FlowState _state;
        float _timer;
        static int _nextId = 1;

        public int CustomerId { get; private set; }
        public bool HasPaid { get; private set; }

        void Awake()
        {
            CustomerId = _nextId++;
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
        }

        public void Initialize(SeatManager seatManager, OrderManager orderManager, Transform counter, Transform exit)
        {
            _seatManager = seatManager;
            _orderManager = orderManager;
            _counter = counter;
            _exit = exit;
            if (_agent != null && _agent.isOnNavMesh && _counter != null &&
                NavMesh.SamplePosition(_counter.position, out var counterHit, 3f, _agent.areaMask) &&
                _agent.SetDestination(counterHit.position))
                _state = FlowState.MoveToCounter;
            else _state = FlowState.FindSeat;
        }

        void Update()
        {
            switch (_state)
            {
                case FlowState.MoveToCounter: if (Arrived()) { _state = FlowState.Pay; _timer = 0f; } break;
                case FlowState.Pay: Pay(); break;
                case FlowState.FindSeat: FindSeat(); break;
                case FlowState.MoveToSeat: CheckSeatArrival(); break;
                case FlowState.Seated: WaitForOrder(); break;
                case FlowState.WaitingFood: WaitForFood(); break;
                case FlowState.Eating: Eat(); break;
                case FlowState.Leaving: if (Arrived()) Destroy(gameObject); break;
            }
        }

        bool Arrived() => _agent != null && _agent.isOnNavMesh && !_agent.pathPending &&
            _agent.pathStatus == NavMeshPathStatus.PathComplete && _agent.remainingDistance <= _agent.stoppingDistance + 0.1f;

        void Pay()
        {
            _timer += Time.deltaTime;
            if (_timer < _orderWait || _orderManager == null) return;
            _order = _orderManager.CreateOrder(CustomerId, "pancake", 1);
            if (_order == null) return;
            GameManager.Instance?.AddGold(100);
            HasPaid = true;
            _state = FlowState.FindSeat;
        }

        void FindSeat()
        {
            if (_agent == null || !_agent.isOnNavMesh) return;
            if (_seatManager == null || !_seatManager.TryReserveSeat(this, out _seat)) return;
            _agent.isStopped = false;
            if (!NavMesh.SamplePosition(_seat.transform.position, out var hit, 2f, _agent.areaMask) ||
                !_agent.SetDestination(hit.position))
            {
                _seatManager.ReleaseSeat(_seat);
                _seat = null;
                return;
            }
            _state = FlowState.MoveToSeat;
        }

        void CheckSeatArrival()
        {
            if (Arrived())
            {
                _agent.isStopped = true;
                _state = FlowState.Seated;
                _timer = 0f;
            }
        }

        void WaitForOrder()
        {
            _timer += Time.deltaTime;
            if (_timer < _orderWait || _orderManager == null) return;
            _state = FlowState.WaitingFood;
            _timer = 0f;
        }

        void WaitForFood()
        {
            _timer += Time.deltaTime;
            if (_order != null && _timer >= _orderWait)
            {
                _order.state = RestaurantOrderState.Served;
                _state = FlowState.Eating;
                _timer = 0f;
            }
        }

        void Eat()
        {
            _timer += Time.deltaTime;
            if (_timer < _eatingTime) return;
            if (_order != null)
            {
                _order.state = RestaurantOrderState.Completed;
                CookingManager.Instance?.RecordSale(_order.recipeId, _order.quantity);
            }
            _seatManager?.ReleaseSeat(_seat);
            _seat = null;
            _state = FlowState.Leaving;
            if (_exit == null || !_agent.isOnNavMesh || !_agent.SetDestination(_exit.position)) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_seatManager != null) _seatManager.ReleaseSeat(_seat);
        }
    }
}
