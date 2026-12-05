using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 방을 깼을 때 골드 보상 연출 (다크판타지): 플레이어 머리 위에서 룬 금화가 튀어나와 흩어졌다가
/// 왼쪽 위 골드 표시로 빨려 들어감. 그 위에 "MAX COMBO n" + 큰 "+골드" 글자가 튀어 올랐다 사라짐.
/// 화면 UI라 2.5D 카메라에서도 눕지 않고 똑바로 보임. 처음 Show할 때 자동으로 만들어짐 (씬에 둘 필요 없음)
/// 그림: Resources/UI/GoldRuneCoin, 글꼴: Resources/Fonts/CinzelDecorative SDF
/// 사용: GoldRewardFx.Show(콤보, 골드, 월드 위치)
/// </summary>
public class GoldRewardFx : MonoBehaviour
{
    private const float HeadOffset = 70f;                 // 월드 위치에서 글자까지 위로 (1920x1080 기준 px)
    private const float PopScale = 1.35f, PopTime = 0.2f;
    private const float TextHold = 1.1f, TextFade = 0.45f, TextRise = 30f;
    private const int MinCoins = 3, MaxCoins = 14;
    private const float CoinSize = 34f, Gravity = 1500f;
    private const float BurstTime = 0.5f, FlyTime = 0.45f, FlyStagger = 0.04f;

    private static GoldRewardFx inst;
    private static Sprite glowSprite;
    private RectTransform root;
    private TMP_FontAsset font;
    private Sprite coin;

    public static void Show(int combo, int gold, Vector3 worldPos)
    {
        if (inst == null) inst = Create();
        inst.Play(combo, gold, worldPos);
    }

    private void Play(int combo, int gold, Vector3 worldPos)
    {
        Vector2 start = ToLocal(Camera.main != null ? (Vector2)Camera.main.WorldToScreenPoint(worldPos) : new Vector2(Screen.width, Screen.height) * 0.5f);
        int n = Mathf.Clamp(gold / 2, MinCoins, MaxCoins);
        for (int i = 0; i < n; i++)
            StartCoroutine(Coin(start, i * FlyStagger));
        StartCoroutine(Label(combo, gold, start + Vector2.up * HeadOffset));   // 금화보다 나중에 만들어서 글자가 위에 그려짐
    }

