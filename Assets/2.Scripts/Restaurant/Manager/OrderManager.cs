
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class OrderManager : MonoBehaviour
{
    [Header("메뉴 목록")]
    [SerializeField] private List<MenuData> menuList = new List<MenuData>();

    private List<OrderData> orderList = new List<OrderData>();
    private int nextOrderID = 1;

    public IReadOnlyList<OrderData> OrderList => orderList;

    public OrderData CreateOrder(int customerID, MenuData menu, int quantity)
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

        Debug.Log($"주문 생성: 손님 {customerID} / {menu.menuName} x {quantity}");

        return order;
    }

    // 중복되지 않는 메뉴를 무작위로 선택
    public List<MenuData> GetRandomMenus(int count)
    {
        if (menuList == null || menuList.Count == 0)
        {
            Debug.LogWarning("등록된 메뉴가 없습니다.");
            return new List<MenuData>();
        }

        List<MenuData> availableMenus = menuList
            .Where(menu => menu != null)
            .Distinct()
            .OrderBy(menu => Random.value)
            .ToList();

        return availableMenus.Take(count).ToList();
    }

    public MenuData GetRandomMenu()
    {
        if (menuList == null || menuList.Count == 0)
            return null;

        List<MenuData> availableMenus = menuList
            .Where(menu => menu != null)
            .ToList();

        if (availableMenus.Count == 0)
            return null;

        return availableMenus[Random.Range(0, availableMenus.Count)];
    }

    public List<OrderData> GetOrdersByState(OrderState state)
    {
        return orderList
            .Where(order => order.state == state)
            .ToList();
    }

    public void ChangeOrderState(int orderID, OrderState newState)
    {
        OrderData order = orderList.Find(item => item.orderID == orderID);

        if (order == null)
        {
            Debug.LogWarning($"주문을 찾을 수 없습니다: {orderID}");
            return;
        }

        order.state = newState;
    }

    public OrderData GetCustomerOrder(int customerID)
    {
        return orderList.Find(order => order.customerID == customerID);
    }
}
