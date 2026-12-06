using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

// 펑 터지며 죽는 연출
//  1) 놀란 표정으로 굳음  2) 빠르게 몇 번 점멸  3) 펑! 소리 + 연기 + 별 모양 파티클이 짧은 포물선을 그리며 사라짐
// 적 프리팹에 붙이면 EnemyHealth가 죽을 때 이 연출을 재생하고, 끝나면 적을 지움.
// (붙이지 않은 적은 예전처럼 사망 모션을 재생)
public class EnemyPopDeath : MonoBehaviour
{
    [Header("1) 굳기")]
    [Tooltip("놀란 표정 그림. 비워 두면 죽는 순간의 그림에서 그대로 멈춤 (피격 시트의 놀란 프레임을 끌어다 놓으면 가장 좋음)")]
    [SerializeField] private Sprite freezePose;
    [SerializeField] private float freezeTime = 0.35f;     // 굳어 있는 시간(초)

    [Header("2) 점멸")]
    [SerializeField] private int blinkCount = 4;           // 깜빡이는 횟수
    [SerializeField] private float blinkInterval = 0.05f;  // 켜짐/꺼짐 한 번의 길이(초)

    [Header("3) 터짐")]
    [Tooltip("터지는 소리 파일. 비워 두면 아래 SFX 이름을 AudioManager에서 찾음")]
    [SerializeField] private AudioClip popClip;
    [SerializeField] private string popSfxName = "EnemyPopDeath";       // AudioManager에 등록된 효과음 이름 (비워 두면 소리 없음)
    [SerializeField, Range(0f, 1f)] private float popVolume = 1f;
    [SerializeField] private float effectHeight = 0.6f;    // 이펙트가 터지는 높이 (발 기준, 몸 크기에 비례)
    [SerializeField] private float popShake = 0f;          // 터질 때 화면 흔들림 (0이면 없음)

    [Header("연기")]
    [SerializeField] private int smokeCount = 12;
    [SerializeField] private float smokeSize = 1.1f;
    [SerializeField] private Color smokeColor = new Color(0.82f, 0.82f, 0.86f, 0.9f);

    [Header("별")]
    [SerializeField] private int starCount = 7;
    [SerializeField] private float starSize = 0.38f;
    [SerializeField] private float starSpeed = 5f;         // 튀어 오르는 속도 (클수록 높고 멀리)
    [SerializeField] private float starGravity = 1.6f;     // 클수록 포물선이 짧고 빨리 떨어짐
    [SerializeField] private Color starColor = new Color(1f, 0.92f, 0.4f, 1f);

    private const int SmokeOrder = 28, StarOrder = 29;

    private bool begun;
    private static Texture2D softTex, starTex;
    private static Material smokeMat, starMat;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { softTex = null; starTex = null; smokeMat = null; starMat = null; }

    // EnemyHealth가 연출이 끝나는 시각에 적을 지우기 위해 읽음
    public float TotalDuration => freezeTime + blinkCount * blinkInterval * 2f + 0.2f;

    public void Begin()
    {
        if (begun) return;
        begun = true;
        StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        SpriteRenderer[] sprites = GetComponentsInChildren<SpriteRenderer>();
        SpriteRenderer main = GetComponentInChildren<SpriteRenderer>();

        // 1) 굳기: 애니메이션을 멈추고 놀란 그림으로 고정, 바라보는 방향도 고정
        EnemyAnimation anim = GetComponent<EnemyAnimation>();
        if (anim != null) anim.LockFacing(TotalDuration);

        Animator animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            if (freezePose != null && main != null)
            {
                animator.enabled = false;
                main.sprite = freezePose;
            }
            else animator.speed = 0f;   // 지금 그림에서 그대로 멈춤
        }
        yield return new WaitForSeconds(freezeTime);

        // 2) 점멸: 빠르게 꺼졌다 켜졌다
        for (int i = 0; i < blinkCount; i++)
        {
            SetVisible(sprites, false);
            yield return new WaitForSeconds(blinkInterval);
            SetVisible(sprites, true);
            yield return new WaitForSeconds(blinkInterval);
        }

