using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 위쪽 가운데 룬 문장 콤보. 살아 있는 공 중 가장 높은 콤보를 문장 가운데 숫자로 보여 줌.
/// 기록이 오르면 숫자가 쾅 박히며 흔들리고 불씨가 튐. 콤보가 높을수록 문장이 빨리 돌고 강하게 빛남.
/// 공이 모두 사라지면 잠깐 남았다가 흐려지며 사라짐. 화면 UI라 카메라가 흔들려도 그대로.
/// 처음 Report할 때 자동으로 만들어지니 씬에 따로 둘 필요 없음.
/// 그림: Resources/UI/ComboSeal*, ComboSpark / 글꼴: Resources/Fonts/CinzelDecorative SDF
/// 사용: ComboDisplay.Report(공, 콤보) / ComboDisplay.ColorFor(콤보)
/// </summary>
public class ComboDisplay : MonoBehaviour
{
    private const int MaxColorCombo = 10;               // 이 콤보에서 가장 진한 빨강, 가장 강한 빛
    private const float SealSize = 230f;                // 문장 지름 (1920x1080 기준 px)
    private const float TopOffset = 145f;               // 화면 위에서 문장 가운데까지 (px)
    private const float NumberSize = 92f, LabelSize = 21f;
    private const float SlamScale = 2f, SlamTime = 0.22f;   // 숫자가 크게 나타났다가 박히는 연출
    private const float ShakeTime = 0.3f, ShakePx = 9f;
    private const float HoldTime = 1f, FadeTime = 0.5f; // 공이 다 사라진 뒤 남아 있는 시간, 흐려지는 시간
    private const int SparkPool = 28;

    private static ComboDisplay inst;
    private CanvasGroup group;
    private RectTransform badge, outer, inner;
    private Image outerImg, innerImg, glowImg;
    private TextMeshProUGUI number, label;
    private Material numberMat;
    private readonly Dictionary<Ball, int> live = new(); // 튕긴 적 있는 살아 있는 공 → 콤보
    private int shown;   // 지금 보여 주는 콤보
    private float slam;  // 1 → 0 (숫자 박힘)
    private float shake; // 1 → 0
    private float idle;  // 살아 있는 공이 하나도 없던 시간

    private struct Spark { public RectTransform rt; public Image img; public Vector2 vel; public float life, maxLife, size; }
    private readonly Spark[] sparks = new Spark[SparkPool];
    private int nextSpark;

    /// <summary>흰색 → 노랑 → 빨강 (부딪힘 이펙트 색도 이걸 씀)</summary>
    public static Color ColorFor(int combo)
    {
        float t = Mathf.Clamp01((float)combo / MaxColorCombo);
        return t < 0.5f ? Color.Lerp(UITheme.Text, UITheme.Gold, t * 2f)
                        : Color.Lerp(UITheme.Gold, UITheme.Crimson, (t - 0.5f) * 2f);
    }

    /// <summary>공이 튕길 때 호출. 지금 최고 기록 이상이면 숫자 갱신 + 박힘, 오른 거면 불씨까지</summary>
    public static void Report(Ball ball, int combo)
    {
        if (inst == null) inst = Create();
        inst.live[ball] = combo;
        if (combo < inst.shown) return; // 다른 공이 더 높은 콤보 중이면 그대로
        if (combo > inst.shown) inst.Burst(combo);
        inst.Show(combo);
        inst.slam = 1f;
        inst.shake = 1f;
    }

    private void Show(int combo)
    {
        shown = combo;
        number.text = combo.ToString();
        Color c = ColorFor(combo);
        number.colorGradient = new VertexGradient(UITheme.Text, UITheme.Text, c, c); // 위는 뼈빛, 아래로 갈수록 콤보 색
        float t = Heat;
        numberMat.SetColor(ShaderUtilities.ID_GlowColor, new Color(c.r, c.g, c.b, 0.35f + 0.5f * t));
        numberMat.SetFloat(ShaderUtilities.ID_GlowOuter, 0.25f + 0.45f * t);
    }

