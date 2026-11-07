using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class PostProcessingManager : Singleton<PostProcessingManager>
{
    // ── 자동 생성 ───────────────────────────────────────────
    // 하이어라키에 없어도 게임 시작 시 자동으로 인스턴스를 만든다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstance()
    {
        if (FindObjectOfType<PostProcessingManager>() != null) return;
        new GameObject(nameof(PostProcessingManager)).AddComponent<PostProcessingManager>();
    }
   
   [SerializeField] private Volume volume; // 씬의 Global Volume

    private Bloom bloom;
    private ChromaticAberration chromaticAberration;
    private ColorAdjustments colorAdjustments;

    private void Start()
    {
        volume = FindObjectOfType<Volume>();
        volume.profile.TryGet(out bloom);
        volume.profile.TryGet(out chromaticAberration);
        volume.profile.TryGet(out colorAdjustments);
    }

    public void SetChromaticAberration(float value, float duration = 0)
    {
        if(duration<=0)
            chromaticAberration.intensity.value = value;
        else
        {
            DOTween.To(()=>chromaticAberration.intensity.value, x => chromaticAberration.intensity.value = x, value, duration).SetUpdate(true) ;
        }
    }

    public void SetSaturation(float value, float duration = 0)
    {
        if(duration<=0)
            colorAdjustments.saturation.value = value;
        else
        {
            DOTween.To(()=>colorAdjustments.saturation.value, x => colorAdjustments.saturation.value = x, value, duration).SetUpdate(true) ;
        }
    }

    public void SetHueShift(float value, float duration = 0)
    {
        if(duration<=0)
            colorAdjustments.hueShift.value = value;
        else
        {
            DOTween.To(()=>colorAdjustments.hueShift.value, x => colorAdjustments.hueShift.value = x, value, duration).SetUpdate(true) ;
        }
    }

    public void PingPongHueShift(float duration)
    {
        float original = colorAdjustments.hueShift.value;

        DOVirtual.Float(0f, 1f, duration, t =>
                colorAdjustments.hueShift.value = original + Mathf.Sin(t * 0.5f * Mathf.PI * 2f)*180)
            .SetEase(Ease.Linear).SetUpdate(true) // 사인파가 이미 부드러워서 트윈 자체는 일정한 속도로
            .OnComplete(() => colorAdjustments.hueShift.value = original);
    }
    
    
}
