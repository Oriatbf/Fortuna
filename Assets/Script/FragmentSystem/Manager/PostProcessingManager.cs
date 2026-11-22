using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public class PostProcessingManager : Singleton<PostProcessingManager>
{
    // ── 자동 생성 ───────────────────────────────────────────
    // 하이어라키에 없어도 게임 시작 시 자동으로 인스턴스를 만든다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstance()
    {
        EnsureInstance();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded; // 이 시점은 게임 시작 때 한 번뿐이라, 씬이 바뀌면 새 씬에도 만들어 줌
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureInstance();

    private static void EnsureInstance()
    {
        if (FindObjectOfType<PostProcessingManager>() != null) return;
        new GameObject(nameof(PostProcessingManager)).AddComponent<PostProcessingManager>();
    }
   
   [SerializeField] private Volume volume; // 씬의 Global Volume

    private Bloom bloom;
    private ChromaticAberration chromaticAberration;
    private ColorAdjustments colorAdjustments;
    private Vignette vignette;
    private float baseVignetteIntensity; // 볼륨에 원래 설정된 값 (피격 효과 뒤 되돌림)
    private Color baseVignetteColor;

    private void Start()
    {
        Camera cam = Camera.main;
        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true;
        
        
        volume = FindObjectOfType<Volume>();
        if (volume == null) return; // 타이틀처럼 볼륨이 없는 씬
        volume.profile.TryGet(out bloom);
        volume.profile.TryGet(out chromaticAberration);
        volume.profile.TryGet(out colorAdjustments);
        // 피격 효과용. 볼륨에 없으면 추가 (profile은 실행 중 복사본이라 에셋은 안 바뀜)
        if (!volume.profile.TryGet(out vignette)) vignette = volume.profile.Add<Vignette>(true);
        baseVignetteIntensity = vignette.intensity.overrideState ? vignette.intensity.value : 0f;
        baseVignetteColor = vignette.color.overrideState ? vignette.color.value : Color.black;
    }

    /// <summary>플레이어 피격: 화면 가장자리가 빨갛게 번쩍였다가 사라짐. 연달아 맞으면 처음부터 다시</summary>
    public void FlashDamage(float intensity = 0.45f, float duration = 0.4f)
    {
        if (vignette == null) return;
        DOTween.Kill(vignette);
        vignette.color.Override(new Color(0.85f, 0f, 0f));
        vignette.intensity.Override(intensity);
        DOTween.To(() => vignette.intensity.value, x => vignette.intensity.value = x, baseVignetteIntensity, duration)
            .SetEase(Ease.OutQuad).SetUpdate(true).SetTarget(vignette) // 시간이 느려져도(산데비스탄) 원래 속도로
            .OnComplete(() => vignette.color.value = baseVignetteColor);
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
