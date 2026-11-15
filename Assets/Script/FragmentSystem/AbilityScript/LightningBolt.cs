using UnityEngine;

/// <summary>
/// 감전 번개 이펙트. LightningBolt.Spawn(시작, 끝)으로 생성하면
/// 지그재그 번개가 지글지글 떨리다가 Duration 동안 흐려지며 사라진다.
/// 굵고 흐린 바깥 빛(Glow) + 얇고 밝은 심지(Core) 두 줄로 그림.
/// Strike(위치): 위에서 그 위치로 내려치는 번개 / Ring(중심, 반지름): 지글거리는 범위 원
/// </summary>
public class LightningBolt : MonoBehaviour
{
    private const float Duration = 0.25f;        // 보이는 시간
    private const float FlickerInterval = 0.04f; // 이 간격마다 지그재그 모양을 새로 뽑아서 떨리게
    private const float SegmentLength = 0.25f;   // 꺾이는 마디 간격 (월드 단위)
    private const float Jitter = 0.18f;          // 옆으로 튀는 최대 거리
    private const float GlowWidth = 0.28f;
    private const float CoreWidth = 0.07f;
    private const float StrikeHeight = 4f;       // 내려치는 번개가 시작하는 높이
    private const float StrikeSway = 0.6f;       // 시작점이 옆으로 비껴나는 최대 거리 (매번 살짝 비스듬히)

    private static Material _material; // 모든 번개가 같이 씀

    private Vector2 from, to;
    private float radius; // 0보다 크면 from을 중심으로 한 원
    private Color color;
    private LineRenderer glow, core;
    private Vector3[] points;
    private float age, nextFlicker;

    public static void Spawn(Vector2 from, Vector2 to, Color color)
    {
        var bolt = new GameObject("LightningBolt").AddComponent<LightningBolt>();
        bolt.from = from;
        bolt.to = to;
        bolt.color = color;
        bolt.Build();
    }

    public static void Strike(Vector2 at, Color color) =>
        Spawn(at + new Vector2(Random.Range(-StrikeSway, StrikeSway), StrikeHeight), at, color);

    public static void Ring(Vector2 center, float radius, Color color)
    {
        var ring = new GameObject("LightningRing").AddComponent<LightningBolt>();
        ring.from = center;
        ring.radius = radius;
        ring.color = color;
        ring.Build();
    }

    private void Build()
    {
        if (_material == null) _material = new Material(Shader.Find("Sprites/Default"));
        float length = radius > 0f ? 2f * Mathf.PI * radius : Vector2.Distance(from, to);
        int count = Mathf.Max(radius > 0f ? 12 : 2, Mathf.CeilToInt(length / SegmentLength) + 1);
        points = new Vector3[count];
        glow = CreateLine("Glow", GlowWidth, 150);
        core = CreateLine("Core", CoreWidth, 151);
        Reshape();
        ApplyColor(1f);
    }

    private LineRenderer CreateLine(string lineName, float width, int sortingOrder)
    {
        var line = new GameObject(lineName).AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.useWorldSpace = true;
        line.sharedMaterial = _material;
        line.positionCount = points.Length;
        line.widthMultiplier = width;
        line.loop = radius > 0f;
        line.widthCurve = radius > 0f ? AnimationCurve.Constant(0f, 1f, 0.5f) // 원은 일정하게 조금 얇게
            : new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.4f)); // 가운데가 굵게
        line.numCapVertices = 2;
        line.numCornerVertices = 1;
        line.sortingOrder = sortingOrder;
        return line;
    }

    // 시작~끝 직선 위에 마디를 찍고 옆으로 랜덤하게 튀게. 양 끝은 고정, 가운데일수록 많이 흔들림
    private void Reshape()
    {
        if (radius > 0f) { ReshapeRing(); return; }
        Vector2 d = to - from;
        Vector2 side = new Vector2(-d.y, d.x).normalized;
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / (float)(points.Length - 1);
            float offset = Random.Range(-Jitter, Jitter) * Mathf.Sin(t * Mathf.PI);
            points[i] = from + d * t + side * offset;
        }
        glow.SetPositions(points);
        core.SetPositions(points);
    }

    // 원 둘레에 마디를 찍고 안팎으로 조금씩 튀게
    private void ReshapeRing()
    {
        for (int i = 0; i < points.Length; i++)
        {
            float a = i * 2f * Mathf.PI / points.Length;
            points[i] = from + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius + Random.Range(-Jitter, Jitter) * 0.5f);
        }
        glow.SetPositions(points);
        core.SetPositions(points);
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Duration) { Destroy(gameObject); return; }

        if (age >= nextFlicker)
        {
            nextFlicker = age + FlickerInterval;
            Reshape();
        }
        ApplyColor(1f - age / Duration);
    }

    private void ApplyColor(float alpha)
    {
        SetColor(glow, color, 0.35f * alpha);                           // 바깥: 흐린 색
        SetColor(core, Color.Lerp(Color.white, color, 0.3f), alpha);    // 심지: 거의 흰색
    }

    private static void SetColor(LineRenderer line, Color c, float alpha)
    {
        c.a = alpha;
        line.startColor = c;
        line.endColor = c;
    }
}
