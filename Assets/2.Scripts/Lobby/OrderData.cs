using System;
using UnityEngine;

public enum OrderState
{
    WaitingCooking, // 요리 대기
    Cooking,        // 요리 중
    Ready,          // 요리 완성
    Serving,        // 서빙 중
    Served,         // 서빙 완료
    Completed,      // 주문 완료
    Cancelled       // 주문 취소
}

[Serializable]
public class OrderData
{
    public int orderID;
    public int customerID;

    public MenuData menu;
    public int quantity;

    public OrderState state;

    public int TotalPrice
    {
        get
        {
            if (menu == null)
                return 0;

            return menu.price * quantity;
        }
    }

    public OrderData(
        int id,
        int customer,
        MenuData menuData,
        int count)
    {
        orderID = id;
        customerID = customer;
        menu = menuData;
        quantity = count;
        state = OrderState.WaitingCooking;
    }
}
