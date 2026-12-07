using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 승리/패배 4컷 만화. 그림은 Resources/EndingComics 에셋(EndingComicSet), 연출은 타이틀의 IntroComic과 같음.
/// 승리: 보스가 죽을 때 EnemyHealth가 BossDied()를 부름 → 보스(분열한 슬라임은 전부)가 다 죽었고 그게 마지막 챕터(지금 2챕터)의 보스면
///       사망 연출이 끝난 뒤 만화 → 타이틀로. 앞 챕터 보스는 다음 챕터로 가는 출구만 열림 (RoomController).
/// 패배: PlayerHealth.Die가 Defeat()를 부름 → 쓰러지는 걸 잠깐 보여 준 뒤 만화 → 게임 오버 창.
/// 만화가 도는 동안 IsPlaying이라 플레이어 입력이 막힘 (InventoryManager.BlocksPlayerInput).
/// </summary>
public class EndingComic : MonoBehaviour
{
    private const string TitleScene = "TitleScnee";
    private const float PanelInterval = 2.5f;  // 다음 칸이 나오기까지 (누르면 바로)
    private const float DefeatDelay = 1f;      // 쓰러지는 모습을 보여 주는 시간
    private const float BossDeathLimit = 10f;  // 보스 사망 연출을 기다리는 최대 시간
    private static readonly Vector2 PanelSize = new(900f, 506f); // 1920x1080 화면에 2x2
    private const float Gap = 30f;

    public static bool IsPlaying { get; private set; }
    private static bool checking;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() // Domain Reload가 꺼져 있어도, 씬을 다시 시작해도(다시 하기) 처음부터 셈
    {
        IsPlaying = checking = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) checking = false;
    }

    public static void BossDied()
    {
        if (checking || IsPlaying) return;
        checking = true;
        EndingComic c = Spawn();
        c.StartCoroutine(c.CheckBosses());
    }

    public static void Defeat()
    {
        if (IsPlaying) return;
        EndingComic c = Spawn();
        IsPlaying = c.owner = true;
        c.StartCoroutine(c.Play(false));
    }

    // 보스와 상관없이 바로 승리 만화 → 타이틀 (치트 F5)
    public static void Victory()
    {
        if (IsPlaying) return;
        EndingComic c = Spawn();
        IsPlaying = c.owner = true;
        c.StartCoroutine(c.Play(true));
    }

    private static EndingComic Spawn() => new GameObject("EndingComic").AddComponent<EndingComic>();

    // 한 프레임 뒤에 살아 있는 보스가 남았는지 봄 (체력을 공유하는 분신은 같은 프레임에 뒤따라 죽음)
    private IEnumerator CheckBosses()
    {
        yield return null;
        checking = false;
        if (AnyBoss(aliveOnly: true) || !InFinalChapter() || IsPlaying) { Destroy(gameObject); yield break; }

        IsPlaying = owner = true;
        for (float t = 0f; t < BossDeathLimit && AnyBoss(aliveOnly: false); t += Time.unscaledDeltaTime) yield return null; // 사망 연출이 끝나 보스가 사라질 때까지
        yield return Play(true);
    }

    // 마지막 챕터인지: 맵 생성기의 현재 스테이지가 마지막(스테이지 설정 개수, 지금 2)이면.
    // 맵 생성기가 없는 씬(보스 테스트 씬 등)은 보스를 잡으면 바로 엔딩
    private static bool InFinalChapter()
    {
        MapGenerator map = FindAnyObjectByType<MapGenerator>();
        return map == null || map.currentStage >= map.maxStage;
    }

    private static bool AnyBoss(bool aliveOnly)
    {
        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>())
            if (IsBoss(e) && (!aliveOnly || !e.IsDead)) return true;
        return false;
    }

    public static bool IsBoss(EnemyHealth e) =>
        e.GetComponent<BossDeath>() != null || e.GetComponent<SlimeBossController>() != null || e.GetComponent<IntestineBossDirector>() != null;

    private IEnumerator Play(bool victory)
    {
        if (!victory) yield return new WaitForSecondsRealtime(DefeatDelay);
        var set = Resources.Load<EndingComicSet>("EndingComics");
        Texture2D[] pages = victory ? set.victory : set.defeat;

        Transform root = Canvas();
        Image back = IntroComic.Overlay(root, "Back", new Color(0f, 0f, 0f, 0f));
        back.raycastTarget = true; // 뒤의 UI가 눌리지 않게
        yield return back.DOFade(1f, IntroComic.FadeTime).SetUpdate(true).WaitForCompletion();

        var panels = new Image[pages.Length];
        var frames = new CanvasGroup[pages.Length];
        for (int i = 0; i < pages.Length; i++)
        {
            panels[i] = Panel(root, pages[i], i);
            frames[i] = IntroComic.Frame(panels[i]);
        }
        Image fade = IntroComic.Overlay(root, "Fade", new Color(0f, 0f, 0f, 0f));

        yield return IntroComic.WaitOrPress(0.5f);
        int impact = victory ? set.victoryImpact : set.defeatImpact;
        for (int i = 0; i < frames.Length; i++)
        {
            IntroComic.Pop(frames[i], panels[i], i == impact);
            yield return IntroComic.WaitOrPress(i < frames.Length - 1 ? PanelInterval : IntroComic.PopTime);
        }

        Text prompt = IntroComic.Prompt(root, victory ? "클릭하여 타이틀로" : "클릭하여 계속");
        prompt.DOFade(1f, 0.5f).SetUpdate(true).SetLink(gameObject)
              .OnComplete(() => prompt.DOFade(0.25f, 0.8f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(gameObject));
        yield return IntroComic.WaitOrPress(float.PositiveInfinity);

        yield return fade.DOFade(1f, IntroComic.FadeTime).SetUpdate(true).WaitForCompletion();
        if (victory)
        {
            DOTween.KillAll();
            Time.timeScale = 1f;
            SceneManager.LoadScene(TitleScene);
            yield break;
        }
        GameOverUI.Show(); // 게임 오버 창은 만화 아래에서 1초 뒤 뜸 → 만화를 걷어 냄
        root.GetComponent<CanvasGroup>().DOFade(0f, IntroComic.FadeTime).SetUpdate(true).SetDelay(0.3f).SetLink(gameObject)
            .OnComplete(() => Destroy(gameObject));
    }

    private bool owner; // 만화를 트는 쪽 (보스 확인만 하고 지워지는 쪽은 IsPlaying을 건드리지 않음)

    private void OnDestroy() { if (owner) IsPlaying = false; }

    private Transform Canvas()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // 게임 UI와 게임 오버 창보다 위
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        gameObject.AddComponent<CanvasGroup>();
        return transform;
    }

    // 읽는 순서: 왼쪽 위 → 오른쪽 위 → 왼쪽 아래 → 오른쪽 아래
    private static Image Panel(Transform root, Texture2D tex, int i)
    {
        var img = new GameObject("Panel " + (i + 1), typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(root, false);
        img.sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = PanelSize;
        rt.anchoredPosition = new Vector2((i % 2 == 0 ? -1f : 1f) * (PanelSize.x + Gap) / 2f, (i < 2 ? 1f : -1f) * (PanelSize.y + Gap) / 2f);
        return img;
    }
}
