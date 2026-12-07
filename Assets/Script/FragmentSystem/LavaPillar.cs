using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 용암 기둥 (3D 씬, 핀기둥): 공이 튕기면 콤보(SpecialObject) + 꼭대기 불꽃에서 용암 덩어리가 포물선으로 튀어나와
/// 기둥 둘레 [minDistance, maxDistance] 안 아무 데나 떨어지고, 떨어진 자리에 용암 지역(LavaPool)이 생김.
/// 용암 지역은 플레이어와 적 모두에게 피해. 거리 계산은 바닥 좌표 (x, z)
/// </summary>
public class LavaPillar : SpecialObject
{
    [Header("용암 덩어리")]
    [SerializeField] private int blobs = 3;
    [SerializeField] private float minDistance = 1.2f;
    [SerializeField] private float maxDistance = 3.5f;
    [SerializeField] private float flightTime = 0.6f;
    [SerializeField] private float arcHeight = 2f;      // 꼭대기보다 이만큼 더 솟았다가 떨어짐

    [Header("용암 지역")]
    [SerializeField] private float poolRadius = 0.9f;
    [SerializeField] private float poolLifetime = 4f;
    [SerializeField] private float tickInterval = 1f;   // 같은 대상은 이 간격마다 한 번만 (용암이 겹쳐도)
    [SerializeField] private int damage = 1;

    private Transform top;

    private void Awake()
    {
        top = transform.Find("Flame"); // 꼭대기 불꽃 (없으면 충돌 캡슐 꼭대기)
    }

    public override void OnBallHit(BallContext ctx)
    {
        base.OnBallHit(ctx);
        Vector3 from = top != null ? top.position : GetComponent<Collider>().bounds.max.y * Vector3.up + new Vector3(transform.position.x, 0f, transform.position.z);
        for (int i = 0; i < blobs; i++)
        {
            // 고르게 흩어지게: 각도는 칸마다 하나씩 + 흔들림, 거리는 넓이 기준으로 고르게
            float ang = (i + Random.Range(0.15f, 0.85f)) / blobs * Mathf.PI * 2f;
            float dist = Mathf.Sqrt(Random.Range(minDistance * minDistance, maxDistance * maxDistance));
            Vector3 land = transform.position + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist;
            LavaBlob.Launch(from, land, flightTime * Random.Range(0.85f, 1.15f), arcHeight,
                at => LavaPool.Spawn(at, poolRadius, poolLifetime, tickInterval, damage));
        }
    }
}

// 포물선으로 날아가는 용암 덩어리 (빛나는 원 + 꼬리). 떨어지면 onLand 후 사라짐
public class LavaBlob : MonoBehaviour
{
    private Vector3 from, to;
    private float time, height, age;
    private System.Action<Vector3> onLand;

    public static void Launch(Vector3 from, Vector3 to, float time, float height, System.Action<Vector3> onLand)
    {
        var go = new GameObject("LavaBlob");
        go.transform.position = from;
        var b = go.AddComponent<LavaBlob>();
        (b.from, b.to, b.time, b.height, b.onLand) = (from, to, Mathf.Max(0.05f, time), height, onLand);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = StatusZone.Disc;
        sr.color = new Color(1f, 0.75f, 0.3f);
        sr.sortingOrder = 5;
        go.transform.localScale = Vector3.one * 0.45f;

        var trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.25f;
        trail.widthMultiplier = 0.3f;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.colorGradient = LavaFx.Gradient(new Color(1f, 0.6f, 0.15f), new Color(0.8f, 0.1f, 0.02f), 1f, 0f);
        trail.sharedMaterial = LavaFx.ParticleMaterial;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / time);
        transform.position = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
        if (Camera.main != null) transform.rotation = Camera.main.transform.rotation; // 화면을 봄
        if (t < 1f) return;
        onLand?.Invoke(to);
        Destroy(gameObject);
    }
}

// 바닥에 생기는 용암 지역: 짙은 용암 원 + 화상 디버프와 같은 일렁이는 불꽃 무늬 + 위로 튀는 불티.
// 떨어질 때 살짝 튀며 퍼지고, 끝나기 전에 옅어짐. 안에 있는 플레이어/적은 tickInterval마다 damage
public class LavaPool : MonoBehaviour
{
    private const float Lift = 0.04f, SpreadTime = 0.25f, FadeTime = 0.6f;
    private static readonly Color BaseColor = new(0.55f, 0.06f, 0.02f, 0.9f);
    private static readonly Color DamageColor = new(1f, 0.45f, 0.1f);

