using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD(HeartCanvas 프리팹) 오른쪽 위에 캐릭터 초상화 칸을 만들어 넣음: 테두리 + 배경 + 초상화.
/// 초상화 애니메이터: 평소 Breath(PortraitBreath.anim, 반복) → Hit 트리거면 Hit(PortraitHit.anim, 한 번) → 끝나면 다시 Breath
/// Breath 한 바퀴 끝에 Yawn 트리거가 있으면 Yawn(PortraitYawn.anim, 한 번) → 다시 Breath. 하품 확률은 PlayerPortrait
/// Tools > Fortuna > 초상화 UI 만들기: 이미 있으면 처음 모양으로 다시 만듦 (프리팹에서 고친 위치/크기는 사라짐)
/// 만든 뒤엔 프리팹을 직접 고치면 됨
/// </summary>
public static class PortraitUIBuilder
{
    private const string CanvasPrefab = "Assets/Prefabs/HeartCanvas.prefab";
    private const string Dir = "Assets/Art/UI/Portrait/";
    private const string ObjectName = "Portrait";

    private static readonly Vector2 PortraitSize = new(300f, 212f); // 초상화 그림 비율(336:237)과 같게
    private const float Margin = 24f;                               // 화면 오른쪽 위에서 떨어진 거리

    // 액자: 인벤토리 창과 같은 다크 판타지 테두리(사슬 + 가시 + 붉은 안쪽 선). 9-slice로 늘림
    private const string FramePath = "Assets/Art/UI/Inventory/InventoryPanel.png";
    private const float FrameScale = 2.5f;                          // 테두리 두께 축소 비율 (Image.pixelsPerUnitMultiplier)
    // 그림(236x502)에서 붉은 안쪽 선 안쪽 창까지의 거리(px): 왼, 오, 위, 아래
    private static readonly Vector4 FrameWindow = new(64f, 64f, 88f, 78f);

    [MenuItem("Tools/Fortuna/초상화 UI 만들기")]
    private static void Build()
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitBreath.anim");
        var hitClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitHit.anim");
        var yawnClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitYawn.anim");
        var whistleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Dir + "PortraitWhistle.anim");
        var first = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "PortraitBreath.png"); // 시트의 첫 스프라이트
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Dir + "PortraitBreath.png"))
            if (o is Sprite s && s.name == "PortraitBreath_0") first = s;
        if (clip == null || hitClip == null || yawnClip == null || whistleClip == null || first == null) { Debug.LogError("[PortraitUIBuilder] PortraitBreath/Hit/Yawn/Whistle.anim, PortraitBreath.png 중 못 찾은 게 있음"); return; }

        var controller = BuildController(Dir + "PortraitBreath.controller", clip, hitClip, yawnClip, whistleClip);

        GameObject root = PrefabUtility.LoadPrefabContents(CanvasPrefab);
        try
        {
            var old = root.transform.Find(ObjectName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 액자 (오른쪽 위 고정)
            var frameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
            var frame = NewImage(ObjectName, root.transform, Color.white);
            frame.sprite = frameSprite;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = FrameScale;
            var w = FrameWindow / FrameScale;                       // 화면에서의 창 여백
            var rt = frame.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-Margin, -Margin);
            rt.sizeDelta = PortraitSize + new Vector2(w.x + w.y, w.z + w.w);

            // 초상화가 들어가는 창 (액자 안쪽 붉은 선 안). 배경은 액자 그림의 어두운 안쪽이 그대로 보임
            var back = NewImage("Back", frame.transform, Color.clear);
            var brt = back.rectTransform;
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(w.x, w.w);
            brt.offsetMax = new Vector2(-w.y, -w.z);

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
    private const float Speed = 1.35f;

    private static AnimatorController BuildController(string path, AnimationClip breathClip, AnimationClip hitClip, AnimationClip yawnClip, AnimationClip whistleClip)
    {
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        controller.AddParameter(PlayerPortrait.HitParam, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(PlayerPortrait.YawnParam, AnimatorControllerParameterType.Trigger);
        controller.AddParameter(PlayerPortrait.WhistleParam, AnimatorControllerParameterType.Trigger);
        var sm = controller.layers[0].stateMachine;

        var breath = sm.AddState(PlayerPortrait.BreathState);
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
        back.offset = 8f / 24f;           // 맞는 모션 끝 8장이 Idle 0~7장과 섞여 있어서 Idle은 8번부터

        // 하품: 숨쉬기 바퀴 끝에서만 (exitTime < 1이라 매 바퀴 검사). 시작 4장은 Idle 0~3장과, 끝 8장은 Idle 0~7장과 섞여 있음
        var yawn = AddIdleVariant(sm, breath, PlayerPortrait.YawnState, yawnClip, PlayerPortrait.YawnParam, 8);         // 끝 8장이 Idle 0~7장과 섞임
        var whistle = AddIdleVariant(sm, breath, PlayerPortrait.WhistleState, whistleClip, PlayerPortrait.WhistleParam, 4); // 끝 4장이 Idle 0~3장과 섞임
        breath.speed = hit.speed = yawn.speed = whistle.speed = Speed; // 초상화 애니메이션 전체 속도
        AssetDatabase.SaveAssets(); // 상태/전환을 디스크에 저장 (안 하면 에디터를 다시 켜면 빈 컨트롤러)
        return controller;
    }

    // 가끔 나오는 다른 Idle(하품, 휘파람): 숨쉬기 바퀴 끝에서만 들어감 (exitTime < 1이라 매 바퀴 검사), 한 번 재생 후 Idle resumeFrame번부터
    private static AnimatorState AddIdleVariant(AnimatorStateMachine sm, AnimatorState breath, string name, AnimationClip clip, string param, int resumeFrame)
    {
        var state = sm.AddState(name);
        state.motion = clip;
        var to = breath.AddTransition(state);
        to.AddCondition(AnimatorConditionMode.If, 0f, param);
        to.hasExitTime = true;
        to.exitTime = 0.98f;
        to.duration = 0f;
        var back = state.AddTransition(breath);
        back.hasExitTime = true;
        back.exitTime = 1f;
        back.duration = 0f;
        back.offset = resumeFrame / 24f;
        return state;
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
