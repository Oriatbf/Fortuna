using UnityEngine;

/// <summary>
/// 콤보가 높은 공 뒤로 남는 불꽃 한 덩이: 작아지면서 밝은 노랑 → end 색으로 바뀌고 사라짐.
/// 사용: ComboFlame.Spawn(pos, vel, size, endColor, life, sortingLayerID, sortingOrder)  (Ball.EmitFlame)
/// </summary>
public class ComboFlame : MonoBehaviour
{
    private static readonly Color Core = new(1f, 0.95f, 0.6f); // 불꽃 중심색
    private static Sprite _soft;

    private SpriteRenderer sr;
    private Vector2 vel;
    private Color end;
    private float size, life, t;

    // pos, vel은 바닥 좌표 (Ground3D.Root 아래에 눕혀서 그림)
    public static void Spawn(Vector2 pos, Vector2 vel, float size, Color end, float life, int layer, int order)
    {
        var fx = new GameObject("ComboFlame").AddComponent<ComboFlame>();
        fx.transform.SetParent(Ground3D.Root, false);
        fx.transform.localPosition = pos;
        fx.sr = fx.gameObject.AddComponent<SpriteRenderer>();
        fx.sr.sprite = Soft;
        fx.sr.sortingLayerID = layer;
        fx.sr.sortingOrder = order;
        fx.vel = vel;
        fx.size = size;
        fx.end = end;
        fx.life = Mathf.Max(0.01f, life);
        fx.Update(); // 생성한 프레임부터 바로 보이게
    }

    private void Update()
    {
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        transform.localPosition += (Vector3)(vel * Time.deltaTime);
        transform.localScale = Vector3.one * (size * (1f - 0.7f * k)); // 점점 작아짐
        Color c = Color.Lerp(Core, end, Mathf.Min(1f, k * 2f)); // 앞쪽 절반에서 색이 바뀌고
        c.a = 1f - k;                                              // 끝까지 서서히 투명해짐
        sr.color = c;
        t += Time.deltaTime;
    }

    // 가운데가 진하고 가장자리로 갈수록 투명해지는 지름 1유닛 원 (한 번 만들어서 재사용)
    private static Sprite Soft
    {
        get
        {
            if (_soft != null) return _soft;
            const int n = 32;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = new Vector2(x - c, y - c).magnitude / c;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, 1f - d)));
            }
            tex.Apply();
            return _soft = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * 0.5f, n);
        }
    }
}
