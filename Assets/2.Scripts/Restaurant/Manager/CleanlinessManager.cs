
using UnityEngine;

public class CleanlinessManager : MonoBehaviour
{
    [Header("청결도")]
    [SerializeField] private float currentCleanliness = 30f;
    [SerializeField] private float minCleanliness = 0f;
    [SerializeField] private float maxCleanliness = 100f;

    public float CurrentCleanliness => currentCleanliness;

    public string CleanlinessLevel
    {
        get
        {
            if (currentCleanliness >= 90f) return "완벽";
            if (currentCleanliness >= 70f) return "깨끗함";
            if (currentCleanliness >= 50f) return "보통";
            if (currentCleanliness >= 30f) return "약간 더러움";
            return "매우 더러움";
        }
    }

    public void ChangeCleanliness(float amount)
    {
        currentCleanliness = Mathf.Clamp(
            currentCleanliness + amount,
            minCleanliness,
            maxCleanliness
        );
    }

    public void SetCleanliness(float value)
    {
        currentCleanliness = Mathf.Clamp(
            value,
            minCleanliness,
            maxCleanliness
        );
    }
}
