#if UNITY_EDITOR
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 유니티 UI 버그 우회 (에디터 전용).
/// Domain Reload를 끈 채(Enter Play Mode Options) 프리팹 모드를 열어 둔 상태로 플레이하면, 유니티가 켜진 버튼 목록을 비우는데
/// 프리팹 모드의 버튼은 등록된 줄 알고 남아 있음. 플레이 중에 프리팹 모드를 닫으면 버튼 수가 음수가 되어
/// 그 뒤에 켜지는 모든 버튼/슬라이더에서 IndexOutOfRangeException (게임 오버 창 등).
/// 유니티가 목록을 비운 직후, 남아 있는 버튼을 새 목록에 다시 등록해서 수를 맞춤.
/// </summary>
internal static class SelectableListFix
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] // 유니티의 목록 초기화(AfterAssembliesLoaded) 다음
    private static void Reregister()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        FieldInfo enableCalled = typeof(Selectable).GetField("m_EnableCalled", flags);
        MethodInfo onEnable = typeof(Selectable).GetMethod("OnEnable", flags);
        if (enableCalled == null || onEnable == null) return; // 유니티 버전이 바뀌어 없으면 아무것도 안 함

        foreach (Selectable s in Resources.FindObjectsOfTypeAll<Selectable>())
        {
            if (!(bool)enableCalled.GetValue(s)) continue; // 목록에 없다고 알고 있는 것 (프리팹 에셋, 꺼진 것)
            enableCalled.SetValue(s, false);
            onEnable.Invoke(s, null); // 새 목록에 다시 등록
        }
    }
}
#endif
