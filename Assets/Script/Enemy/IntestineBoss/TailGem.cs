using System;
using UnityEngine;

// 꼬리에 박힌 보석 하나. 공이 맞으면 체력이 닳고, 0이 되면 깨짐. (3D 버전)
// 프리팹 구성: 루트(Rigidbody(Is Kinematic) + Sphere Collider + StatusHolder + EnemyHealth + 이 스크립트)
//              └ 자식 'Visual' (SpriteRenderer)
// - 루트(판정)는 화면에서 보석이 보이는 자리 바로 아래 바닥에, 그림(Visual)은 꼬리 그림 위에 놓임 (IntestineTail이 매 프레임 놓아 줌)
// - Rigidbody가 꼭 있어야 공이 보석을 적으로 맞힘. 없으면 자동으로 붙임
[RequireComponent(typeof(EnemyHealth))]
public class TailGem : MonoBehaviour
{
    [Header("그림")]
    [SerializeField] private Sprite[] idleFrames;        // TailGem_Idle 4장
    [SerializeField] private Sprite[] breakFrames;       // TailGem_Break 6장
    [SerializeField] private float idleFps = 6f;
    [SerializeField] private float breakFps = 14f;

    [Header("보호 상태 (다른 보석이 깨진 직후 잠시 안 깨짐)")]
    [Tooltip("보호 중일 때 보석 그림 색 (어둡게 해서 지금은 못 깬다는 걸 보여 줌)")]
    [SerializeField] private Color protectedTint = new Color(0.45f, 0.42f, 0.5f, 1f);
    [Tooltip("보호 중 색이 은은하게 깜빡이는 속도 (0 = 깜빡임 없음)")]
    [SerializeField] private float protectedPulseSpeed = 3f;

    [Header("소리 (비워 두면 무음)")]
    [SerializeField] private AudioClip breakClip;
    [SerializeField, Range(0f, 2f)] private float breakVolume = 1f;

    public event Action<TailGem> Broken;
    public SpriteRenderer Renderer => sr;

    private EnemyHealth health;
    private SpriteRenderer sr;
    private Collider[] cols;
    private Transform visual;   // 보석 그림 (자식). 그림이 루트에 있으면 루트
    private float animTime;
    private bool exposedFlag;
    private bool protectedFlag;
    private Color baseColor = Color.white;
    public bool IsProtected => protectedFlag;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        sr = EnemyHitFlash.FindBodySprite(gameObject);
        visual = sr != null ? sr.transform : transform;
        if (visual == transform)
            Debug.LogWarning("[TailGem] 보석 그림(SpriteRenderer)이 루트에 붙어 있습니다. 자식 'Visual'로 옮겨야 판정이 화면과 맞습니다.", this);
        cols = GetComponentsInChildren<Collider>(true);
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        health.Died += OnDied;
        if (sr != null) baseColor = sr.color;
        animTime = UnityEngine.Random.value * 4f;   // 보석마다 반짝이는 타이밍을 다르게
    }

    private void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    private void Update()
    {
        if (sr == null || idleFrames == null || idleFrames.Length == 0) return;
        animTime += Time.deltaTime * idleFps;
        sr.sprite = idleFrames[(int)animTime % idleFrames.Length];
        if (protectedFlag)
        {
            float k = protectedPulseSpeed > 0f ? 0.5f + 0.5f * Mathf.Sin(Time.time * protectedPulseSpeed) : 0f;
            sr.color = Color.Lerp(protectedTint, Color.Lerp(protectedTint, baseColor, 0.35f), k);
        }
    }

    // IntestineTail이 매 프레임 부름: 그림은 꼬리 위, 판정은 그 아래 바닥
    public void Place(Vector3 visualPos, Quaternion visualRot, Vector3 groundPos)
    {
        if (visual != transform)
        {
            visual.SetPositionAndRotation(visualPos, visualRot);
            // 그림의 Pivot(아래쪽, 꼬리에 박힌 곳)이 아니라 보석 그림 '가운데' 아래 바닥에 판정을 둠
            if (sr != null && sr.sprite != null) groundPos = Gut3D.OnPlaneUnder(sr.bounds.center, groundPos.y);
            transform.position = groundPos;
            transform.rotation = Quaternion.identity;
            visual.SetPositionAndRotation(visualPos, visualRot);   // 루트를 옮겨도 그림은 제자리
        }
        else transform.SetPositionAndRotation(visualPos, visualRot);
    }

    // 꼬리가 벽 안에 숨어 있을 때는 맞지 않게 함
    public void SetExposed(bool exposed)
    {
        exposedFlag = exposed;
        foreach (Collider c in cols) if (c != null) c.enabled = exposed;
        ApplyInvulnerable();
    }

    // 다른 보석이 깨진 직후 잠깐 깨지지 않게 함 (공은 그대로 튕겨 나감). IntestineTail이 부름
    public void SetProtected(bool on)
    {
        protectedFlag = on;
        if (!on && sr != null) sr.color = baseColor;
        ApplyInvulnerable();
    }

    private void ApplyInvulnerable()
    {
        if (health != null) health.Invulnerable = !exposedFlag || protectedFlag;
    }

    private void OnDied(EnemyHealth h)
    {
        if (sr != null && breakFrames != null && breakFrames.Length > 0)
            SpriteFrameEffect.Spawn(breakFrames, breakFps, visual.position, visual.rotation, visual.lossyScale, sr);
        if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position, breakVolume);
        Broken?.Invoke(this);
    }
}
