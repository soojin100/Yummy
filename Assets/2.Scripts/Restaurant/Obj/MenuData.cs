using UnityEngine;

[CreateAssetMenu(fileName = "MenuData", menuName = "Restaurant/Menu Data")]
public class MenuData : ScriptableObject
{
    [Header("메뉴 정보")]
    public int menuID;
    public string menuName;
    public Sprite menuImage;
    public int price;

    [Header("조리 정보")]
    public CookingStationType requiredStation;
    public float cookingTime = 5f;
    public GameObject foodPrefab;
}