    // "MAX COMBO n" + "+골드": 튀어 오르고, 천천히 떠오르다 흐려짐
    private IEnumerator Label(int combo, int gold, Vector2 at)
    {
        var group = new GameObject("GoldReward", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
        group.SetParent(root, false);
        group.anchoredPosition = at;
        var cg = group.GetComponent<CanvasGroup>();

        var amount = NewText(group, $"+{gold}", 56f, Vector2.zero);
        amount.enableVertexGradient = true;   // 위는 밝은 금, 아래는 짙은 호박색
        amount.colorGradient = new VertexGradient(new Color(1f, 0.93f, 0.62f), new Color(1f, 0.93f, 0.62f),
                                                  new Color(0.86f, 0.5f, 0.16f), new Color(0.86f, 0.5f, 0.16f));
        var title = NewText(group, $"MAX COMBO {combo}", 20f, new Vector2(0f, 40f));
        title.color = new Color(0.86f, 0.62f, 0.5f);
        title.characterSpacing = 8f;

        for (float t = 0f; t < TextHold + TextFade; t += Time.unscaledDeltaTime)
        {
            float pop = Mathf.Clamp01(t / PopTime);
            float s = pop < 1f ? Mathf.Lerp(0.4f, PopScale, pop) : Mathf.Lerp(PopScale, 1f, Mathf.Clamp01((t - PopTime) / PopTime));
            group.localScale = Vector3.one * s;
            group.anchoredPosition = at + Vector2.up * (TextRise * t / (TextHold + TextFade));
            cg.alpha = 1f - Mathf.Clamp01((t - TextHold) / TextFade);
            yield return null;
        }
        Destroy(group.gameObject);
    }

    // 금화 하나: 튀어나와 떨어지며 뒤집히다가 → 골드 표시로 빨려 들어감
    private IEnumerator Coin(Vector2 start, float delay)
    {
        var rt = new GameObject("Coin", typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(root, false);
        float size = CoinSize * Random.Range(0.8f, 1.15f);
        rt.sizeDelta = Vector2.one * size;
        var glow = NewImage(rt, glowSprite, size * 2.2f, new Color(1f, 0.45f, 0.12f, 0.45f));   // 뒤에 붉은 금빛
        var face = NewImage(rt, coin, size, Color.white);

        float ang = Random.Range(-70f, 70f) * Mathf.Deg2Rad;
        Vector2 vel = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * Random.Range(380f, 680f);
        float spin = Random.Range(7f, 12f) * (Random.value < 0.5f ? -1f : 1f);
        Vector2 pos = start;
        float t = 0f;
        rt.anchoredPosition = pos;
        rt.localScale = Vector3.zero;

        // 튀어나옴: 포물선, 동전이 도는 것처럼 가로 크기가 출렁임
        float burst = BurstTime + delay;
        while (t < burst)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            vel.y -= Gravity * dt;
            vel *= 1f - 1.5f * dt;   // 공기 저항: 너무 멀리 안 감
            pos += vel * dt;
            rt.anchoredPosition = pos;
            rt.localScale = new Vector3(Flip(t * spin), 1f, 1f) * Mathf.Clamp01(t / 0.08f);
            yield return null;
        }

        // 빨려 들어감: 골드 표시 쪽으로 휘어지며 가속, 점점 작아짐
        Vector2 from = pos, to = Target(), ctrl = from + new Vector2((from.x - to.x) * 0.25f, 160f);
        for (float f = 0f; f < FlyTime; f += Time.unscaledDeltaTime)
        {
            float k = f / FlyTime, e = k * k;
            rt.anchoredPosition = Vector2.Lerp(Vector2.Lerp(from, ctrl, e), Vector2.Lerp(ctrl, to, e), e);
            rt.localScale = new Vector3(Flip((t + f) * spin * 1.6f), 1f, 1f) * Mathf.Lerp(1f, 0.6f, e);
            glow.color = new Color(1f, 0.55f, 0.15f, Mathf.Lerp(0.45f, 0.8f, e));
            yield return null;
        }
        Destroy(rt.gameObject);
    }

    private static float Flip(float a) => Mathf.Max(0.15f, Mathf.Abs(Mathf.Cos(a)));   // 옆면이 보일 때도 얇은 선으로 남게

    // 왼쪽 위 골드 표시의 금화 그림 위치 (없으면 화면 왼쪽 위)
    private Vector2 Target()
    {
        GoldUI ui = FindAnyObjectByType<GoldUI>();
        Transform icon = ui != null && ui.goldText != null ? ui.goldText.transform.parent.Find("GoldImage") : null;
        if (icon == null && ui != null && ui.goldText != null) icon = ui.goldText.transform;
        if (icon == null) return ToLocal(new Vector2(60f, Screen.height - 60f));
        Canvas c = icon.GetComponentInParent<Canvas>();
        Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
        return ToLocal(RectTransformUtility.WorldToScreenPoint(cam, icon.position));
    }

    private Vector2 ToLocal(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
        return local;
    }

    private TextMeshProUGUI NewText(Transform parent, string s, float size, Vector2 pos)
    {
        var text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.sizeDelta = new Vector2(600f, size * 1.4f);
        text.rectTransform.anchoredPosition = pos;
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        text.text = s;
        // 검붉은 테두리 + 뒤에 번지는 핏빛 그림자 (이 글자만의 머티리얼)
        text.outlineWidth = 0.22f;
        text.outlineColor = new Color32(45, 6, 12, 255);
        var mat = text.fontMaterial;
        mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
        mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.35f, 0.02f, 0.05f, 0.85f));
        mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.7f);
        mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);
        return text;
    }

    private static Image NewImage(Transform parent, Sprite sprite, float size, Color color)
    {
        var img = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
        img.rectTransform.SetParent(parent, false);
        img.rectTransform.sizeDelta = Vector2.one * size;
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static GoldRewardFx Create()
    {
        var go = new GameObject("GoldRewardFx", typeof(Canvas), typeof(CanvasScaler)); // GraphicRaycaster 없음: 클릭을 막지 않음
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var fx = go.AddComponent<GoldRewardFx>();
        fx.root = (RectTransform)go.transform;
        fx.font = Resources.Load<TMP_FontAsset>("Fonts/CinzelDecorative SDF");   // 없으면 TMP 기본 글꼴
        fx.coin = Resources.Load<Sprite>("UI/GoldRuneCoin");
        if (glowSprite == null) glowSprite = MakeGlow();
        return fx;
    }

    // 가운데가 밝고 가장자리로 사라지는 둥근 빛 (금화 뒤 광채)
    private static Sprite MakeGlow()
    {
        const int S = 64;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S, S) * 0.5f) / (S * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
    }
}
