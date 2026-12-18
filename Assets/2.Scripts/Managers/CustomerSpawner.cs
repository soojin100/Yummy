
using UnityEngine;
using System.Collections;

public class CustomerSpawner : MonoBehaviour
{
    [Header("Customer")]
    [SerializeField] private GameObject customerPrefab;
    [SerializeField] private Transform spawnPoint;

    [Header("Manager")]
    [SerializeField] private SeatManager seatManager;
    [SerializeField] private OrderManager orderManager;

    [Header("Spawn Settings")]
    [SerializeField] private float spawnInterval = 5f;
    [SerializeField] private int maxCustomerCount = 4;

    private int currentCustomerCount;

    private void Start()
    {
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
                orderManager
            );

            StartCoroutine(WaitForCustomerExit(customer));
        }
    }

    private IEnumerator WaitForCustomerExit(GameObject customer)
    {
        while (customer != null)
            yield return null;

        currentCustomerCount--;
    }
}
