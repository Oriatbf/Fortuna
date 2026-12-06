using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ESC(또는 타이틀의 세팅 버튼 → Open)로 여는 설정 창 (Prefabs/UI/Setting). 열려 있는 동안 게임이 멈춤.
/// 계속하기, 게임 종료, BGM/SFX 볼륨. 볼륨 저장과 믹서 적용은 AudioCaster가 함.
/// 인벤토리가 열려 있으면 ESC는 인벤토리만 닫고, 시간이 멈춘 창(조각 고르기, 보스 처치 연출, 게임 오버)에서는 열리지 않음.
/// </summary>
public class SettingUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [SerializeField] private GameObject canvas;
    [Tooltip("사슬에 매달린 창 (피벗을 위쪽 가운데로 두면 매달린 채 흔들림)")]
    [SerializeField] private RectTransform window;
    [SerializeField] private Button continueButton, quitButton;
    [SerializeField] private Slider bgmSlider, sfxSlider;
    [SerializeField] private Text bgmValue, sfxValue;

    private const float PreviewInterval = 0.15f; // SFX 슬라이더를 끄는 동안 미리듣기 소리 간격

    private float prevTimeScale = 1f;
    private Vector2 windowRest; // 떨어져서 멈출 자리
    private float nextPreview;
    private InventoryManager inventory;

    private void Awake()
    {
        if (window == null) window = (RectTransform)continueButton.transform.parent; // 비워 두면 버튼이 든 창 (설정 창을 다른 씬에 복사해도 동작)
        ChainDrop.HangFromTop(window);
        windowRest = window.anchoredPosition;
        canvas.SetActive(false);
        continueButton.onClick.AddListener(() => SetOpen(false));
        quitButton.onClick.AddListener(Quit);
        bgmSlider.onValueChanged.AddListener(ChangeBgm);
        sfxSlider.onValueChanged.AddListener(ChangeSfx);
    }

    private void Start() => inventory = FindAnyObjectByType<InventoryManager>();

    private void OnDestroy()
    {
        if (IsOpen) Time.timeScale = prevTimeScale; // 열린 채로 씬이 바뀌어도 멈춘 채로 남지 않게
        IsOpen = false;
    }

    private void Update()
    {
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (IsOpen) { SetOpen(false); return; }
        if (T_DebugConsole.IsOpen || Time.timeScale == 0f) return;
        if (inventory != null && inventory.IsOpen) { inventory.Close(); return; }
        SetOpen(true);
    }

    public void Open()
    {
        if (!IsOpen) SetOpen(true);
    }

    // ponytail: 산데비스탄 지속시간은 unscaled라 멈춘 동안에도 흐름. 막으려면 TimeManager가 남은 시간을 직접 세야 함
    private void SetOpen(bool open)
    {
        IsOpen = open;
        canvas.SetActive(open);
        if (open)
        {
            prevTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            ChainDrop.Play(window, windowRest, 2.5f);
            var audio = AudioManager.Inst.GetAudioCaster();
            Show(bgmSlider, bgmValue, audio.BGMVolume);
            Show(sfxSlider, sfxValue, audio.SFXVolume);
            return;
        }
        Time.timeScale = prevTimeScale;
        PlayerPrefs.Save();
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    private static void Show(Slider slider, Text label, float value)
    {
        slider.SetValueWithoutNotify(value);
        ShowPercent(label, value);
    }

    private static void ShowPercent(Text label, float value) => label.text = $"{Mathf.RoundToInt(value * 100f)}%";

    private void ChangeBgm(float value)
    {
        AudioManager.Inst.GetAudioCaster().ChangeBGMVolume(value);
        ShowPercent(bgmValue, value);
    }

    private void ChangeSfx(float value)
    {
        AudioManager.Inst.GetAudioCaster().ChangeSFXVolume(value);
        ShowPercent(sfxValue, value);
        if (Time.unscaledTime < nextPreview) return; // 멈춰 있어 효과음이 안 나니 크기를 들려줌
        nextPreview = Time.unscaledTime + PreviewInterval;
        AudioManager.Inst.PlaySFX("UIClick");
    }

    private static void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
