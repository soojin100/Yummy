
using System.Collections.Generic;
using UnityEngine;

public class KitchenManager : MonoBehaviour
{
    [Header("주문 관리")]
    [SerializeField] private OrderManager orderManager;

    [Header("직원 목록")]
    [SerializeField] private List<EmployeeController> employeeList = new();

    [Header("조리대 목록")]
    [SerializeField] private List<CookingStation> cookingStations = new();

    private readonly Queue<OrderData> cookingQueue = new();
    private readonly HashSet<int> queuedOrderIDs = new();

    private void Update()
    {
        AssignCookingOrders();
        AssignServingOrders();
    }

    public void RequestCooking(OrderData order)
    {
        if (order == null || order.menu == null)
            return;

        if (queuedOrderIDs.Contains(order.orderID))
            return;

        if (order.state != OrderState.WaitingRequest)
            return;

        order.state = OrderState.WaitingCooking;

        cookingQueue.Enqueue(order);
        queuedOrderIDs.Add(order.orderID);

        Debug.Log(
            $"조리 대기열 등록: {order.menu.menuName}"
        );
    }

    // 조리 가능한 주문을 찾아 직원에게 배정
    private void AssignCookingOrders()
    {
        int checkCount = cookingQueue.Count;

        for (int i = 0; i < checkCount; i++)
        {
            OrderData order = cookingQueue.Dequeue();

            if (order == null || order.menu == null)
            {
                if (order != null)
                    queuedOrderIDs.Remove(order.orderID);

                continue;
            }

            EmployeeController employee =
                FindAvailableEmployee(EmployeeJobType.Cooking);

            if (employee == null)
            {
                cookingQueue.Enqueue(order);
                return;
            }

            CookingStation station =
                FindAvailableStation(order.menu.requiredStation);

            if (station == null)
            {
                cookingQueue.Enqueue(order);
                continue;
            }

            if (!station.Reserve(order, employee))
            {
                cookingQueue.Enqueue(order);
                continue;
            }

            if (!employee.AssignCookingOrder(order, station))
            {
                station.CancelReservation(order, employee);
                cookingQueue.Enqueue(order);
                continue;
            }

            queuedOrderIDs.Remove(order.orderID);
            order.state = OrderState.AssignedCooking;
        }
    }

    // 완성된 음식 서빙 배정
    private void AssignServingOrders()
    {
        if (orderManager == null)
            return;

        foreach (OrderData order in orderManager.OrderList)
        {
            if (order == null ||
                order.menu == null ||
                order.state != OrderState.Ready ||
                order.preparedFood == null)
                continue;

            EmployeeController employee =
                FindAvailableEmployee(EmployeeJobType.Serving);

            if (employee == null)
                return;

            CookingStation station = order.sourceStation;

            if (station == null)
                continue;

            if (employee.AssignServingOrder(order, station))
            {
                order.state = OrderState.Serving;

                Debug.Log(
                    $"{employee.name} 서빙 배정: {order.menu.menuName}"
                );
            }
        }
    }

    private EmployeeController FindAvailableEmployee(
        EmployeeJobType requiredJob)
    {
        foreach (EmployeeController employee in employeeList)
        {
            if (employee == null)
                continue;

            if (employee.jobType != requiredJob)
                continue;

            if (employee.IsAvailable)
                return employee;
        }

        return null;
    }

    private CookingStation FindAvailableStation(
        CookingStationType requiredType)
    {
        foreach (CookingStation station in cookingStations)
        {
            if (station == null)
                continue;

            if (station.stationType != requiredType)
                continue;

            if (station.IsAvailable)
                return station;
        }

        return null;
    }
}
