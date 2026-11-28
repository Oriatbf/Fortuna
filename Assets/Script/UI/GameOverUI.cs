using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 게임 오버 창 (Resources/GameOverCanvas 프리팹). 플레이어가 죽으면 PlayerHealth가 Show()로 띄움.
/// 쓰러지는 걸 잠깐 보여 준 뒤 게임을 멈추고 창이 떠오름. 다시 하기 = 지금 씬 처음부터, 타이틀로 = 타이틀 씬.
/// 그림/배치는 프리팹에서 고침.
/// </summary>
public class GameOverUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    private const string TitleScene = "TitleScnee";
    private const float ShowDelay = 1f;  // 죽고 나서 창이 뜨기까지 (실제 시간)
    private const float FadeTime = 0.6f;

    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform window;
    [SerializeField] private Text stats;
    [SerializeField] private Button retryButton, titleButton;

    public static void Show()
    {
        if (IsOpen) return;
        Instantiate(Resources.Load<GameOverUI>("GameOverCanvas"));
    }

    private Vector2 windowRest;

    private void Awake()
    {
        IsOpen = true;
        windowRest = window.anchoredPosition;
        window.anchoredPosition += Vector2.up * 2000f; // 떨어지기 전엔 화면 밖
        group.alpha = 0f;
        group.blocksRaycasts = false; // 뜨기 전엔 클릭을 막지 않음
        retryButton.onClick.AddListener(() => Load(SceneManager.GetActiveScene().name));
        titleButton.onClick.AddListener(() => Load(TitleScene));
        stats.text = Stats();
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(ShowDelay);
        Time.timeScale = 0f; // 적과 공을 멈춤
        group.blocksRaycasts = true;
        group.DOFade(1f, FadeTime).SetUpdate(true).SetLink(gameObject);
        ChainDrop.Play(window, windowRest, 2.5f);
    }

    private void OnDestroy() => IsOpen = false;

    // 맵이 있으면 스테이지, 골드가 있으면 골드 (없는 씬에선 빼고 보여 줌)
    private static string Stats()
    {
        var parts = new List<string>();
        var map = FindAnyObjectByType<MapGenerator>();
        if (map != null) parts.Add($"스테이지 {map.currentStage}");
        var gold = FindAnyObjectByType<GoldManager>();
        if (gold != null) parts.Add($"골드 {gold.CurrentGold}");
        return string.Join("  ·  ", parts);
    }

    private static void Load(string scene)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }
}