    private float Heat => Mathf.Clamp01((float)shown / MaxColorCombo); // 0 ~ 1: 콤보가 높을수록 뜨거움

    private void Update()
    {
        float dt = Time.unscaledDeltaTime; // 시간이 느려져도(산데비스탄, 고르기 창) 원래 속도로

        // 사라진 공은 빼고, 남은 공 중 최고 콤보 (최고 기록 공이 사라지면 숫자가 그다음 공으로 내려감)
        foreach (var dead in live.Keys.Where(b => b == null).ToList()) live.Remove(dead);
        if (live.Count > 0)
        {
            idle = 0f;
            int best = live.Values.Max();
            if (best != shown) Show(best);
        }
        else idle += dt;

        float t = Heat;
        Color c = ColorFor(shown);
        slam = Mathf.Max(0f, slam - dt / SlamTime);
        shake = Mathf.Max(0f, shake - dt / ShakeTime);

        // 문장: 바깥 룬 띠와 안쪽 눈금이 서로 반대로 돌고, 콤보가 높을수록 빠름
        outer.Rotate(0f, 0f, -(8f + 40f * t) * dt);
        inner.Rotate(0f, 0f, (14f + 60f * t) * dt);
        outerImg.color = Color.Lerp(UITheme.Gold, c, 0.6f);
        innerImg.color = new Color(UITheme.Crimson.r, UITheme.Crimson.g, UITheme.Crimson.b, 0.55f + 0.3f * t);
        float breathe = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * (2f + 4f * t)); // 은은한 맥동
        glowImg.color = new Color(c.r, c.g, c.b, Mathf.Clamp01((0.12f + 0.33f * t) * breathe + slam * 0.5f));

        // 숫자: 크게 나타나서 쾅 박힘 (제곱이라 처음에 빨리 줄어듦), 문장 전체는 살짝 부풂 + 흔들림
        number.transform.localScale = Vector3.one * (1f + (SlamScale - 1f) * slam * slam);
        badge.localScale = Vector3.one * (1f + 0.08f * slam);
        badge.anchoredPosition = new Vector2(0f, -TopOffset) + Random.insideUnitCircle * (ShakePx * shake * shake * (0.5f + t));

        UpdateSparks(dt);

