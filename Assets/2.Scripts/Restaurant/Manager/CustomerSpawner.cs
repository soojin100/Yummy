
using System.Collections;
using UnityEngine;

public class CustomerSpawner : MonoBehaviour
{
    [Header("손님 생성 설정")]
    [SerializeField] private GameObject customerPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float spawnInterval = 5f;
    [SerializeField] private int maxCustomerCount = 10;

    [Header("매니저 연결")]
    [SerializeField] private SeatManager seatManager;
    [SerializeField] private OrderManager orderManager;
    [SerializeField] private CounterManager counterManager;
    [SerializeField] private KitchenManager kitchenManager;

    private int currentCustomerCount;

    private void Start()
    {
        if (customerPrefab == null)
        {
            Debug.LogError("Customer Prefab이 설정되지 않았습니다.");
            return;
        }

        if (spawnPoint == null)
        {
            Debug.LogError("Spawn Point가 설정되지 않았습니다.");
            return;
        }

        if (seatManager == null ||
            orderManager == null ||
            counterManager == null ||
            kitchenManager == null)
        {
            Debug.LogError("CustomerSpawner의 매니저 연결을 확인하세요.");
            return;
        }

        StartCoroutine(SpawnCustomer());
    }

    private IEnumerator SpawnCustomer()
    {
        while (true)
        {
            yield return new WaitForSeconds(spawnInterval);

            if (currentCustomerCount >= maxCustomerCount)
                continue;

            GameObject customer = Instantiate(
                customerPrefab,
                spawnPoint.position,
                spawnPoint.rotation
            );

            CustomerController controller =
                customer.GetComponent<CustomerController>();

            if (controller == null)
            {
                Debug.LogError("CustomerController가 없습니다.");
                Destroy(customer);
                continue;
            }

            currentCustomerCount++;

            controller.Initialize(
                seatManager,
                orderManager,
                counterManager,
                kitchenManager
            );

            StartCoroutine(WaitForCustomerExit(customer));
        }
    }

    private IEnumerator WaitForCustomerExit(GameObject customer)
    {
        yield return new WaitUntil(() => customer == null);

        currentCustomerCount--;

        if (currentCustomerCount < 0)
            currentCustomerCount = 0;
    }
}
