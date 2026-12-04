using System.Collections;
using UnityEngine;

// 창자 보스가 구멍에서 나오고 들어갈 때의 연출: 구멍에서 흙 튀김 + 화면 떨림 + 위에서 떨어지는 흙가루. (3D 버전)
// - 그림 파일이 필요 없음: 파티클 시스템을 코드로 만들고, 작은 네모(픽셀) 입자로 흙을 표현함.
// - Director 오브젝트에 직접 붙여서 값을 조절하세요. (안 붙이면 Director가 기본값으로 자동으로 붙임)
public class IntestineBossEffects : MonoBehaviour
{
    [Header("구멍에서 흙 튀김")]
    [SerializeField] private bool dirtBurst = true;
    [SerializeField] private int burstCount = 22;                       // 한 번에 튀는 흙 알갱이 수
    [SerializeField] private Vector2 burstSpeed = new Vector2(2.5f, 6f); // 튀는 속도 (최소, 최대)
    [SerializeField] private float burstSpread = 60f;                   // 구멍이 향한 방향에서 좌우로 퍼지는 각도(도)
    [SerializeField] private Vector2 burstSize = new Vector2(0.08f, 0.2f);   // 알갱이 크기 (월드 단위, 0.03 = 1픽셀)
    [SerializeField] private Vector2 burstLife = new Vector2(0.45f, 0.9f);
    [SerializeField] private float holeHalfWidth = 1.2f;                // 구멍 가운데에서 옆으로 퍼지는 폭 (구멍 크기 배율이 곱해짐)
    [SerializeField] private int midBursts = 2;                         // 움직이는 도중에 추가로 튀는 횟수
    [SerializeField] private Color[] dirtColors =
    {
        new Color(0.36f, 0.24f, 0.16f), new Color(0.47f, 0.32f, 0.20f),
        new Color(0.25f, 0.16f, 0.11f), new Color(0.72f, 0.58f, 0.40f),
    };

    [Header("화면 떨림 (CameraFollowing.Shake 사용)")]
    [SerializeField] private bool shake = true;
    [Range(0f, 1f)] [SerializeField] private float shakeBurst = 0.6f;   // 시작할 때 한 번에 주는 세기 (0~1, 클수록 크게 흔들림)
    [SerializeField] private float shakeHoldRate = 2.6f;                // 움직이는 동안 흔들림을 유지하는 정도 (카메라의 Shake Decay와 비슷하게)

    [Header("위에서 떨어지는 흙가루")]
    [SerializeField] private bool fallingDust = true;
    [SerializeField] private float dustPerSecond = 70f;                 // 초당 떨어지는 알갱이 수
    [SerializeField] private float dustExtraTime = 0.8f;                // 보스가 멈춘 뒤에도 이만큼 더 떨어짐
    [SerializeField] private Vector2 dustFallSpeed = new Vector2(2.5f, 5f);
    [SerializeField] private Vector2 dustSize = new Vector2(0.04f, 0.1f);
    [SerializeField] private Vector2 dustLife = new Vector2(1.1f, 1.9f);
    [SerializeField] private Color dustColor = new Color(0.55f, 0.42f, 0.30f, 0.9f);
    [SerializeField] private float dustHeight = 5f;                     // 바닥에서 이 높이에서 떨어지기 시작
    [SerializeField] private float dirtGravity = 1.2f;                  // 튄 흙이 떨어지는 정도

    [Header("그리는 순서")]
    [SerializeField] private int sortingOrder = 40;                     // 클수록 앞에 그려짐

    private ParticleSystem dirtPs, dustPs;
    private int layerId;

    private IntestineBossDirector director;

    private void Awake()
    {
        director = GetComponent<IntestineBossDirector>();
        dirtPs = MakeSystem("DirtBurstFX", true);
        dustPs = MakeSystem("FallingDustFX", false);
    }

