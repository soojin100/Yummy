using UnityEngine;

namespace RainbowBridge
{
    [CreateAssetMenu(fileName = "NewCustomer", menuName = "RainbowBridge/Customer Data")]
    public class CustomerData : ScriptableObject
    {
        public string customerName;
        public int patience = 8;
        public float tipMultiplier = 1.0f;
        public string[] possibleOrders;
    }

    [System.Serializable]
    public class Customer
    {
        public string name;
        public string orderedRecipe;
        public int patience;
        public float tipMultiplier;
        public float satisfaction;
        public CustomerState state;

        public Customer(CustomerData data, string recipeId)
        {
            name = data.customerName;
            orderedRecipe = recipeId;
            patience = data.patience;
            tipMultiplier = data.tipMultiplier;
            satisfaction = 100f;
            state = CustomerState.Arriving;
        }
    }

    public enum CustomerState
    {
        Arriving, Waiting, Eating, Paying, Leaving
    }
}
