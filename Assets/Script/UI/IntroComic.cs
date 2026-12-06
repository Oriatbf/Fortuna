using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 타이틀 화면 + 4컷 만화 연출 (TitleScnee의 Canvas에 붙음).
/// 게임 시작을 누르면 화면이 어두워진 뒤 만화가 시작됨.
/// 칸이 읽는 순서대로 하나씩 툭 내려앉듯 나타나고, 나타난 칸의 그림은 칸 안에서 천천히 확대됨.
/// impactPanel 칸(구슬이 깨지는 칸)은 나타날 때 번쩍이며 흔들림.
/// 클릭/아무 키: 다음 칸을 바로 보여 줌. 다 본 뒤 한 번 더 누르면 화면이 어두워지며 nextScene으로.
/// </summary>
public class IntroComic : MonoBehaviour
{
    [Header("타이틀 화면")]
    [SerializeField] private GameObject titleScreen;
    [SerializeField] private Button startButton;

    [Header("4컷 만화")]
    [Tooltip("읽는 순서대로 (왼쪽 위 → 오른쪽 위 → 왼쪽 아래 → 오른쪽 아래)")]
    [SerializeField] private Image[] panels;
    [Tooltip("만화가 끝나고 넘어갈 씬 (File > Build Profiles의 씬 목록에 있어야 함)")]
    [SerializeField] private string nextScene = "MainScene";
    [Tooltip("다음 칸이 나오기까지 (누르면 바로)")]
    [SerializeField] private float panelInterval = 2.5f;
    [Tooltip("나타날 때 번쩍이며 흔들리는 칸 번호 (0부터). -1이면 없음")]
    [SerializeField] private int impactPanel = 1;

    private const float StartDelay = 0.5f;  // 첫 칸이 나오기 전 검은 화면
    internal const float PopTime = 0.45f;     // 칸이 나타나는 시간
    private const float PopScale = 1.12f;   // 이 크기에서 제자리로 내려앉음
    private const float DriftScale = 1.08f; // 칸 안 그림이 천천히 커지는 끝 크기
    private const float DriftTime = 10f;
    internal const float FadeTime = 0.8f;   // 끝날 때 어두워지는 시간

    private CanvasGroup[] frames;

    private IEnumerator Start()
    {
        frames = new CanvasGroup[panels.Length];
        for (int i = 0; i < panels.Length; i++) frames[i] = Frame(panels[i]);
        Text prompt = Prompt(transform, "클릭하여 시작");
        Image fade = Overlay(transform, "Fade", new Color(0f, 0f, 0f, 0f)); // 맨 위

        bool started = false;
        startButton.onClick.AddListener(() => started = true);
        yield return new WaitUntil(() => started);
        yield return fade.DOFade(1f, FadeTime).WaitForCompletion();
        titleScreen.SetActive(false);
        fade.color = new Color(0f, 0f, 0f, 0f); // 칸이 아직 투명해서 화면은 검은 채로 이어짐

        yield return WaitOrPress(StartDelay);
        for (int i = 0; i < frames.Length; i++)
        {
            Show(i);
            yield return WaitOrPress(i < frames.Length - 1 ? panelInterval : PopTime);
        }

        prompt.DOFade(1f, 0.5f).SetLink(prompt.gameObject).OnComplete(() => prompt.DOFade(0.25f, 0.8f).SetLoops(-1, LoopType.Yoyo).SetLink(prompt.gameObject));
        yield return WaitOrPress(float.PositiveInfinity);

        yield return fade.DOFade(1f, FadeTime).WaitForCompletion();
        DOTween.KillAll(); // 깜빡이는 글자 같은 무한 트윈이 씬이 바뀐 뒤에 남지 않게
        SceneManager.LoadScene(nextScene);
    }

    private void Show(int i) => Pop(frames[i], panels[i], i == impactPanel);

    // 칸 하나가 툭 내려앉듯 나타남. impact면 번쩍이며 흔들림 (EndingComic도 씀. 게임이 멈춰 있어도 돌게 SetUpdate)
    internal static void Pop(CanvasGroup frame, Image panel, bool impact)
    {
        var rt = (RectTransform)frame.transform;
        // SetLink: 만화가 끝나 칸이 지워지면 트윈도 같이 멈춤 (안 그러면 10초짜리 확대가 지워진 그림을 건드려 오류)
        frame.DOFade(1f, PopTime * 0.5f).SetUpdate(true).SetLink(frame.gameObject);
        rt.localScale = Vector3.one * PopScale;
        rt.DOScale(1f, PopTime).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(rt.gameObject);
        panel.rectTransform.DOScale(DriftScale, DriftTime).SetEase(Ease.OutSine).SetUpdate(true).SetLink(panel.gameObject);
        if (!impact) return;

        Overlay(rt, "Flash", Color.white).DOFade(0f, 0.5f).SetEase(Ease.InQuad).SetUpdate(true).SetLink(rt.gameObject);
        rt.DOShakeAnchorPos(0.5f, 25f, 30).SetDelay(PopTime * 0.5f).SetUpdate(true).SetLink(rt.gameObject);
    }

    // time초 기다림. 그 전에 클릭/아무 키를 누르면 바로 끝
    // (먼저 한 프레임 쉼: 앞 대기를 끝낸 그 누름이 이번 대기까지 끝내지 않게)
    internal static IEnumerator WaitOrPress(float time)
    {
        yield return null;
        for (float t = 0f; t < time && !Input.anyKeyDown; t += Time.unscaledDeltaTime) yield return null;
    }

    // 그림을 마스크 칸 안에 넣음: 칸 크기는 그대로, 안의 그림만 커지게. 칸 투명도는 CanvasGroup
    internal static CanvasGroup Frame(Image panel)
    {
        RectTransform src = panel.rectTransform;
        var frame = new GameObject(panel.name + " Frame", typeof(RectTransform), typeof(RectMask2D), typeof(CanvasGroup))
            .GetComponent<RectTransform>();
        frame.SetParent(src.parent, false);
        frame.SetSiblingIndex(src.GetSiblingIndex());
        frame.anchorMin = src.anchorMin;
        frame.anchorMax = src.anchorMax;
        frame.pivot = src.pivot;
        frame.anchoredPosition = src.anchoredPosition;
        frame.sizeDelta = src.sizeDelta;
        src.SetParent(frame, false);
        Stretch(src);
        var group = frame.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        return group;
    }

    internal static Text Prompt(Transform parent, string label)
    {
        var text = new GameObject("Prompt", typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        text.transform.SetParent(parent, false);
        RectTransform rt = text.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.75f, 0f); // 마지막 칸 아래쪽 가운데
        rt.anchoredPosition = new Vector2(0f, 60f);
        rt.sizeDelta = new Vector2(600f, 60f);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // 한글은 OS 글꼴로 대체돼서 보임
        text.fontSize = 36;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = label;
        text.color = new Color(1f, 1f, 1f, 0f);
        text.raycastTarget = false;
        var outline = text.GetComponent<Outline>();
        outline.effectColor = Color.black;
        outline.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    internal static Image Overlay(Transform parent, string name, Color color)
    {
        var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(parent, false);
        Stretch(img.rectTransform);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    internal static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