        group.alpha = 1f - Mathf.Clamp01((idle - HoldTime) / FadeTime);
        if (group.alpha <= 0f) shown = 0; // 다 사라졌으면 다음 발사는 처음부터
    }

    // 문장 가운데서 불씨가 사방으로 튐. 콤보가 높을수록 많이
    private void Burst(int combo)
    {
        Color c = ColorFor(combo);
        int count = 6 + Mathf.Min(combo, MaxColorCombo);
        for (int i = 0; i < count; i++)
        {
            ref Spark s = ref sparks[nextSpark];
            nextSpark = (nextSpark + 1) % SparkPool; // 다 쓰고 있으면 가장 오래된 것부터 다시 씀
            float ang = Random.value * Mathf.PI * 2f;
            s.vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(260f, 620f);
            s.maxLife = s.life = Random.Range(0.35f, 0.7f);
            s.size = Random.Range(9f, 20f);
            s.rt.anchoredPosition = s.vel.normalized * (SealSize * 0.2f);
            s.img.color = Color.Lerp(UITheme.Gold, c, Random.value);
            s.rt.gameObject.SetActive(true);
        }
    }

    private void UpdateSparks(float dt)
    {
        for (int i = 0; i < SparkPool; i++)
        {
            ref Spark s = ref sparks[i];
            if (s.life <= 0f) continue;
            s.life -= dt;
            if (s.life <= 0f) { s.rt.gameObject.SetActive(false); continue; }
            s.vel *= Mathf.Exp(-4f * dt);          // 공기 저항으로 점점 느려짐
            s.vel.y -= 300f * dt;                  // 살짝 떨어짐
            s.rt.anchoredPosition += s.vel * dt;
            float k = s.life / s.maxLife;
            s.rt.sizeDelta = Vector2.one * (s.size * (0.4f + 0.6f * k));
            Color col = s.img.color;
            col.a = k;
            s.img.color = col;
        }
    }

    private static ComboDisplay Create()
    {
        var go = new GameObject("ComboDisplay", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)); // GraphicRaycaster 없음: 클릭을 막지 않음
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // 해상도가 달라도 같은 비율
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var d = go.AddComponent<ComboDisplay>();
        d.group = go.GetComponent<CanvasGroup>();
        d.group.blocksRaycasts = false;
        d.group.interactable = false;

        d.badge = NewRect("Badge", go.transform, Vector2.one * SealSize);
        d.badge.anchorMin = d.badge.anchorMax = new Vector2(0.5f, 1f); // 화면 위쪽 가운데
        d.badge.anchoredPosition = new Vector2(0f, -TopOffset);

        // 뒤에서부터: 어두운 뒤판 → 빛 번짐 → 안쪽 눈금 → 바깥 룬 띠 → 불씨 → 숫자 → COMBO
        NewImage("Back", d.badge, "UI/ComboSealBack", SealSize * 1.05f).color = new Color(0.03f, 0f, 0.02f, 0.92f); // 밝은 벽 위에서도 문장이 보이게
        d.glowImg = NewImage("Glow", d.badge, "UI/ComboSealGlow", SealSize * 1.15f);
        d.innerImg = NewImage("Inner", d.badge, "UI/ComboSealInner", SealSize);
        d.outerImg = NewImage("Outer", d.badge, "UI/ComboSealOuter", SealSize);
        d.inner = d.innerImg.rectTransform;
        d.outer = d.outerImg.rectTransform;

        Sprite spark = Resources.Load<Sprite>("UI/ComboSpark");
        for (int i = 0; i < SparkPool; i++)
        {
            var img = NewImage("Spark", d.badge, null, 12f);
            img.sprite = spark;
            img.gameObject.SetActive(false);
            d.sparks[i] = new Spark { rt = img.rectTransform, img = img };
        }

        var font = Resources.Load<TMP_FontAsset>("Fonts/CinzelDecorative SDF"); // 없으면 TMP 기본 글꼴
        d.number = NewText("Number", d.badge, font, NumberSize, new Vector2(0f, 8f));
        d.number.enableVertexGradient = true;
        d.numberMat = d.number.fontMaterial; // 이 글자만의 머티리얼 (빛 세기를 콤보마다 바꿈)
        d.numberMat.EnableKeyword(ShaderUtilities.Keyword_Glow);
        d.numberMat.SetFloat(ShaderUtilities.ID_GlowPower, 0.6f);
        d.numberMat.EnableKeyword(ShaderUtilities.Keyword_Underlay); // 밝은 바닥 위에서도 읽히게 뒤에 어두운 그림자
        d.numberMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.8f));
        d.numberMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.5f);
        d.numberMat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.3f);
        d.number.outlineWidth = 0.18f;
        d.number.outlineColor = new Color32(30, 4, 10, 255);

        d.label = NewText("Label", d.badge, font, LabelSize, new Vector2(0f, -56f));
        d.label.text = "COMBO";
        d.label.characterSpacing = 18f;
        d.label.color = new Color(UITheme.Text.r, UITheme.Text.g, UITheme.Text.b, 0.85f);
        d.label.outlineWidth = 0.25f;
        d.label.outlineColor = new Color32(20, 3, 8, 230);
        return d;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        return rt;
    }

    private static Image NewImage(string name, Transform parent, string sprite, float size)
    {
        var img = NewRect(name, parent, Vector2.one * size).gameObject.AddComponent<Image>();
        if (sprite != null) img.sprite = Resources.Load<Sprite>(sprite);
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, float size, Vector2 pos)
    {
        var text = NewRect(name, parent, new Vector2(SealSize * 1.5f, size * 1.4f)).gameObject.AddComponent<TextMeshProUGUI>();
        text.rectTransform.anchoredPosition = pos;
        if (font != null) text.font = font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