    // 모든 용암이 같이 씀: 대상마다 다음에 맞을 수 있는 시각 (겹친 용암에 두 번 맞지 않게)
    private static readonly Dictionary<Object, float> nextHit = new();
    // 대상이 마지막으로 용암 안에 있던 시각. 이만큼 끊기면 나갔다고 보고, 다시 들어오면 tickInterval을 처음부터 버텨야 맞음
    private static readonly Dictionary<Object, float> lastInside = new();
    private const float LeaveGrace = 0.1f;
    private static EnemyHealth[] enemies;
    private static int enemiesFrame = -1;

    private float radius, life, tickInterval, age;
    private Vector2 stretch = Vector2.one; // 가로세로 늘림 (타원)
    private int damage;
    private SpriteRenderer baseDisc, fire;
    private ParticleSystem embers;
    private PlayerHealth player;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { nextHit.Clear(); lastInside.Clear(); }

    public static LavaPool Spawn(Vector3 at, float radius, float lifetime, float tickInterval, int damage)
    {
        var go = new GameObject("LavaPool");
        go.transform.SetPositionAndRotation(new Vector3(at.x, at.y + Lift, at.z), Quaternion.Euler(90f, Random.Range(0f, 360f), 0f)); // 바닥(XZ)에 눕힘
        var p = go.AddComponent<LavaPool>();
        radius *= Random.Range(0.65f, 1.4f); // 크기도 제각각
        (p.radius, p.life, p.tickInterval, p.damage) = (radius, lifetime, tickInterval, damage);
        p.stretch = new Vector2(Random.Range(0.8f, 1.25f), Random.Range(0.8f, 1.25f));
        Sprite shape = LavaFx.Blob();
        p.baseDisc = p.Disc("Lava", 2, null, shape);
        p.fire = p.Disc("Fire", 3, LavaFx.FireMaterial, shape);
        p.embers = LavaFx.Embers(go.transform, radius);
        p.embers.Emit(14); // 떨어질 때 튀는 불티
        p.player = FindAnyObjectByType<PlayerHealth>();
        p.Update();
        return p;
    }

    private SpriteRenderer Disc(string name, int order, Material mat, Sprite shape)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = shape;
        sr.sortingOrder = order;
        if (mat != null) sr.sharedMaterial = mat;
        return sr;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }

        float s = Mathf.Clamp01(age / SpreadTime);
        float r = radius * (1f + 0.15f * Mathf.Sin(s * Mathf.PI)) * Mathf.Lerp(0.3f, 1f, s); // 철퍽 퍼짐
        Vector3 d = new(r * 2f * stretch.x, r * 2f * stretch.y, 1f);
        baseDisc.transform.localScale = d;
        fire.transform.localScale = d * 0.92f;
        float fade = Mathf.Clamp01((life - age) / FadeTime);
        baseDisc.color = BaseColor * new Color(1f, 1f, 1f, fade);
        fire.color = new Color(1f, 1f, 1f, fade);
        if (fade < 1f && embers.isEmitting) embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        if (fade <= 0.2f) return; // 다 꺼져 가면 피해 없음
        Vector2 at = Ground3D.ToGround(transform.position);
        // ponytail: 울퉁불퉁한 모양 대신 평균 크기의 원으로 판정. 가장자리까지 딱 맞추려면 그림 알파를 찍어 보면 됨
        float rr = r * r * stretch.x * stretch.y * 0.6f;
        if (player != null && (Ground3D.ToGround(player.transform.position) - at).sqrMagnitude <= rr && Ready(player))
            player.TakeDamage(damage);
        if (enemiesFrame != Time.frameCount)
        {
            enemies = FindObjectsByType<EnemyHealth>();
            enemiesFrame = Time.frameCount;
        }
        foreach (EnemyHealth e in enemies)
            if (e != null && !e.IsDead && (Ground3D.ToGround(e.transform.position) - at).sqrMagnitude <= rr && Ready(e))
                e.TakeDamage(damage, DamageColor);
    }

    // 용암 안에 있는 대상마다 매 프레임 부름. 들어오자마자는 안 맞고, tickInterval(1초) 이상 머물러야 맞음
    private bool Ready(Object target)
    {
        bool entered = !lastInside.TryGetValue(target, out float seen) || Time.time - seen > LeaveGrace;
        lastInside[target] = Time.time;
        if (entered) { nextHit[target] = Time.time + tickInterval; return false; }
        if (nextHit.TryGetValue(target, out float t) && Time.time < t) return false;
        nextHit[target] = Time.time + tickInterval;
        return true;
    }
}