        // 3) 펑!
        SetVisible(sprites, false);
        Vector3 center = transform.position + Vector3.up * (effectHeight * transform.lossyScale.y);
        SpawnSmoke(center);
        SpawnStars(center);
        PlayPopSound();
        if (popShake > 0f) CameraFollowing.Shake(popShake);
    }

    private static void SetVisible(SpriteRenderer[] sprites, bool visible)
    {
        foreach (SpriteRenderer sr in sprites)
            if (sr != null) sr.enabled = visible;
    }

    private void PlayPopSound()
    {
        if (popClip != null)
        {
            // 카메라 위치에서 재생해서 거리 때문에 작게 들리지 않게 함
            Vector3 at = Camera.main != null ? Camera.main.transform.position : transform.position;
            AudioSource.PlayClipAtPoint(popClip, at, popVolume);
        }
        else if (!string.IsNullOrEmpty(popSfxName))
        {
            AudioManager.Inst.PlaySFX(popSfxName, 1f);
        }
    }

    // ───────── 연기 ─────────
    private void SpawnSmoke(Vector3 center)
    {
        ParticleSystem ps = NewSystem("PopSmoke", center);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(smokeSize * 0.6f, smokeSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = smokeColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = -0.05f;   // 연기라서 살짝 위로 올라감
        main.maxParticles = 64;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)smokeCount) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.25f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 1.25f)); // 점점 커짐

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = FadeGradient(0.15f);   // 0.15 지점부터 점점 투명해짐

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = SmokeOrder;
        renderer.sharedMaterial = GetSmokeMaterial();
        ConfigureRenderer(renderer);

        ps.Play();
        Destroy(ps.gameObject, 2f);
    }

    // ───────── 별 ─────────
    private void SpawnStars(Vector3 center)
    {
        ParticleSystem ps = NewSystem("PopStars", center);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(starSpeed * 0.65f, starSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(starSize * 0.7f, starSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(starColor, Color.Lerp(starColor, Color.white, 0.6f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = starGravity;   // 중력으로 짧은 포물선
        main.maxParticles = 32;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)starCount) });

        // 위쪽을 향한 원뿔: 위로 솟으면서 옆으로 퍼짐
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 45f;
        shape.radius = 0.1f;
        shape.rotation = new Vector3(-90f, 0f, 0f);   // 원뿔이 +Y(위)를 향하게

        var spin = ps.rotationOverLifetime;
        spin.enabled = true;
        spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);   // 빙글빙글 (라디안/초)

        // 끝에서 작아지며 사라짐
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.65f, 1f), new Keyframe(1f, 0f));
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = FadeGradient(0.6f);   // 0.6 지점부터 투명해짐

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sortingOrder = StarOrder;
        renderer.sharedMaterial = GetStarMaterial();
        ConfigureRenderer(renderer);

        ps.Play();
        Destroy(ps.gameObject, 2f);
    }

    private static ParticleSystem NewSystem(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);   // 설정하는 동안 재생되지 않게
        return ps;
    }

    private static void ConfigureRenderer(ParticleSystemRenderer r)
    {
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    // 수명의 holdUntil(0~1) 지점까지는 그대로, 거기서부터 끝까지 서서히 투명해지는 색 변화
    private static Gradient FadeGradient(float holdUntil)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, Mathf.Clamp01(holdUntil)), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // ───────── 코드로 만드는 그림/재질 ─────────
    private static Material GetSmokeMaterial()
    {
        if (smokeMat == null) smokeMat = MakeMaterial(GetSoftTexture(), false);
        return smokeMat;
    }

    private static Material GetStarMaterial()
    {
        if (starMat == null) starMat = MakeMaterial(GetStarTexture(), true);
        return starMat;
    }

    private static Material MakeMaterial(Texture tex, bool additive)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader) { name = "PopDeath (runtime)" };
        mat.mainTexture = tex;

        if (shader.name.StartsWith("Universal Render Pipeline"))
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetFloat("_Surface", 1f);                                  // Transparent
            mat.SetFloat("_Blend", additive ? 2f : 0f);                    // Additive / Alpha
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", Color.white);
        }
        return mat;
    }

    // 가장자리가 부드럽게 사라지는 흰색 원 (연기용)
    private static Texture2D GetSoftTexture()
    {
        if (softTex != null) return softTex;
        const int n = 64;
        softTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;   // 0(가운데) ~ 1(가장자리)
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);                                         // 부드러운 곡선
                softTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        softTex.Apply();
        return softTex;
    }

    // 별 모양(꼭짓점 5개) 흰색 그림
    private static Texture2D GetStarTexture()
    {
        if (starTex != null) return starTex;
        const int n = 64;
        starTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };

        // 바깥/안쪽 꼭짓점을 번갈아 놓은 10각형
        var poly = new Vector2[10];
        float c = (n - 1) * 0.5f;
        for (int i = 0; i < 10; i++)
        {
            float ang = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float r = (i % 2 == 0 ? 0.46f : 0.19f) * n;
            poly[i] = new Vector2(c + Mathf.Cos(ang) * r, c + Mathf.Sin(ang) * r);
        }

        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // 3x3로 쪼개서 가장자리를 부드럽게
                int hit = 0;
                for (int sy = 0; sy < 3; sy++)
                    for (int sx = 0; sx < 3; sx++)
                        if (Inside(poly, new Vector2(x + (sx + 0.5f) / 3f - 0.5f, y + (sy + 0.5f) / 3f - 0.5f))) hit++;
                starTex.SetPixel(x, y, new Color(1f, 1f, 1f, hit / 9f));
            }
        starTex.Apply();
        return starTex;
    }

    private static bool Inside(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                inside = !inside;
        return inside;
    }
}
