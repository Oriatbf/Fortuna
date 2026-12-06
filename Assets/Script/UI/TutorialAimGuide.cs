using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 튜토리얼 전투 단계: 공이 발사되는 자리에서 적까지 두 가지 쏘는 방향을 그려 줌 (3D 씬).
///  - 흰 점선: 적을 바로 맞히는 방향 (튕김 0번 → 피해 1)
///  - 금빛 선: 벽에 여러 번 튕긴 뒤 적을 맞히는 방향 (튕김마다 콤보 +1 → 더 큰 피해)
/// 발사 자리는 PlayerShooter와 같음 (플레이어 중심에서 쏘는 방향으로 조금 앞). 금빛 선은 공이 나는 높이에서 벽에 실제로 튕겨 보며 찾음.
/// 적이 여럿이면 가장 가까운 적을 안내하고, 다른 적에 먼저 닿는 길은 버림. 적이 모두 죽으면 사라짐
/// 선은 공이 나는 높이에, 벽·적·플레이어에 가려지지 않게 항상 맨 위에 그림
/// 사용: TutorialAimGuide.Show(플레이어, 적들)
/// </summary>
public class TutorialAimGuide : MonoBehaviour
{
    private const int WallLayer = 10;
    private const float BallRadius = 0.15f;      // 공(조각 한 칸) 크기쯤
    private const int MinBounces = 2, MaxBounces = 4;
    private const float AngleStep = 1.5f;        // 찾을 때 각도 간격
    private const float MaxSegment = 40f;
    private const float Refresh = 0.1f;          // 다시 계산하는 간격(초)
    private const float LineY = Ground3D.Height; // 공이 나는 높이: 공이 생기는 자리와 화면에서 딱 겹침
    private const float DashPeriod = 0.45f, FlowSpeed = 1.2f;

    private static readonly Color DirectColor = new(0.93f, 0.89f, 0.85f, 0.85f);
    private static readonly Color ComboColor = new(1f, 0.83f, 0.42f, 0.95f);

    private Transform player;
    private PlayerShooter shooter;
    private readonly List<EnemyHealth> enemies = new();
    private readonly List<(Vector3 c, float r)> others = new();   // 안내 대상이 아닌 살아 있는 적 (길을 막음)
    private LineRenderer direct, combo;
    private float nextRefresh;
    private static Texture2D dashTex;

    public static TutorialAimGuide Show(Transform player, IEnumerable<EnemyHealth> enemies)
    {
        var g = new GameObject("TutorialAimGuide").AddComponent<TutorialAimGuide>();
        g.player = player;
        g.shooter = player.GetComponent<PlayerShooter>();
        g.enemies.AddRange(enemies);
        g.direct = g.NewLine("Direct", DirectColor, 0.1f, true);
        g.combo = g.NewLine("Combo", ComboColor, 0.14f, false);
        return g;
    }

    private void Update()
    {
        enemies.RemoveAll(e => e == null || e.IsDead);
        if (enemies.Count == 0 || player == null) { Destroy(gameObject); return; }

        // 흰 점선이 적 쪽으로 흘러가게
        direct.sharedMaterial.mainTextureOffset = new Vector2(-Time.unscaledTime * FlowSpeed, 0f);

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + Refresh;

        // 가장 가까운 적을 안내, 나머지는 길을 막는 것으로
        Vector3 center = Flat(player.position, LineY);
        EnemyHealth target = enemies[0];
        foreach (EnemyHealth e in enemies)
            if (Dist(e) < Dist(target)) target = e;
        others.Clear();
        foreach (EnemyHealth e in enemies)
            if (e != target) others.Add((Flat(e.transform.position, LineY), HitRadius(e)));
        Vector3 goal = Flat(target.transform.position, LineY);
        float reach = HitRadius(target);

        // 직접: 발사 자리에서 적 가장자리까지 곧게
        Vector3 dir = (goal - center).normalized;
        SetLine(direct, new List<Vector3> { Launch(dir), goal - dir * reach });

        List<Vector3> path = FindBouncePath(goal, reach);
        combo.enabled = path != null;
        if (path != null) SetLine(combo, path);

        float Dist(EnemyHealth e) => (Flat(e.transform.position, 0f) - Flat(player.position, 0f)).sqrMagnitude;
    }

    // 이 방향으로 쏠 때 공이 생기는 자리 (PlayerShooter.FirePoint, 공 높이)
    private Vector3 Launch(Vector3 dir)
    {
        Vector2 g = shooter != null ? shooter.FirePoint(new Vector2(dir.x, dir.z)) : Ground3D.ToGround(player.position);
        return Ground3D.ToWorld(g, LineY);
    }

