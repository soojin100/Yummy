using System;
using UnityEngine;

public enum OrderState
{
    WaitingRequest,
    WaitingCooking,
    AssignedCooking,
    Cooking,
    Ready,
    Serving,
    Served,
    Completed,
    Cancelled
}

[Serializable]
public class OrderData
{
    public int orderID;
    public int customerID;

    public MenuData menu;
    public int quantity;

    public OrderState state;

    public CookingStation sourceStation;

    [NonSerialized]
    public GameObject preparedFood;

    public int TotalPrice => menu != null ? menu.price * quantity : 0;

    public OrderData(int id, int customer, MenuData menuData, int count)
    {
        orderID = id;
        customerID = customer;
        menu = menuData;
        quantity = count;
        state = OrderState.WaitingRequest;
    }
}