// 용암 그림 재료: 화상 디버프와 같은 셰이더/파티클 재질을 씀
public static class LavaFx
{
    private static Material fire, particle;

    public static Material ParticleMaterial => particle != null ? particle : particle = Resources.Load<Material>("FX/SoftParticle");

    // 화상 디버프 겹침(StatusOverlay, _Mode 0 = 화상)과 같은 일렁이는 불꽃. 원 그림의 알파를 모양 틀로 씀
    public static Material FireMaterial
    {
        get
        {
            if (fire != null) return fire;
            var src = Resources.Load<Material>("FX/StatusOverlay");
            if (src == null) return null;
            fire = new Material(src) { name = "LavaFire" };
            fire.SetFloat("_Mode", 0f);
            return fire;
        }
    }

    // 울퉁불퉁한 용암 웅덩이 모양 몇 개를 처음 한 번 만들어 두고 아무거나 (가장자리 굴곡 + 옆에 튄 작은 방울)
    private static Sprite[] blobs;
    private const int BlobCount = 6, BlobSize = 96;

    public static Sprite Blob()
    {
        if (blobs == null || blobs[0] == null) // 씬이 바뀌며 안 쓰는 그림이 치워졌으면 다시
        {
            blobs = new Sprite[BlobCount];
            for (int i = 0; i < BlobCount; i++) blobs[i] = MakeBlob();
        }
        return blobs[Random.Range(0, BlobCount)];
    }

    private static Sprite MakeBlob()
    {
        // 가장자리 반지름 = 기본 + 굴곡 몇 겹 (0~1, 1 = 그림 가장자리)
        var amp = new float[6];
        var phase = new float[6];
        for (int k = 2; k < 6; k++) { amp[k] = Random.Range(0.03f, 0.16f) / (k * 0.5f); phase[k] = Random.Range(0f, Mathf.PI * 2f); }
        // 옆에 튄 방울 0~3개 (중심 거리, 각도, 반지름)
        int drops = Random.Range(0, 4);
        var drop = new Vector3[drops];
        for (int i = 0; i < drops; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), dist = Random.Range(0.84f, 0.9f);
            drop[i] = new Vector3(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist, Random.Range(0.05f, 0.09f));
        }

        var tex = new Texture2D(BlobSize, BlobSize, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        float c = (BlobSize - 1) * 0.5f;
        for (int y = 0; y < BlobSize; y++)
            for (int x = 0; x < BlobSize; x++)
            {
                float px = (x - c) / c, py = (y - c) / c;
                float d = Mathf.Sqrt(px * px + py * py), th = Mathf.Atan2(py, px);
                float edge = 0.75f;
                for (int k = 2; k < 6; k++) edge += 0.75f * amp[k] * Mathf.Sin(k * th + phase[k]);
                edge = Mathf.Min(edge, 0.92f);
                float a = Mathf.Clamp01((edge - d) * 8f) * Mathf.Lerp(1f, 0.6f, d / edge); // 가운데가 진하고 가장자리는 부드럽게
                foreach (Vector3 p in drop)
                {
                    float dd = Mathf.Sqrt((px - p.x) * (px - p.x) + (py - p.y) * (py - p.y));
                    a = Mathf.Max(a, Mathf.Clamp01((p.z - dd) * 20f) * 0.75f);
                }
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, BlobSize, BlobSize), new Vector2(0.5f, 0.5f), BlobSize);
    }

    public static Gradient Gradient(Color from, Color to, float aFrom, float aTo)
    {
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                  new[] { new GradientAlphaKey(aFrom, 0f), new GradientAlphaKey(aTo, 1f) });
        return g;
    }

    // 화상 디버프 불티와 같은 색/움직임. 용암 지역 위에서 피어오름 (부모가 바닥에 누워 있어 shape는 로컬 XY 원)
    public static ParticleSystem Embers(Transform parent, float radius)
    {
        var go = new GameObject("Embers");
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 1.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
        main.startColor = new Color(1f, 0.85f, 0.3f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        var emission = ps.emission;
        emission.rateOverTime = 10f * radius;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 0.8f;
        shape.rotation = Vector3.zero; // Circle은 로컬 XY 평면 = 누운 바닥

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        velocity.y = new ParticleSystem.MinMaxCurve(1.1f, 1.8f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.15f, 0.02f), 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        color.color = grad;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ParticleMaterial;
        r.sortingOrder = 4;
        ps.Play();
        return ps;
    }
}
