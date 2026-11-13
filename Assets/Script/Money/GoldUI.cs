using UnityEngine;
using TMPro; 
public class GoldUI : MonoBehaviour
{
    [Header("UI 연결")]
    public TextMeshProUGUI goldText; 
    
    private GoldManager cachedManager;

    private void Start()
    {
        cachedManager = GoldManager.Inst;
        if (cachedManager != null)
        {
            cachedManager.OnGoldChanged += UpdateUI;
            UpdateUI(cachedManager.CurrentGold);
        }
    }

    private void UpdateUI(int currentGold)
    {
        if (goldText != null)
        {
            goldText.text = currentGold.ToString("N0"); 
        }
    }

    private void OnDestroy()
    {
        if (cachedManager != null)
        {
            cachedManager.OnGoldChanged -= UpdateUI;
        }
    }
}