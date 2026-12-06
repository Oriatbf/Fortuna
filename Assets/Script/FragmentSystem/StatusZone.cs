using UnityEngine;

/// <summary>
/// 바닥에 깔리는 상태이상 장판 (불길, 독 장판). tickInterval마다 반지름 안의 적에게 status를 stacks만큼 건다.
/// 그림은 바닥에 눕힌 부드러운 원. 살짝 일렁이다가 끝나기 전에 서서히 옅어짐.
/// </summary>
public class StatusZone : MonoBehaviour
{
    private const float Lift = 0.03f;    // 바닥보다 살짝 띄움 (바닥과 겹쳐 깜빡이지 않게)
    private const float FadeTime = 0.5f; // 사라지기 전에 옅어지는 시간

    private static Sprite _disc;
    private static EnemyHealth[] _enemies; // 같은 프레임의 장판들이 같이 씀 (장판마다 찾지 않게)
    private static int _enemiesFrame = -1;

    private StatusEffect status;
    private int stacks;
    private float radius, lifetime, tickInterval, age, nextTick;
    private EnemyHealth ignore; // 이 장판을 남긴 적 (자기가 남긴 불길에 다시 불붙지 않게)
    private Color color;
    private SpriteRenderer sr;

    // world: 장판 가운데 (적 발밑 월드 좌표)
    public static void Spawn(Vector3 world, float radius, float lifetime, StatusEffect status, int stacks,
        float tickInterval, Color color, EnemyHealth ignore = null)
    {
        if (status == null) return;
        var go = new GameObject($"StatusZone ({status.displayName})");
        go.transform.SetPositionAndRotation(world + Vector3.up * Lift, Quaternion.Euler(90f, 0f, 0f)); // 바닥(XZ)에 눕힘
        go.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f); // 그림이 1칸짜리라 지름만큼

        var z = go.AddComponent<StatusZone>();
        z.status = status;
        z.stacks = stacks;
        z.radius = radius;
        z.lifetime = lifetime;
        z.tickInterval = Mathf.Max(0.05f, tickInterval);
        z.color = color;
        z.ignore = ignore;
        z.sr = go.AddComponent<SpriteRenderer>();
        z.sr.sprite = Disc;
        z.sr.color = color;
        z.sr.sortingOrder = 2; // 피 장판과 같음
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime) { Destroy(gameObject); return; }

        Color c = color;
        c.a *= Mathf.Clamp01((lifetime - age) / FadeTime) * (0.85f + 0.15f * Mathf.Sin(age * 8f));
        sr.color = c;

        if (age < nextTick) return;
        nextTick += tickInterval;

        if (_enemiesFrame != Time.frameCount)
        {
            _enemies = FindObjectsByType<EnemyHealth>();
            _enemiesFrame = Time.frameCount;
        }
        Vector2 at = Ground3D.ToGround(transform.position);
        foreach (EnemyHealth e in _enemies)
        {
            if (e == null || e == ignore || e.IsDead) continue;
            if ((Ground3D.ToGround(e.transform.position) - at).sqrMagnitude > radius * radius) continue;
            e.Status.Add(status, stacks);
        }
    }

    // 가운데가 진하고 가장자리로 갈수록 투명해지는 원 (흰색, 색은 SpriteRenderer.color로)
    internal static Sprite Disc
    {
        get
        {
            if (_disc != null) return _disc;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float c = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 가운데 ~ 1 가장자리
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 4f) * Mathf.Lerp(1f, 0.55f, d)));
                }
            tex.Apply();
            return _disc = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        }
    }
}