    // 파티클 시스템을 코드로 만듦 (방출은 Emit으로 직접 함)
    private ParticleSystem MakeSystem(string objName, bool drag)
    {
        GameObject go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 800;
        main.startLifetime = 1f;
        main.startSpeed = 0f;
        main.startSize = 0.1f;
        main.gravityModifier = drag ? dirtGravity : 0f;   // 튄 흙은 포물선으로 떨어짐

        var em = ps.emission; em.enabled = false;
        var sh = ps.shape; sh.enabled = false;

        // 끝으로 갈수록 작아지고 사라짐
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

        if (drag)
        {
            // 튀어나간 흙이 점점 느려지도록
            var lv = ps.limitVelocityOverLifetime; lv.enabled = true;
            lv.limit = 0.3f; lv.dampen = 0.1f;
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.material = new Material(Shader.Find("Sprites/Default"));   // 그림 없이 네모 알갱이
        r.sortingOrder = sortingOrder;

        ps.Play();
        return ps;
    }

    // 보스/꼬리가 구멍으로 나오거나 들어갈 때 부름. duration = 움직이는 시간, intensity = 크기 배율
    public void Play(float duration, float intensity, params BossHole[] holes)
    {
        float k = Mathf.Max(0.3f, intensity);
        if (holes != null && holes.Length > 0 && holes[0] != null) SetLayer(holes[0].SortingLayerId);

        if (dirtBurst)
            foreach (BossHole h in holes)
                if (h != null) StartCoroutine(DirtRoutine(h, duration, k));
        if (shake) StartCoroutine(ShakeRoutine(duration));
        if (fallingDust) StartCoroutine(DustRoutine(duration + dustExtraTime, k));
    }

    private void SetLayer(int id)
    {
        if (id == layerId) return;
        layerId = id;
        if (dirtPs != null) dirtPs.GetComponent<ParticleSystemRenderer>().sortingLayerID = id;
        if (dustPs != null) dustPs.GetComponent<ParticleSystemRenderer>().sortingLayerID = id;
    }

    // ---------- 구멍에서 흙 튀김 ----------
    private IEnumerator DirtRoutine(BossHole hole, float duration, float k)
    {
        Burst(hole, 1f, k);
        int mids = Mathf.Max(0, midBursts);
        for (int i = 1; i <= mids; i++)
        {
            yield return new WaitForSeconds(duration / (mids + 1));
            if (hole == null) yield break;
            Burst(hole, 0.5f, k);   // 도중에는 조금 약하게
        }
    }

    private void Burst(BossHole hole, float amount, float k)
    {
        Vector2 dir = hole.Direction;
        Vector2 side = new Vector2(-dir.y, dir.x);
        float holeScale = Mathf.Abs(hole.transform.lossyScale.x);
        int n = Mathf.RoundToInt(burstCount * amount * Mathf.Lerp(1f, k, 0.5f));
        for (int i = 0; i < n; i++)
        {
            float ang = Random.Range(-burstSpread, burstSpread);
            Vector2 v = (Vector2)(Quaternion.Euler(0f, 0f, ang) * dir) * Random.Range(burstSpeed.x, burstSpeed.y) * Mathf.Lerp(1f, k, 0.4f);
            Vector2 pos = Gut3D.G(hole.transform.position) + side * Random.Range(-holeHalfWidth, holeHalfWidth) * holeScale + dir * 0.2f;

            var ep = new ParticleSystem.EmitParams();
            ep.position = Gut3D.W(pos, hole.transform.position.y + Random.Range(0f, 0.5f));
            ep.velocity = new Vector3(v.x, Random.Range(1f, 3f), v.y);   // 바닥 방향 + 위로 튐
            ep.startSize = Random.Range(burstSize.x, burstSize.y) * Mathf.Lerp(1f, k, 0.6f);
            ep.startLifetime = Random.Range(burstLife.x, burstLife.y);
            ep.startColor = dirtColors != null && dirtColors.Length > 0 ? dirtColors[Random.Range(0, dirtColors.Length)] : Color.gray;
            dirtPs.Emit(ep, 1);
        }
    }

    // ---------- 화면 떨림 ----------
    private IEnumerator ShakeRoutine(float duration)
    {
        CameraFollowing.Shake(shakeBurst);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            CameraFollowing.Shake(shakeHoldRate * Time.deltaTime);   // 카메라 쪽에서 줄어드는 만큼 보충해서 움직이는 동안 유지
            yield return null;
        }
    }

    // ---------- 위에서 떨어지는 흙가루 ----------
    private IEnumerator DustRoutine(float duration, float k)
    {
        Camera cam = Camera.main;
        float carry = 0f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (cam == null) cam = Camera.main;   // (아래에서 바닥 높이도 매번 읽음)
            if (cam == null) yield break;

            // 화면에 보이는 바닥 위 높은 곳에서 흙가루가 떨어짐
            Rect view = Ground3D.ViewRect(cam); // 화면에 보이는 바닥 범위 (x, z)
            float floorY = director != null ? director.FloorY : transform.position.y;

            carry += dustPerSecond * Mathf.Lerp(1f, k, 0.5f) * Time.deltaTime;
            int n = Mathf.FloorToInt(carry);
            carry -= n;
            for (int i = 0; i < n; i++)
            {
                var ep = new ParticleSystem.EmitParams();
                ep.position = new Vector3(Random.Range(view.xMin, view.xMax), floorY + dustHeight + Random.Range(0f, 0.6f), Random.Range(view.yMin, view.yMax));
                ep.velocity = new Vector3(Random.Range(-0.3f, 0.3f), -Random.Range(dustFallSpeed.x, dustFallSpeed.y), Random.Range(-0.3f, 0.3f));
                ep.startSize = Random.Range(dustSize.x, dustSize.y);
                ep.startLifetime = Random.Range(dustLife.x, dustLife.y);
                Color col = dustColor;
                if (dirtColors != null && dirtColors.Length > 0) col = Color.Lerp(dustColor, dirtColors[Random.Range(0, dirtColors.Length)], 0.5f);
                col.a = dustColor.a;
                ep.startColor = col;
                dustPs.Emit(ep, 1);
            }
            yield return null;
        }
    }
}
