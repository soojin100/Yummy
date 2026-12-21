using UnityEngine;
using UnityEngine.UI;

public class CustomerFoodOrderUI : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject orderBubble;
    [SerializeField] private Image foodImage;

    [Header("Camera")]
    [SerializeField] private Camera targetCamera;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (orderBubble != null)
            orderBubble.SetActive(false);
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
            return;

        if (orderBubble == null || !orderBubble.activeSelf)
            return;

        // 카메라의 투영 방향에 맞춰 말풍선 회전
        transform.rotation = Quaternion.LookRotation(
            transform.position - targetCamera.transform.position,
            targetCamera.transform.up
        );
    }

    public void ShowOrder(Sprite menuSprite)
    {
        if (orderBubble == null || foodImage == null || menuSprite == null)
            return;

        foodImage.sprite = menuSprite;
        orderBubble.SetActive(true);
    }

    public void HideOrder()
    {
        if (orderBubble != null)
            orderBubble.SetActive(false);
    }
}