using UnityEngine;

/// <summary>
/// 둥근 모서리 패널 (월드 스프라이트 UI용). 텍스처를 코드로 만들고 9-slice라 크기를 늘려도 모서리가 안 찌그러짐.
/// 사용: UIPanel.Create("이름", 부모, 크기, 색, sortingOrder) / outline: true면 테두리만
/// </summary>
public static class UIPanel
{
    private const int Size = 64;          // 텍스처 한 변 (px), 1유닛
    private const int Radius = 14;        // 모서리 반지름 (px)
    private const float RingWidth = 3f;   // 테두리 두께 (px)

    private static Sprite fill, ring;

    public static SpriteRenderer Create(string name, Transform parent, Vector2 size, Color color, int order, bool outline = false)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = outline ? Ring : Fill;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = size;
        sr.color = color;
        sr.sortingOrder = order;
        sr.transform.SetParent(parent, false);
        return sr;
    }

    private static Sprite Fill => fill != null ? fill : fill = Make(false);
    private static Sprite Ring => ring != null ? ring : ring = Make(true);

    private static Sprite Make(bool outline)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[Size * Size];
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            // 모서리 원 중심에서 얼마나 바깥인지 (가운데 영역은 0)
            float dx = Mathf.Max(Radius - (x + 0.5f), 0f, x + 0.5f - (Size - Radius));
            float dy = Mathf.Max(Radius - (y + 0.5f), 0f, y + 0.5f - (Size - Radius));
            float edge = Radius - Mathf.Sqrt(dx * dx + dy * dy); // 가장자리까지 거리 (px)
            float a = Mathf.Clamp01(edge + 0.5f);                 // 바깥 경계 안티에일리어싱
            if (outline) a *= Mathf.Clamp01(RingWidth - edge + 0.5f);
            px[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        int b = Radius + 2;
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }
}
