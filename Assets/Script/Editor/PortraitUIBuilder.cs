using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD(HeartCanvas 프리팹) 오른쪽 위에 캐릭터 초상화 칸을 만들어 넣음: 테두리 + 배경 + 초상화.
/// 초상화 애니메이터: 평소 Breath(PortraitBreath.anim, 반복) → Hit 트리거면 Hit(PortraitHit.anim, 한 번) → 끝나면 다시 Breath
/// Tools > Fortuna > 초상화 UI 만들기: 이미 있으면 처음 모양으로 다시 만듦 (프리팹에서 고친 위치/크기는 사라짐)
/// 만든 뒤엔 프리팹을 직접 고치면 됨
/// </summary>
public static class PortraitUIBuilder
{
    private const string CanvasPrefab = "Assets/Prefabs/HeartCanvas.prefab";
    private const string Dir = "Assets/Art/UI/Portrait/";
    private const string ObjectName = "Portrait";

    private static readonly Vector2 PortraitSize = new(300f, 212f); // 초상화 그림 비율(336:237)과 같게
    private const float Border = 5f;
    private const float Margin = 24f;                               // 화면 오른쪽 위에서 떨어진 거리
    private static readonly Color BorderColor = new(0.43f, 0.04f, 0.07f);
    private static readonly Color BackColor = new(0.2f, 0.02f, 0.04f);

    [MenuItem("Tools/Fortuna/초상화 UI 만들기")]
    private static void Build()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitBreath.anim");
        var hitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitHit.anim");
        var first = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "PortraitBreath.png"); // 시트의 첫 스프라이트
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Dir + "PortraitBreath.png"))
            if (o is Sprite s && s.name == "PortraitBreath_0") first = s;
        if (clip == null || hitClip == null || first == null) { Debug.LogError("[PortraitUIBuilder] PortraitBreath.anim / PortraitHit.anim / PortraitBreath.png 를 못 찾음"); return; }

        var controller = BuildController(Dir + "PortraitBreath.controller", clip, hitClip);

        GameObject root = PrefabUtility.LoadPrefabContents(CanvasPrefab);
        try
        {
            var old = root.transform.Find(ObjectName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 테두리 (오른쪽 위 고정)
            var frame = NewImage(ObjectName, root.transform, BorderColor);
            var rt = frame.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-Margin, -Margin);
            rt.sizeDelta = PortraitSize + Vector2.one * (Border * 2f);

            // 안쪽 배경
            var back = NewImage("Back", frame.transform, BackColor);
            Stretch(back.rectTransform, Border);

            // 숨쉬는 초상화
            var face = NewImage("Face", back.transform, Color.white);
            face.sprite = first;
            face.preserveAspect = true;
            Stretch(face.rectTransform, 0f);
            var animator = face.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime; // 시간이 느려지거나 멈춰도(메뉴, 산데비스탄) 계속 숨 쉼
            face.gameObject.AddComponent<PlayerPortrait>();         // 맞으면 Hit 트리거

            PrefabUtility.SaveAsPrefabAsset(root, CanvasPrefab);
            Debug.Log($"[PortraitUIBuilder] {CanvasPrefab} 오른쪽 위에 {ObjectName} 만듦");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // 매번 새로 만듦: Breath(기본, 반복) ←→ Hit(아무 상태에서나 Hit 트리거로, 끝나면 Breath로)
    private static AnimatorController BuildController(string path, AnimationClip breathClip, AnimationClip hitClip)
    {
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter(PlayerPortrait.HitParam, AnimatorControllerParameterType.Trigger);
        var sm = controller.layers[0].stateMachine;

        var breath = sm.AddState("Breath");
        breath.motion = breathClip;
        sm.defaultState = breath;
        var hit = sm.AddState("Hit");
        hit.motion = hitClip;

        var toHit = sm.AddAnyStateTransition(hit);
        toHit.AddCondition(AnimatorConditionMode.If, 0f, PlayerPortrait.HitParam);
        toHit.hasExitTime = false;
        toHit.duration = 0f;
        toHit.canTransitionToSelf = true; // 연달아 맞으면 처음부터

        var back = hit.AddTransition(breath);
        back.hasExitTime = true;
        back.exitTime = 1f;               // 맞는 모션을 끝까지 재생한 뒤
        back.duration = 0f;
        AssetDatabase.SaveAssets(); // 상태/전환을 디스크에 저장 (안 하면 에디터를 다시 켜면 빈 컨트롤러)
        return controller;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = parent.gameObject.layer; // UI 레이어
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false; // 클릭을 막지 않게
        return img;
    }

    private static void Stretch(RectTransform rt, float inset)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.one * inset;
        rt.offsetMax = -Vector2.one * inset;
    }
}
