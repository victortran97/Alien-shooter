using UnityEngine;
using TMPro;

public class HealthUI : MonoBehaviour
{
    public TMP_Text healthText;

    void Start()
    {
        
    }

    public void UpdateHealth(int currentHealth)
    {
        healthText.text = currentHealth.ToString();
        Debug.Log("HP UI: " + currentHealth);
    }
}
