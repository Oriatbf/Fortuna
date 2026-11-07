using System;
using DG.Tweening;
using UnityEngine;

public class TimeManager : Singleton<TimeManager>
{
    // ── 자동 생성 ───────────────────────────────────────────
    // 하이어라키에 없어도 게임 시작 시 자동으로 인스턴스를 만든다.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateInstance()
    {
        if (FindObjectOfType<TimeManager>() != null) return;
        new GameObject(nameof(TimeManager)).AddComponent<TimeManager>();
    }
    private void Start()
    {
       SetTimeScale(1);
    }

    public void SetTimeScale(float timeScale,float creaseDur = 0)
    {
        if (creaseDur <= 0)
        {
            Time.timeScale = timeScale;
            Time.fixedDeltaTime = 0.02f * timeScale;
        }
        else
        {
            DOTween.To(() => Time.timeScale, x => Time.timeScale = x, timeScale, creaseDur);
            Time.fixedDeltaTime = 0.02f * timeScale;
        }
      
    }
}
