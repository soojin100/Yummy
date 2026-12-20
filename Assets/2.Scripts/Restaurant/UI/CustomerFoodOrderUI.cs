
using UnityEngine;
using UnityEngine.UI;

public class CustomerFoodOrderUI : MonoBehaviour
{
    [SerializeField] private GameObject orderBubble;
    [SerializeField] private Image foodImage;

    private void Awake()
    {
        if (orderBubble != null)
            orderBubble.SetActive(false);
    }

    public void ShowOrder(Sprite menuSprite)
    {
        if (orderBubble == null || foodImage == null)
            return;

        if (menuSprite == null)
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
