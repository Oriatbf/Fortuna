using System.Collections;
using UnityEngine;

// 심장 보스를 묶어 둔 기둥 (기둥 루트에 붙임, 보스 프리팹의 자식으로 둠)
// - 기둥 꼭대기(Anchor)에서 보스 몸까지 꿈틀대는 혈관 끈을 그림 (메시를 매 프레임 만듦, 맥박이 보스 쪽으로 흐름)
// - 공이 기둥을 치면 끈이 끊어져 보스 쪽으로 빨려 들어가며 사라짐 → Cut 이벤트 (BossVeinSleep이 세다가 다 끊기면 보스가 깨어남)
// - 기둥은 벽 레이어: 공은 벽처럼 튕기고 OnBallHit만 받음 (IBallHitReceiver)
public class HeartTether : MonoBehaviour, IBallHitReceiver
{
    [Header("끈 양 끝")]
    [SerializeField] private Transform anchor;                  // 기둥에서 끈이 묶이는 곳 (비우면 자식 "Anchor")
    [Tooltip("보스 몸에서 끈이 들어가는 높이 (보스 발밑 기준, 월드 거리)")]
    [SerializeField] private float targetHeight = 3f;
    [Tooltip("보스 중심에서 이만큼 기둥 쪽으로 나온 곳에 끈 끝을 둠 (몸 그림 속으로 들어가 보이게)")]
    [SerializeField] private float targetRadius = 1.2f;

    [Header("끈 모양")]
    [SerializeField] private Material veinMaterial;
    [SerializeField] private float radius = 0.13f;
    [SerializeField] private float sag = 0.5f;                  // 가운데가 처지는 정도
    [SerializeField] private float wriggle = 0.12f;             // 꿈틀대는 폭
    [SerializeField] private float wriggleSpeed = 2.5f;
    [SerializeField] private float pulseSpeed = 0.9f;           // 맥박(부푼 곳)이 보스 쪽으로 흐르는 속도 (초당 끈 길이 비율)
    [SerializeField] private float pulseBulge = 0.6f;           // 맥박이 지나갈 때 굵어지는 비율
    [SerializeField, Range(4, 64)] private int segments = 28;
    [SerializeField, Range(3, 16)] private int sides = 8;

    [Header("끊어질 때")]
    [SerializeField] private float cutTime = 0.4f;              // 끈이 보스 쪽으로 빨려 들어가는 시간
    [SerializeField] private Renderer glow;                     // 끊어지면 빛나는 금(툰 셰이더 _LavaAmount)이 꺼지는 기둥 부분 (비우면 없음)
    [SerializeField] private Light glowLight;                   // 끊어지면 꺼지는 불빛 (비우면 없음)
    [SerializeField] private string cutSfx = "BossVeinCut";
    [SerializeField, Range(0f, 4f)] private float volume = 1f;

    public bool IsCut { get; private set; }
    public event System.Action<HeartTether> Cut;

    private Transform target;     // 보스 (BossVeinSleep이 넣어 줌)
    private Transform tube;
    private Mesh mesh;
    private Vector3[] verts;
    private float retract;        // 0 → 1: 끊어진 뒤 기둥 쪽 끝이 보스 쪽으로 빨려 들어간 정도

    public void Bind(Transform boss)
    {
        target = boss;
        if (tube == null) CreateTube();
    }

    private void Awake()
    {
        if (anchor == null) anchor = transform.Find("Anchor");
        if (anchor == null) anchor = transform;
    }

    private void CreateTube()
    {
        var go = new GameObject("Tether", typeof(MeshFilter), typeof(MeshRenderer));
        tube = go.transform;
        tube.SetParent(transform, false);   // 정점은 기둥 기준 좌표로 넣음 (기둥과 함께 켜지고 지워짐)
        go.GetComponent<MeshRenderer>().sharedMaterial = veinMaterial;
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        mesh = new Mesh { name = "TetherTube" };
        mesh.MarkDynamic();
        int ring = sides + 1;                                   // 이음새를 닫으려고 첫 정점을 한 번 더
        verts = new Vector3[(segments + 1) * ring];
        var tris = new int[segments * sides * 6];
        for (int s = 0, k = 0; s < segments; s++)
            for (int j = 0; j < sides; j++)
            {
                int a = s * ring + j, b = a + ring;
                tris[k++] = a; tris[k++] = a + 1; tris[k++] = b;
                tris[k++] = a + 1; tris[k++] = b + 1; tris[k++] = b;
            }
        mesh.vertices = verts;
        mesh.triangles = tris;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        Rebuild();
    }

