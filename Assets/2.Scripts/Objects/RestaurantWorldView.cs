using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public sealed class RestaurantWorldView : MonoBehaviour
    {
        [SerializeField] Transform _customerRoot;
        [SerializeField] Transform _staffRoot;
        readonly Dictionary<Customer, GameObject> _guests = new();
        bool _subscribed;

        void OnEnable()
        {
            Subscribe();
        }

        void Start()
        {
            Subscribe();
        }

        void OnDisable()
        {
            if (!_subscribed || RestaurantManager.Instance == null) return;
            RestaurantManager.Instance.OnCustomerArrived -= SpawnGuest;
            RestaurantManager.Instance.OnCustomerServed -= RemoveGuest;
            _subscribed = false;
        }

        void Subscribe()
        {
            if (_subscribed || RestaurantManager.Instance == null) return;
            RestaurantManager.Instance.OnCustomerArrived += SpawnGuest;
            RestaurantManager.Instance.OnCustomerServed += RemoveGuest;
            _subscribed = true;
        }

        void SpawnGuest(Customer customer)
        {
            if (customer == null || _guests.ContainsKey(customer)) return;
            CreateGuest(customer.name, customer);
        }

        void RemoveGuest(Customer customer)
        {
            if (customer == null || !_guests.TryGetValue(customer, out var guest)) return;
            _guests.Remove(customer);
            Destroy(guest);
        }

        void CreateGuest(string displayName, Customer customer)
        {
            if (_guests.Count >= 6 || customer == null) return;

            var guest = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            guest.name = string.IsNullOrEmpty(displayName) ? $"Guest_{_guests.Count + 1}" : displayName;
            guest.transform.SetParent(_customerRoot != null ? _customerRoot : transform, false);
            guest.transform.localPosition = GetGuestPosition(_guests.Count);
            guest.transform.localScale = new Vector3(0.45f, 0.75f, 0.45f);
            _guests.Add(customer, guest);
        }

        Vector3 GetGuestPosition(int index)
        {
            if (index < 3)
                return new Vector3((index - 1) * 0.8f, 0.75f, -1.6f);

            return new Vector3((index - 3) * 1.2f - 0.6f, 0.75f, 0.8f);
        }

        Vector3 GetRolePosition(EmployeeRole role)
        {
            switch (role)
            {
                case EmployeeRole.Cook: return new Vector3(-1.4f, 0.8f, 2.2f);
                case EmployeeRole.Server: return new Vector3(0f, 0.8f, 1.8f);
                case EmployeeRole.Cleaner: return new Vector3(2.4f, 0.8f, 0.1f);
                case EmployeeRole.Guard: return new Vector3(3.4f, 0.8f, 2.1f);
                default: return Vector3.zero;
            }
        }
    }
}
