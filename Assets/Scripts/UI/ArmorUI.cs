using TMPro;
using UnityEngine;

public class ArmorUI : MonoBehaviour
{
    public TMP_Text armorText;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    public void UpdateArmor(int currentArmor)
    {
        armorText.text = currentArmor.ToString();
    }
}
