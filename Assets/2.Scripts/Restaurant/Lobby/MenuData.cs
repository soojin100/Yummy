using UnityEngine;

[CreateAssetMenu(fileName = "MenuData", menuName = "Restaurant/Menu Data")]
public class MenuData : ScriptableObject
{
    [Header("Menu Information")]
    public int menuID;
    public string menuName;
    public Sprite menuImage;

    [Header("Price")]
    public int price;

    [Header("Cooking")]
    public float cookingTime = 5f;
}

