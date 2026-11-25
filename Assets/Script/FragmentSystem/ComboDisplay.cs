using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 위쪽 가운데 "COMBO n". 살아 있는 공 중 가장 높은 콤보를 크게 보여 주고, 기록이 오를 때마다 톡 튐.
/// 공이 모두 사라지면 잠깐 남았다가 흐려지며 사라짐. 화면 UI라 카메라가 흔들려도 그대로.
/// 처음 Report할 때 자동으로 만들어지니 씬에 따로 둘 필요 없음.
/// 사용: ComboDisplay.Report(공, 콤보) / ComboDisplay.ColorFor(콤보)
/// </summary>
public class ComboDisplay : MonoBehaviour
{
    private const int MaxColorCombo = 10;               // 이 콤보에서 가장 진한 빨강
    private const float FontSize = 80f;                 // 1920x1080 기준
    private const float TopOffset = 110f;               // 화면 위에서 글자 가운데까지 (px)
    private const float PopScale = 1.5f, PopDuration = 0.15f;
    private const float HoldTime = 1f, FadeTime = 0.5f; // 공이 다 사라진 뒤 남아 있는 시간, 흐려지는 시간

    private static ComboDisplay inst;
    private TextMeshProUGUI text;
    private readonly Dictionary<Ball, int> live = new(); // 튕긴 적 있는 살아 있는 공 → 콤보
    private int shown;   // 지금 보여 주는 콤보
    private float pop;   // 1 → 0
    private float idle;  // 살아 있는 공이 하나도 없던 시간

    /// <summary>흰색 → 노랑 → 빨강 (부딪힘 이펙트 색도 이걸 씀)</summary>
    public static Color ColorFor(int combo)
    {
        float t = Mathf.Clamp01((float)combo / MaxColorCombo);
        return t < 0.5f ? Color.Lerp(UITheme.Text, UITheme.Gold, t * 2f)
                        : Color.Lerp(UITheme.Gold, UITheme.Crimson, (t - 0.5f) * 2f);
    }

    /// <summary>공이 튕길 때 호출. 지금 최고 기록 이상이면 숫자 갱신 + 튀기</summary>
    public static void Report(Ball ball, int combo)
    {
        if (inst == null) inst = Create();
        inst.live[ball] = combo;
        if (combo < inst.shown) return; // 다른 공이 더 높은 콤보 중이면 그대로
        inst.Show(combo);
        inst.pop = 1f;
    }

    private void Show(int combo)
    {
        shown = combo;
        text.text = $"COMBO {combo}";
        text.color = ColorFor(combo);
    }

    private void Update()
    {
        // 사라진 공은 빼고, 남은 공 중 최고 콤보 (최고 기록 공이 사라지면 숫자가 그다음 공으로 내려감)
        foreach (var dead in live.Keys.Where(b => b == null).ToList()) live.Remove(dead);
        if (live.Count > 0)
        {
            idle = 0f;
            int best = live.Values.Max();
            if (best != shown) Show(best);
        }
        else idle += Time.unscaledDeltaTime;

        // 시간이 느려져도(산데비스탄, 고르기 창) 원래 속도로
        pop = Mathf.Max(0f, pop - Time.unscaledDeltaTime / PopDuration);
        text.transform.localScale = Vector3.one * Mathf.Lerp(1f, PopScale, pop);
        text.alpha = 1f - Mathf.Clamp01((idle - HoldTime) / FadeTime);
        if (text.alpha <= 0f) shown = 0; // 다 사라졌으면 다음 발사는 처음부터
    }

    private static ComboDisplay Create()
    {
        var go = new GameObject("ComboDisplay", typeof(Canvas), typeof(CanvasScaler)); // GraphicRaycaster 없음: 클릭을 막지 않음
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; // 해상도가 달라도 같은 비율
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var d = go.AddComponent<ComboDisplay>();
        d.text = new GameObject("ComboText").AddComponent<TextMeshProUGUI>();
        var rt = d.text.rectTransform;
        rt.SetParent(go.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); // 화면 위쪽 가운데
        rt.pivot = new Vector2(0.5f, 0.5f);                  // 가운데 기준으로 튀게
        rt.anchoredPosition = new Vector2(0f, -TopOffset);
        rt.sizeDelta = new Vector2(900f, 140f);
        d.text.alignment = TextAlignmentOptions.Center;
        d.text.fontSize = FontSize;
        d.text.fontStyle = FontStyles.Bold;
        d.text.outlineWidth = 0.2f; // 밝은 배경 위에서도 읽히게
        d.text.outlineColor = new Color32(0, 0, 0, 200);
        d.text.raycastTarget = false;
        d.text.text = "";
        return d;
    }
}
