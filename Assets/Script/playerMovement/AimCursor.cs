using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 마우스를 따라다니는 조준점 (가운데 점 + 바깥 링). 링이 차징만큼 시계 방향으로 차오르고 노랑 → 빨강.
/// 공이 아직 날아가서 못 쏠 땐 회색, 가득 차면 살짝 두근거림.
/// 인벤토리/고르기 창/콘솔이 열리면 숨기고 원래 마우스 커서를 보여 줌. 이미지는 코드로 그림.
/// 사용: PlayerShooter가 AimCursor.Create(this)
/// </summary>
public class AimCursor : MonoBehaviour
{
    private const float RingSize = 44f;  // 1920x1080 기준 px
    private const float DotSize = 8f;
    private static readonly Color TrackColor = new(0.93f, 0.89f, 0.85f, 0.35f);   // 차오르기 전 링
    private static readonly Color BlockedColor = new(0.55f, 0.55f, 0.55f, 0.9f);
    private static readonly Color LowColor = UITheme.Gold, FullColor = UITheme.Crimson;

    private PlayerShooter shooter;
    private RectTransform canvasRect, root;
    private Image track, fill, dot;

    public static AimCursor Create(PlayerShooter shooter)
    {
        var go = new GameObject("AimCursor", typeof(Canvas), typeof(CanvasScaler)); // GraphicRaycaster 없음: 클릭을 막지 않음
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // 다른 UI보다 위
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var c = go.AddComponent<AimCursor>();
        c.shooter = shooter;
        c.canvasRect = (RectTransform)go.transform;
        c.root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
        c.root.SetParent(go.transform, false);

        Sprite ring = MakeCircle(64, 31f, 22f), solid = MakeCircle(32, 15f, 0f);
        c.track = c.NewImage("Track", ring, RingSize);
        c.fill = c.NewImage("Fill", ring, RingSize);
        c.fill.type = Image.Type.Filled;
        c.fill.fillMethod = Image.FillMethod.Radial360;
        c.fill.fillOrigin = (int)Image.Origin360.Top; // 12시에서 시작해서
        c.fill.fillClockwise = true;                  // 시계 방향으로 차오름
        c.dot = c.NewImage("Dot", solid, DotSize);
        return c;
    }

    private Image NewImage(string name, Sprite sprite, float size)
    {
        var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        img.rectTransform.SetParent(root, false);
        img.rectTransform.sizeDelta = Vector2.one * size;
        return img;
    }

    private void LateUpdate()
    {
        if (shooter == null) { Destroy(gameObject); return; } // 플레이어가 죽으면 원래 커서로 (OnDestroy)

        bool aiming = !InventoryManager.BlocksPlayerInput; // 인벤토리/고르기 창/콘솔이 열리면 일반 커서
        Cursor.visible = !aiming;
        root.gameObject.SetActive(aiming);
        if (!aiming) return;

        Vector2 screen = Mouse.current != null ? Mouse.current.position.ReadValue() : (Vector2)Input.mousePosition;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out var local);
        root.anchoredPosition = local;

        float ratio = shooter.ChargeRatio;
        bool canFire = shooter.CanFire;
        fill.fillAmount = ratio;
        fill.color = canFire ? Color.Lerp(LowColor, FullColor, ratio) : BlockedColor;
        track.color = canFire ? TrackColor : BlockedColor * new Color(1f, 1f, 1f, 0.5f);
        dot.color = canFire ? Color.white : BlockedColor;

        // 가득 차서 쏠 수 있으면 두근두근 (시간이 느려져도 원래 속도)
        float pulse = canFire && ratio >= 1f ? 1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 10f)) : 1f;
        root.localScale = Vector3.one * pulse;
    }

    private void OnDestroy() => Cursor.visible = true;

    // 흰 원(안쪽 반지름이 0보다 크면 링) + 가장자리 검은 테두리. 색을 곱해도 테두리는 검정이라 밝은 바닥에서도 보임
    private static Sprite MakeCircle(int size, float outer, float inner)
    {
        const float Edge = 2f; // 테두리 두께 (px)
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
            float a = Mathf.Clamp01(outer - d + 0.5f) * (inner > 0f ? Mathf.Clamp01(d - inner + 0.5f) : 1f);
            bool border = d > outer - Edge || (inner > 0f && d < inner + Edge);
            byte v = border ? (byte)0 : (byte)255;
            px[y * size + x] = new Color32(v, v, v, (byte)(a * (border ? 200 : 255)));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
