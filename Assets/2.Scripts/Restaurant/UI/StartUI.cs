using UnityEngine;

public class StartUI : MonoBehaviour
{
    [SerializeField] private GameObject loginPopup;

    public void PressToStart()
    {
        GameSceneManager.Instance.LoadScene("RestaurantScene");
    }

    public void OpenLogin()
    {
        loginPopup.SetActive(true);
    }

    public void CloseLogin()
    {
        loginPopup.SetActive(false);
    }
}
