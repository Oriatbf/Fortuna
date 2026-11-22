using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;

public class TimeManager : Singleton<TimeManager>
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
