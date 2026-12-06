using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tools > Fortuna > 타이틀 메뉴 만들기: TitleMenu.prefab(오른쪽 세로 메뉴)을 처음 모양으로 다시 만들고
/// TitleScnee의 타이틀 화면에 넣음 (예전 StartButton은 지움, IntroComic.startButton은 메뉴의 Start로, 제목은 왼쪽 위로).
/// 이미 있으면 다시 만듦 → 프리팹에서 고친 내용은 사라짐. 만든 뒤엔 프리팹을 직접 고치면 됨.
/// </summary>
public static class TitleMenuBuilder
{
    private const string PrefabPath = "Assets/Prefabs/TitleMenu.prefab";
    private const string ScenePath = "Assets/Scenes/BuildScene/TitleScnee.unity";
    private const string SpriteDir = "Assets/Resources/UI/TitleMenu/";
    private static readonly string[] Labels = { "Start", "Settings", "Collection", "Quit" };
    private static readonly Vector2 BarSize = new(420f, 66f);
    private static readonly Vector2 FirstRow = new(640f, -100f); // 화면 가운데 기준
    private const float RowGap = 76f;

    [MenuItem("Tools/Fortuna/타이틀 메뉴 만들기")]
    private static void Build()
    {
        var bar = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "MenuBar.png");
        var barOn = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "MenuBarSelected.png");
        var spark = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "MenuSparkle.png");
        if (bar == null || barOn == null || spark == null) { Debug.LogError("[TitleMenuBuilder] " + SpriteDir + "의 MenuBar/MenuBarSelected/MenuSparkle 스프라이트를 못 찾음"); return; }

        // ---- 프리팹
        var root = new GameObject("TitleMenu", typeof(RectTransform), typeof(TitleMenu));
        var rrt = (RectTransform)root.transform;
        rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
        rrt.pivot = new Vector2(0.5f, 1f);
        rrt.anchoredPosition = FirstRow + new Vector2(0f, BarSize.y / 2f); // 첫 줄 위쪽
        rrt.sizeDelta = new Vector2(BarSize.x, RowGap * (Labels.Length - 1) + BarSize.y);

        var rows = new Button[Labels.Length];
        for (int i = 0; i < Labels.Length; i++)
        {
            var go = new GameObject(Labels[i] + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = (RectTransform)go.transform;
            rt.SetParent(rrt, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.sizeDelta = BarSize;
            rt.anchoredPosition = new Vector2(0f, -BarSize.y / 2f - RowGap * i);
            go.GetComponent<Image>().sprite = i == 0 ? barOn : bar;
            rows[i] = go.GetComponent<Button>();
            rows[i].transition = Selectable.Transition.None; // 색은 TitleMenu가 바꿈

            var text = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            text.rectTransform.SetParent(rt, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/SongMyung-Regular.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // 송명 (OFL 한글 명조)
            text.fontSize = 34;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = i == 0 ? Color.white : new Color(0.8f, 0.74f, 0.78f, 0.86f);
            text.raycastTarget = false;
            text.text = Labels[i];
        }
        // ponytail: 설정/도감은 아직 자리만. 기능이 생기면 Interactable을 켜고 On Click 연결
        rows[1].interactable = rows[2].interactable = false;

        var sparkle = new GameObject("Sparkle", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        sparkle.sprite = spark;
        sparkle.raycastTarget = false;
        var srt = sparkle.rectTransform;
        srt.SetParent(rows[0].transform, false);
        srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
        srt.sizeDelta = new Vector2(96f, 96f);
        srt.anchoredPosition = new Vector2(18f, 0f);

        var menu = root.GetComponent<TitleMenu>();
        UnityEventTools.AddPersistentListener(rows[3].onClick, menu.Quit);
        var so = new SerializedObject(menu);
        var rowsProp = so.FindProperty("rows");
        rowsProp.arraySize = rows.Length;
        for (int i = 0; i < rows.Length; i++) rowsProp.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
        so.FindProperty("bar").objectReferenceValue = bar;
        so.FindProperty("barSelected").objectReferenceValue = barOn;
        so.FindProperty("sparkle").objectReferenceValue = srt;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);

        // ---- 씬에 넣기 (열려 있지 않으면 잠깐 더해서 열고 저장 후 닫음)
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.isLoaded;
        if (!wasOpen) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        IntroComic intro = null;
        foreach (var r in scene.GetRootGameObjects())
            if ((intro = r.GetComponentInChildren<IntroComic>(true)) != null) break;
        if (intro == null) { Debug.LogError("[TitleMenuBuilder] TitleScnee에서 IntroComic을 못 찾음"); return; }

        var introSo = new SerializedObject(intro);
        var screen = ((GameObject)introSo.FindProperty("titleScreen").objectReferenceValue).transform;
        var oldStart = introSo.FindProperty("startButton").objectReferenceValue as Button;
        var oldMenu = screen.Find("TitleMenu"); // 다시 만들 때: 예전 메뉴 (Start도 같이 지워짐)
        if (oldMenu != null) Object.DestroyImmediate(oldMenu.gameObject);
        if (oldStart != null && !PrefabUtility.IsPartOfPrefabInstance(oldStart)) Object.DestroyImmediate(oldStart.gameObject); // 처음: 씬의 예전 StartButton

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, screen);
        var instMenu = instance.GetComponent<TitleMenu>();
        var title = screen.Find("Title");
        if (title != null)
        {
            var trt = (RectTransform)title;
            trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0f, 1f);
            trt.anchoredPosition = new Vector2(120f, -90f);
            var t = title.GetComponent<Text>();
            t.fontSize = 110;
            t.alignment = TextAnchor.MiddleLeft;
            var menuSo = new SerializedObject(instMenu);
            menuSo.FindProperty("title").objectReferenceValue = t;
            menuSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(t);
        }
        introSo.FindProperty("startButton").objectReferenceValue = instance.transform.Find("StartButton").GetComponent<Button>();
        introSo.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        Debug.Log("[TitleMenuBuilder] " + PrefabPath + " 만들고 TitleScnee에 넣음");
    }
}
