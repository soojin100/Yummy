
using System.Collections;
using UnityEngine;

public class CookingStation : MonoBehaviour
{
    [Header("조리대 설정")]
    public CookingStationType stationType;

    [Header("직원 위치")]
    [SerializeField] private Transform cookStandPoint;
    [SerializeField] private Transform foodPickupPoint;

    [Header("음식 위치")]
    [SerializeField] private Transform foodSpawnPoint;

    public Transform CookStandPoint => cookStandPoint;
    public Transform FoodPickupPoint => foodPickupPoint;

    private OrderData currentOrder;
    private EmployeeController currentCook;

    // 조리대에 아직 남아 있는 음식
    private GameObject stationFood;

    // 음식이 완전히 수령되어야 다음 조리 가능
    public bool IsAvailable =>
        currentOrder == null && stationFood == null;

    private void Awake()
    {
        if (cookStandPoint == null)
            cookStandPoint = transform.Find("CookStandPoint");

        if (foodSpawnPoint == null)
            foodSpawnPoint = transform.Find("FoodSpawnPoint");

        if (foodPickupPoint == null)
            foodPickupPoint = transform.Find("FoodPickupPoint");
    }

    // 조리대 예약
    public bool Reserve(OrderData order, EmployeeController cook)
    {
        if (!IsAvailable || order == null || cook == null)
            return false;

        currentOrder = order;
        currentCook = cook;

        // 음식이 생성된 조리대 기록
        order.sourceStation = this;

        return true;
    }

    // 직원이 도착하면 조리 시작
    public bool StartCooking(OrderData order, EmployeeController cook)
    {
        if (currentOrder != order || currentCook != cook)
            return false;

        if (order.menu == null || order.menu.foodPrefab == null)
        {
            Debug.LogError("메뉴 또는 Food Prefab이 설정되지 않았습니다.");
            CancelReservation(order, cook);
            return false;
        }

        if (foodSpawnPoint == null)
        {
            Debug.LogError($"{name}: FoodSpawnPoint가 없습니다.");
            CancelReservation(order, cook);
            return false;
        }

        StartCoroutine(CookingCoroutine(order, cook));

        return true;
    }

    // 조리 진행
    private IEnumerator CookingCoroutine(
        OrderData order,
        EmployeeController cook)
    {
        order.state = OrderState.Cooking;

        Debug.Log($"{name}: {order.menu.menuName} 조리 시작");

        yield return new WaitForSeconds(order.menu.cookingTime);

        if (currentOrder != order)
            yield break;

        stationFood = Instantiate(
            order.menu.foodPrefab,
            foodSpawnPoint.position,
            foodSpawnPoint.rotation
        );

        // 음식은 조리대 위치에 유지
        stationFood.transform.SetParent(foodSpawnPoint, true);

        order.preparedFood = stationFood;
        order.state = OrderState.Ready;

        Debug.Log(
            $"{name}: {order.menu.menuName} 조리 완료. 음식 수령 대기"
        );

        // 조리 직원만 해제한다.
        // currentOrder와 stationFood는 유지한다.
        currentCook = null;

        cook.FinishCooking();
    }

    // 서빙 직원이 음식을 가져갔을 때 호출
    public bool NotifyFoodPickedUp(OrderData order, GameObject food)
    {
        if (order == null || food == null)
            return false;

        if (currentOrder != order || stationFood != food)
            return false;

        stationFood = null;
        currentOrder = null;
        currentCook = null;

        Debug.Log($"{name}: 음식 수령 완료. 다음 조리 가능");

        return true;
    }

    // 조리 예약 취소
    public void CancelReservation(
        OrderData order,
        EmployeeController cook)
    {
        if (currentOrder != order || currentCook != cook)
            return;

        currentOrder = null;
        currentCook = null;
    }
}
