using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;

namespace RainbowBridge
{
    public sealed class CustomerSpawner : MonoBehaviour
    {
        [SerializeField] GameObject _customerPrefab;
        [SerializeField] Transform _spawnPoint;
        [SerializeField] Transform _counter;
        [SerializeField] SeatManager _seatManager;
        [SerializeField] OrderManager _orderManager;
        [SerializeField] float _spawnInterval = 5f;
        [SerializeField] int _maxCustomerCount = 4;
        int _currentCustomerCount;
        CustomerController _customerAtCounter;

        void Start()
        {
            if (_counter == null)
            {
                var counter = GameObject.Find("CheckoutCounter");
                if (counter != null) _counter = counter.transform;
            }
            if (!NavMesh.SamplePosition(_spawnPoint != null ? _spawnPoint.position : transform.position, out _, 1f, NavMesh.AllAreas))
            {
                var surface = gameObject.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.All;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
            }
            StartCoroutine(SpawnLoop());
        }

        IEnumerator SpawnLoop()
        {
            while (true)
            {
                yield return new WaitForSeconds(_spawnInterval);
                if (_customerAtCounter != null && !_customerAtCounter.HasPaid) continue;
                if (_currentCustomerCount >= _maxCustomerCount || _spawnPoint == null) continue;
                if (!NavMesh.SamplePosition(_spawnPoint.position, out var hit, 2f, NavMesh.AllAreas)) continue;
                var customer = _customerPrefab != null
                    ? Instantiate(_customerPrefab, hit.position, _spawnPoint.rotation)
                    : CreatePrototypeCustomer(hit.position);
                var controller = customer.GetComponent<CustomerController>();
                if (controller == null)
                {
                    Destroy(customer);
                    continue;
                }
                _currentCustomerCount++;
                _customerAtCounter = controller;
                controller.Initialize(_seatManager, _orderManager, _counter, _spawnPoint);
                StartCoroutine(TrackCustomer(customer));
            }
        }

        GameObject CreatePrototypeCustomer(Vector3 position)
        {
            var customer = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            customer.name = "CustomerRuntime";
            customer.transform.SetPositionAndRotation(position, _spawnPoint.rotation);
            customer.AddComponent<NavMeshAgent>();
            customer.AddComponent<CustomerController>();
            return customer;
        }

        IEnumerator TrackCustomer(GameObject customer)
        {
            while (customer != null) yield return null;
            _currentCustomerCount--;
        }
    }
}
