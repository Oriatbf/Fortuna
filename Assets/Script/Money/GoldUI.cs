using UnityEngine;
using TMPro;
public class GoldUI : MonoBehaviour
{
    [Header("UI 연결")]
    public TextMeshProUGUI goldText;
    [Tooltip("골드가 바뀌면 숫자가 새 값까지 굴러가는 시간(초)")]
    [SerializeField] private float countTime = 0.35f;

    private const float PopScale = 1.15f, PopTime = 0.15f; // 바뀔 때 숫자가 살짝 튐

    private GoldManager cachedManager;
    private float shown; // 화면에 보이는 값 (목표까지 따라감)
    private int target;
    private float speed; // 초당 변화량
    private float pop;   // 1 → 0

    private void Start()
    {
        cachedManager = GoldManager.Inst;
        if (cachedManager != null)
        {
            cachedManager.OnGoldChanged += UpdateUI;
            shown = target = cachedManager.CurrentGold; // 처음엔 굴리지 않고 바로
            SetText();
        }
    }

    private void UpdateUI(int currentGold)
    {
        target = currentGold;
        speed = Mathf.Abs(target - shown) / countTime;
        pop = 1f;
    }

    private void Update()
    {
        if (goldText == null) return;
        if (shown != target)
        {
            shown = Mathf.MoveTowards(shown, target, speed * Time.unscaledDeltaTime); // 상점·고르기 창에서 시간이 멈춰도 굴러감
            SetText();
        }
        pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime / PopTime);
        goldText.transform.localScale = Vector3.one * Mathf.Lerp(1f, PopScale, pop);
    }

    private void SetText()
    {
        if (goldText != null) goldText.text = Mathf.RoundToInt(shown).ToString("N0");
    }

    private void OnDestroy()
    {
        if (cachedManager != null)
        {
            cachedManager.OnGoldChanged -= UpdateUI;
        }
    }
}
