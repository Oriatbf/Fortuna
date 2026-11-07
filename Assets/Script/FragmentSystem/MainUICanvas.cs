using TMPro;
using UnityEngine;

public class MainUICanvas : Singleton<MainUICanvas>
{
    [SerializeField] private TextMeshProUGUI coinTxt;
    private int totalCoin = 0;

    public void AddCoin(int value)
    {
        totalCoin += value;
        coinTxt.text = totalCoin.ToString();
    }

}