    // 공이 날아가는 높이에서 각도를 돌려 가며 벽에 튕겨 보고, 2번 이상 튕긴 뒤 목표 적에 닿는 길 중 가장 좋은 것
    // (2번 튕김을 우선, 같은 횟수면 짧은 길). 다른 적에 먼저 닿는 길은 버림
    private List<Vector3> FindBouncePath(Vector3 goal, float reach)
    {
        int mask = 1 << WallLayer;
        List<Vector3> best = null;
        float bestScore = float.MaxValue;
        var pts = new List<Vector3>();
        for (float a = 0f; a < 360f; a += AngleStep)
        {
            Vector3 d = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
            Vector3 p = Launch(d);
            float len = 0f;
            pts.Clear();
            pts.Add(p);
            for (int b = 0; b <= MaxBounces; b++)
            {
                bool wall = Physics.SphereCast(p, BallRadius, d, out RaycastHit hit, MaxSegment, mask, QueryTriggerInteraction.Ignore);
                float segLen = wall ? hit.distance : MaxSegment;

                bool blocked = false;   // 다른 적에 먼저 닿음
                foreach (var (c, r) in others)
                    if (Touches(p, d, segLen, c, r, out float o) && (!Touches(p, d, segLen, goal, reach, out float g0) || o < g0)) blocked = true;
                if (blocked) break;

                if (Touches(p, d, segLen, goal, reach, out float at))
                {
                    float score = 1000f * Mathf.Abs(b - MinBounces) + len + at;
                    if (b >= MinBounces && score < bestScore)
                    {
                        bestScore = score;
                        best = new List<Vector3>(pts) { p + d * at };
                    }
                    break; // 목표에 먼저 닿으면 거기서 끝 (튕김이 모자라면 버림)
                }
                if (!wall) break;
                Vector3 n = hit.normal; n.y = 0f; n.Normalize();
                Vector3 end = p + d * segLen;
                pts.Add(end);
                len += segLen;
                d = Vector3.Reflect(d, n);
                p = end + n * 0.01f;
            }
        }
        return best;
    }

    // p에서 d로 len만큼 가는 동안 원(중심 c, 반지름 reach)에 닿는지, 닿으면 그 거리
    private static bool Touches(Vector3 p, Vector3 d, float len, Vector3 c, float reach, out float at)
    {
        at = 0f;
        Vector3 m = p - c;
        float b = Vector3.Dot(m, d), cc = Vector3.Dot(m, m) - reach * reach;
        if (cc > 0f && b > 0f) return false;
        float disc = b * b - cc;
        if (disc < 0f) return false;
        at = Mathf.Max(0f, -b - Mathf.Sqrt(disc));
        return at <= len;
    }

    private static float HitRadius(EnemyHealth e)
    {
        var col = e.GetComponent<Collider>();
        return (col != null ? Mathf.Max(col.bounds.extents.x, col.bounds.extents.z) : 0.5f) + BallRadius;
    }

    private static Vector3 Flat(Vector3 v, float y) => new(v.x, y, v.z);

    private static void SetLine(LineRenderer line, List<Vector3> pts)
    {
        line.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) line.SetPosition(i, Flat(pts[i], LineY));
    }

    private LineRenderer NewLine(string name, Color color, float width, bool dashed)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // 바닥과 나란히 눕힘 (TransformZ 정렬)
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.alignment = LineAlignment.TransformZ;
        line.textureMode = LineTextureMode.Tile;
        line.numCornerVertices = 3;
        line.numCapVertices = 3;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sortingOrder = 1000;
        // 벽·적·플레이어에 가려지지 않고 항상 맨 위에: 깊이 검사 끔 + 투명한 것들보다 나중에 그림
        var mat = new Material(Shader.Find("UI/Default"));
        mat.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        mat.renderQueue = 4000;
        if (dashed)
        {
            mat.mainTexture = DashTexture();
            mat.mainTextureScale = new Vector2(1f / DashPeriod, 1f);
        }
        line.sharedMaterial = mat;
        return line;
    }

    // 앞 60%는 칠하고 뒤 40%는 비운 점선 한 마디
    private static Texture2D DashTexture()
    {
        if (dashTex != null) return dashTex;
        dashTex = new Texture2D(16, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        for (int x = 0; x < 16; x++) dashTex.SetPixel(x, 0, new Color(1f, 1f, 1f, x < 10 ? 1f : 0f));
        dashTex.Apply();
        return dashTex;
    }

    private void OnDestroy()
    {
        if (direct != null) Destroy(direct.sharedMaterial);
        if (combo != null) Destroy(combo.sharedMaterial);
    }
}
