using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class OrderManager : MonoBehaviour
{
    [Header("Menu List")]
    [SerializeField]
    private List<MenuData> menuList
        = new List<MenuData>();

    private List<OrderData> orderList
        = new List<OrderData>();

    private int nextOrderID = 1;

    // 전체 주문 목록
    public IReadOnlyList<OrderData> OrderList => orderList;

    // 신규 주문 생성
    public OrderData CreateOrder(
        int customerID,
        MenuData menu,
        int quantity)
    {
        if (menu == null || quantity <= 0)
        {
            Debug.LogWarning("잘못된 주문 정보입니다.");
            return null;
        }

        OrderData order = new OrderData(
            nextOrderID++,
            customerID,
            menu,
            quantity
        );

        orderList.Add(order);

        Debug.Log(
            $"주문 생성: {order.orderID} / " +
            $"{menu.menuName} x {quantity}"
        );

        return order;
    }

    // 메뉴 목록에서 랜덤 메뉴 선택
    public MenuData GetRandomMenu()
    {
        if (menuList == null || menuList.Count == 0)
        {
            Debug.LogWarning("등록된 메뉴가 없습니다.");
            return null;
        }

        return menuList[Random.Range(0, menuList.Count)];
    }

    // 특정 상태의 주문 목록 가져오기
    public List<OrderData> GetOrdersByState(OrderState state)
    {
        return orderList
            .Where(order => order.state == state)
            .ToList();
    }

    // 주문 상태 변경
    public void ChangeOrderState(
        int orderID,
        OrderState newState)
    {
        OrderData order = orderList.Find(
            item => item.orderID == orderID
        );

        if (order == null)
        {
            Debug.LogWarning($"주문을 찾을 수 없습니다: {orderID}");
            return;
        }

        order.state = newState;

        Debug.Log(
            $"주문 {orderID} 상태 변경: {newState}"
        );
    }

    // 손님의 주문 가져오기
    public OrderData GetCustomerOrder(int customerID)
    {
        return orderList.Find(
            order => order.customerID == customerID
        );
    }
}
