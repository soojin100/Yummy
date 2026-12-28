using System.Collections.Generic;
using UnityEngine;

namespace RainbowBridge
{
    public enum RestaurantOrderState { WaitingCooking, Cooking, Ready, Serving, Served, Completed, Cancelled }

    [System.Serializable]
    public sealed class RestaurantOrder
    {
        public int id;
        public int customerId;
        public string recipeId;
        public int quantity;
        public RestaurantOrderState state;
    }

    public sealed class OrderManager : MonoBehaviour
    {
        readonly List<RestaurantOrder> _orders = new();
        int _nextId = 1;

        public IReadOnlyList<RestaurantOrder> Orders => _orders;

        public RestaurantOrder CreateOrder(int customerId, string recipeId, int quantity)
        {
            if (string.IsNullOrEmpty(recipeId) || quantity <= 0) return null;
            var order = new RestaurantOrder
            {
                id = _nextId++,
                customerId = customerId,
                recipeId = recipeId,
                quantity = quantity,
                state = RestaurantOrderState.WaitingCooking
            };
            _orders.Add(order);
            return order;
        }

        public void ChangeState(int orderId, RestaurantOrderState state)
        {
            var order = _orders.Find(item => item.id == orderId);
            if (order != null) order.state = state;
        }
    }
}