    private void LateUpdate()
    {
        if (tube != null && target != null) Rebuild();
    }

    // 기둥 꼭대기 → 보스 몸으로 처진 곡선을 따라 꿈틀대는 튜브
    private void Rebuild()
    {
        Vector3 a = anchor.position;
        Vector3 c = target.position;
        Vector3 flat = new Vector3(a.x - c.x, 0f, a.z - c.z);
        Vector3 b = c + Vector3.up * targetHeight + (flat.sqrMagnitude > 1e-4f ? flat.normalized * targetRadius : Vector3.zero);

        float ease = retract * retract;                          // 처음엔 천천히, 점점 빨리 빨려 들어감
        Vector3 start = Vector3.Lerp(a, b, ease);
        Vector3 side = Vector3.Cross(Vector3.up, b - a).normalized;
        float time = Time.time;

        int ring = sides + 1;
        Vector3 prev = start;
        for (int s = 0; s <= segments; s++)
        {
            float t = (float)s / segments;
            float env = Mathf.Sin(Mathf.PI * t);                 // 양 끝은 고정, 가운데가 가장 크게 움직임
            Vector3 p = Vector3.Lerp(start, b, t)
                        + Vector3.down * (sag * (1f - ease) * 4f * t * (1f - t))
                        + side * (Mathf.Sin(t * 9f - time * wriggleSpeed) * wriggle * env)
                        + Vector3.up * (Mathf.Sin(t * 7f - time * wriggleSpeed * 1.3f + 1.7f) * wriggle * 0.6f * env);

            // 맥박: 보스 쪽으로 흐르는 부푼 곳. 끝은 살짝 굵게(묶인 자리)
            float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * (t - time * pulseSpeed))), 12f);
            float r = radius * (1f + pulseBulge * beat + 0.4f * Mathf.Pow(1f - env, 4f)) * (1f - 0.6f * ease);

            Vector3 fwd = s == 0 ? b - start : p - prev;
            if (fwd.sqrMagnitude < 1e-8f) fwd = b - a;
            fwd.Normalize();
            Vector3 n = Vector3.Cross(fwd, Vector3.Cross(Vector3.up, fwd)).normalized;   // 곡선에 수직인 위쪽
            if (n.sqrMagnitude < 1e-6f) n = Vector3.forward;
            Vector3 bn = Vector3.Cross(fwd, n);
            for (int j = 0; j <= sides; j++)
            {
                float ang = j * Mathf.PI * 2f / sides;
                Vector3 w = p + (n * Mathf.Cos(ang) + bn * Mathf.Sin(ang)) * r;
                verts[s * ring + j] = transform.InverseTransformPoint(w);
            }
            prev = p;
        }
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    // 공이 기둥을 침 → 끈이 끊어짐
    public void OnBallHit(Ball ball)
    {
        if (IsCut || target == null) return;
        IsCut = true;
        if (glow != null)
        {
            var mpb = new MaterialPropertyBlock();
            glow.GetPropertyBlock(mpb);
            mpb.SetFloat("_LavaAmount", 0f);   // 빛나던 핏줄이 꺼져 죽은 살덩이처럼
            glow.SetPropertyBlock(mpb);
        }
        if (glowLight != null) glowLight.enabled = false;
        if (!string.IsNullOrEmpty(cutSfx) && volume > 0f) AudioManager.Inst.PlaySFX(cutSfx, 1f, volume);
        StartCoroutine(Retract());
        Cut?.Invoke(this);
    }

    private IEnumerator Retract()
    {
        for (float t = 0f; t < cutTime; t += Time.deltaTime)
        {
            retract = t / cutTime;
            yield return null;
        }
        Destroy(tube.gameObject);
        tube = null;
    }
}
