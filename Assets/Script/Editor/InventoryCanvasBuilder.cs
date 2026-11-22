using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 조각판 + 인벤토리 창 Canvas 프리팹(Resources/InventoryCanvas)을 만들어 저장.
/// 프리팹이 없으면 컴파일 뒤 자동으로 한 번 만듦. 만든 뒤엔 프리팹을 직접 고치면 됨.
/// Tools > Fortuna > 인벤토리 UI 프리팹 다시 만들기: 처음 모양으로 덮어씀 (프리팹에서 고친 내용은 사라짐)
/// </summary>
[InitializeOnLoad]
public static class InventoryCanvasBuilder
{
    private const string PrefabPath = "Assets/Resources/InventoryCanvas.prefab";
    private const string SpriteDir = "Assets/Art/UI/Inventory";
    private const string CellSpriteGuid = "01c41f83501cc1940b437b1a2f563474"; // 월드 칸(Celll.prefab)과 같은 그림

    private static readonly Color HintColor = new(1f, 1f, 1f, 0.35f);
    private static readonly Color TitleColor = new(1f, 1f, 1f, 0.85f);
    private static readonly Color DimText = new(1f, 1f, 1f, 0.55f);
    private static readonly Vector2 SlotSize = new(155f, 182f);

    static InventoryCanvasBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(PrefabPath) && !EditorApplication.isPlayingOrWillChangePlaymode) Build();
        };
    }

    [MenuItem("Tools/Fortuna/인벤토리 UI 프리팹 다시 만들기")]
    private static void Rebuild()
    {
        if (File.Exists(PrefabPath) && !EditorUtility.DisplayDialog("인벤토리 UI",
                "프리팹을 처음 모양으로 다시 만들어 덮어씁니다.\n프리팹에서 고친 내용은 사라져요.", "덮어쓰기", "취소")) return;
        Build();
    }

    private static void Build()
    {
        var (fill, ring) = SaveSprites();
        var cellSprite = AssetDatabase.LoadAssetAtPath<Sprite>(AssetDatabase.GUIDToAssetPath(CellSpriteGuid));
        if (cellSprite == null) cellSprite = fill;

        // 열려 있는 씬을 건드리지 않게 빈 임시 씬에서 만들고 닫음
        var previous = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(temp);
        try
        {
            var root = BuildHierarchy(fill, ring, cellSprite);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"[InventoryCanvasBuilder] {PrefabPath} 만듦");
        }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(temp, true);
        }
    }

    private static GameObject BuildHierarchy(Sprite fill, Sprite ring, Sprite cellSprite)
    {
        var go = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var view = go.AddComponent<InventoryCanvas>();
        view.canvas = go.GetComponent<Canvas>();
        view.canvas.renderMode = RenderMode.ScreenSpaceCamera; // 카메라는 실행할 때 FragmentGrid가 넣음
        view.canvas.planeDistance = 1f;
        view.canvas.sortingOrder = 30; // 고르기 창(150), 툴팁(200)보다 아래
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var root = go.transform;

        // 조각판과 창을 화면 왼쪽 위에 가로로 나란히 (조각판 크기가 바뀌면 창이 알아서 밀림)
        var layout = Rect("Layout", root, new Vector2(34f, -34f), Vector2.zero);
        var row = layout.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 8f;
        row.childAlignment = TextAnchor.UpperLeft;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        var fit = layout.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ── 조각판 ──
        var board = Img("Board", layout, LoadArt("InventoryFrame"), Color.white, false).rectTransform; // 액자 그림
        board.anchorMin = board.anchorMax = board.pivot = new Vector2(0f, 1f);
        view.board = board.gameObject.AddComponent<LayoutElement>();
        view.viewport = Rect("Viewport", board, Vector2.zero, new Vector2(100f, 100f));
        view.viewport.gameObject.AddComponent<RectMask2D>();
        view.content = Rect("Content", view.viewport, Vector2.zero, Vector2.zero);
        view.boardTitle = Label("Title", board, "조각판", 20, TitleColor, TextAnchor.MiddleLeft);
        InFrame(view.boardTitle.rectTransform, view, 92f, 92f, 290f, 148f); // 액자 윗칸 왼쪽
        view.boardFooter = Label("Footer", board, "공 속도 100% · 튕김 5회", 16, Color.white, TextAnchor.MiddleCenter);
        InFrame(view.boardFooter.rectTransform, view, 215f, 655f, 470f, 697f); // 아래 명판

        // ── 인벤토리 창 ──
        var trayBack = Img("Tray", layout, LoadArt("InventoryPanel"), Color.white, true); // 액자에서 장식을 뺀 9-slice
        trayBack.pixelsPerUnitMultiplier = 1.3333f; // 액자 테두리를 0.75배로
        var tray = trayBack.rectTransform;
        tray.anchorMin = tray.anchorMax = tray.pivot = new Vector2(0f, 1f);
        view.tray = tray.gameObject;
        var col = tray.gameObject.AddComponent<VerticalLayoutGroup>();
        col.padding = new RectOffset(62, 62, 64, 82); // 액자 테두리를 피해서
        col.spacing = 22f;
        col.childAlignment = TextAnchor.UpperLeft;
        col.childControlWidth = col.childControlHeight = true;
        col.childForceExpandWidth = true;
        col.childForceExpandHeight = false;

        var header = Rect("Header", tray, Vector2.zero, Vector2.zero);
        var headerRow = header.gameObject.AddComponent<HorizontalLayoutGroup>();
        headerRow.spacing = 24f;
        headerRow.padding = new RectOffset(0, 0, 10, 10); // 액자 윗칸 높이에 맞춤
        headerRow.childAlignment = TextAnchor.MiddleLeft;
        headerRow.childControlWidth = headerRow.childControlHeight = true;
        headerRow.childForceExpandWidth = headerRow.childForceExpandHeight = false;
        view.trayTitle = Label("Title", header, "인벤토리  0", 20, Color.white, TextAnchor.MiddleLeft);
        view.trayTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f; // 무게 글자를 오른쪽 끝으로
        view.trayWeight = Label("Weight", header, "무게 0 / 5", 15, DimText, TextAnchor.MiddleRight);

        view.slots = Rect("Slots", tray, Vector2.zero, Vector2.zero).gameObject.AddComponent<GridLayoutGroup>();
        view.slots.cellSize = SlotSize;
        view.slots.spacing = new Vector2(14f, 14f);
        view.slots.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        view.slots.constraintCount = 6; // 실행 중엔 조각 수에 맞춰 InventoryManager가 바꿈

        view.trayEmpty = Label("Empty", tray, "가진 조각이 없어요", 16, DimText, TextAnchor.MiddleCenter);
        view.trayEmpty.gameObject.AddComponent<LayoutElement>().minHeight = SlotSize.y;
        Label("Help", tray, "클릭: 집기  ·  R: 회전  ·  우클릭: 떼기/취소  ·  휠: 조각판 확대/축소  ·  I: 닫기", 13, DimText, TextAnchor.MiddleLeft);

        // ── 들고 있는 조각 (맨 위에 그려지게 Layout 뒤) ──
        view.ghost = Rect("Ghost", root, Vector2.zero, Vector2.zero);

        // ── 템플릿 (꺼 둠. 복제해서 씀) ──
        var templates = Rect("Templates", root, Vector2.zero, Vector2.zero);
        templates.gameObject.SetActive(false);
        view.cellTemplate = Img("Cell", templates, cellSprite, Color.white, false);
        view.hintTemplate = Img("Hint", templates, ring, HintColor, true); // 붙일 수 있는 칸 테두리
        view.hintTemplate.pixelsPerUnitMultiplier = 2.5f;                  // 칸이 작아서 모서리를 작게

        var slotBack = Img("Slot", templates, fill, new Color(0.11f, 0.08f, 0.12f, 1f), true);
        slotBack.rectTransform.sizeDelta = SlotSize;
        var slot = slotBack.gameObject.AddComponent<InventorySlotView>();
        slot.background = slotBack;
        slot.ring = Img("Ring", slotBack.transform, ring, new Color(1f, 1f, 1f, 0.5f), true);
        Fill(slot.ring.rectTransform);
        slot.piece = Rect("Piece", slotBack.transform, new Vector2(0f, 17f), Vector2.zero, center: true);
        slot.label = Label("Name", slotBack.transform, "조각", 14, Color.white, TextAnchor.MiddleCenter);
        Stretch(slot.label.rectTransform, top: false, 6f, 10f, 26f);
        view.slotTemplate = slot;

        return go;
    }

    // ───────────────────────── 만들기 도우미 ─────────────────────────

    // 기본: 부모 왼쪽 위 기준. center면 부모 가운데 기준
    private static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size, bool center = false)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = center ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    // 부모를 꽉 채움
    private static void Fill(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // 부모 위쪽(아래쪽)에 가로로 꽉 차는 줄: 좌우 여백 side, 위(아래)에서 edge만큼, 높이 height
    private static void Stretch(RectTransform rt, bool top, float side, float edge, float height)
    {
        float y = top ? 1f : 0f;
        rt.anchorMin = new Vector2(0f, y);
        rt.anchorMax = new Vector2(1f, y);
        rt.pivot = new Vector2(0.5f, y);
        rt.anchoredPosition = new Vector2(0f, top ? -edge : edge);
        rt.sizeDelta = new Vector2(-side * 2f, height);
    }

    // 액자 그림의 픽셀 영역(왼쪽 위 기준)에 맞춤. 액자 크기가 바뀌어도 같은 자리
    private static void InFrame(RectTransform rt, InventoryCanvas view, float x0, float y0, float x1, float y1)
    {
        Vector2 size = view.frameSize;
        rt.anchorMin = new Vector2(x0 / size.x, 1f - y1 / size.y);
        rt.anchorMax = new Vector2(x1 / size.x, 1f - y0 / size.y);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Sprite LoadArt(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{SpriteDir}/{name}.png");

    private static Image Img(string name, Transform parent, Sprite sprite, Color color, bool sliced)
    {
        var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(parent, false);
        img.rectTransform.sizeDelta = new Vector2(20f, 20f);
        img.sprite = sprite;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.color = color;
        img.raycastTarget = false; // 클릭 판정은 스크립트가 직접 함
        return img;
    }

    private static Text Label(string name, Transform parent, string text, int size, Color color, TextAnchor align)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // 한글은 OS 글꼴로 대체돼서 보임
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    // ───────────────────────── 둥근 모서리 스프라이트 (PNG로 저장, 9-slice) ─────────────────────────

    private const int TexSize = 64;         // 텍스처 한 변 (px)
    private const int Radius = 14;          // 모서리 반지름 (px)
    private const float RingWidth = 3f;     // 테두리 두께 (px)
    private const int Border = Radius + 2;  // 9-slice 테두리

    private static (Sprite fill, Sprite ring) SaveSprites()
    {
        Directory.CreateDirectory(SpriteDir);
        string fillPath = $"{SpriteDir}/PanelFill.png", ringPath = $"{SpriteDir}/PanelRing.png";
        File.WriteAllBytes(fillPath, MakeTexture(false).EncodeToPNG());
        File.WriteAllBytes(ringPath, MakeTexture(true).EncodeToPNG());
        AssetDatabase.Refresh();
        return (ImportSprite(fillPath), ImportSprite(ringPath));
    }

    private static Sprite ImportSprite(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.spriteBorder = new Vector4(Border, Border, Border, Border);
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Texture2D MakeTexture(bool outline)
    {
        var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
        var px = new Color32[TexSize * TexSize];
        for (int y = 0; y < TexSize; y++)
        for (int x = 0; x < TexSize; x++)
        {
            // 모서리 원 중심에서 얼마나 바깥인지 (가운데 영역은 0)
            float dx = Mathf.Max(Radius - (x + 0.5f), 0f, x + 0.5f - (TexSize - Radius));
            float dy = Mathf.Max(Radius - (y + 0.5f), 0f, y + 0.5f - (TexSize - Radius));
            float edge = Radius - Mathf.Sqrt(dx * dx + dy * dy); // 가장자리까지 거리 (px)
            float a = Mathf.Clamp01(edge + 0.5f);                 // 바깥 경계 안티에일리어싱
            if (outline) a *= Mathf.Clamp01(RingWidth - edge + 0.5f);
            px[y * TexSize + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
