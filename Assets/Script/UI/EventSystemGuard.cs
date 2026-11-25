using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// 씬에 EventSystem이 없으면 만듦. 없으면 UI 버튼/슬라이더 클릭이 전혀 안 됨 (MainScene에 없었음).
/// 씬이 바뀔 때마다 확인. 입력 모듈은 다른 씬과 같은 InputSystemUIInputModule (기본 조작이 자동으로 들어감)
/// </summary>
internal static class EventSystemGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        Ensure();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure();

    private static void Ensure()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null) return;
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }
}
