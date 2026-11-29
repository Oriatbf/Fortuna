using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ScreenFader : MonoBehaviour
{
    private static ScreenFader inst;
    public static ScreenFader Inst
    {
        get
        {
            if (inst == null)
            {
                inst = FindAnyObjectByType<ScreenFader>();
                if (inst == null)
                {
                    GameObject go = new GameObject("ScreenFader");
                    inst = go.AddComponent<ScreenFader>();
                }
            }
            return inst;
        }
    }

    [Header("페이드 시간 설정 (초)")]
    public float fadeOutDuration = 0.22f;
    public float blackHoldDuration = 0.08f;
    public float fadeInDuration = 0.22f;

    public bool IsFading { get; private set; }

    private CanvasGroup canvasGroup;
    private Coroutine currentRoutine;

    private void Awake()
    {
        if (inst != null && inst != this)
        {
            Destroy(gameObject);
            return;
        }

        inst = this;
        DontDestroyOnLoad(gameObject);
        EnsureFadeCanvas();
    }

    private void EnsureFadeCanvas()
    {
        canvasGroup = GetComponentInChildren<CanvasGroup>(true);
        if (canvasGroup != null) return;

        GameObject canvasObj = new GameObject("FadeCanvas");
        canvasObj.transform.SetParent(transform, false);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9999;

        canvasObj.AddComponent<CanvasScaler>();

        GameObject imgObj = new GameObject("FadeImage");
        imgObj.transform.SetParent(canvasObj.transform, false);

        Image img = imgObj.AddComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = false;

        RectTransform rect = img.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        canvasGroup = imgObj.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
    }

    /// <summary>
    /// 화면을 어둡게 만든 뒤 onBlackout 액션을 실행하고 다시 밝게 전환
    /// </summary>
    public void FadeTransition(Action onBlackout, Action onComplete = null)
    {
        EnsureFadeCanvas();

        if (currentRoutine != null)
            StopCoroutine(currentRoutine);

        currentRoutine = StartCoroutine(CoFadeTransition(onBlackout, onComplete));
    }

    private IEnumerator CoFadeTransition(Action onBlackout, Action onComplete)
    {
        IsFading = true;

        // 1. Fade Out (어두워짐)
        yield return CoLerpAlpha(canvasGroup.alpha, 1f, fadeOutDuration);

        // 2. 완전히 어두워진 상태에서 방 활성화/비활성화 및 플레이어 이동 실행
        onBlackout?.Invoke();

        if (blackHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(blackHoldDuration);

        // 3. Fade In (밝아짐)
        yield return CoLerpAlpha(1f, 0f, fadeInDuration);

        IsFading = false;
        currentRoutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator CoLerpAlpha(float from, float to, float duration)
    {
        if (duration <= 0f)
        {
            canvasGroup.alpha = to;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            canvasGroup.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        canvasGroup.alpha = to;
    }
}