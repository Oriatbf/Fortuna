using System;
using UnityEngine;

// 꼬리에 박힌 보석 하나. 공이 맞으면 체력이 닳고, 0이 되면 깨짐.
// 프리팹 구성: SpriteRenderer + Rigidbody2D(Static) + CircleCollider2D + StatusHolder + EnemyHealth(최대 체력 = 보석 체력) + 이 스크립트
// (Rigidbody2D가 꼭 있어야 공이 꼬리가 아니라 보석을 맞힘)
// 콜라이더는 보석 그림의 가운데에 오도록: Offset Y 약 0.5, Radius 약 0.3 (그림 Pivot이 Bottom이라 위로 올려야 함)
[RequireComponent(typeof(EnemyHealth))]
public class TailGem : MonoBehaviour
{
    [Header("그림")]
    [SerializeField] private Sprite[] idleFrames;        // TailGem_Idle 4장
    [SerializeField] private Sprite[] breakFrames;       // TailGem_Break 6장
    [SerializeField] private float idleFps = 6f;
    [SerializeField] private float breakFps = 14f;

    [Header("소리 (비워 두면 무음)")]
    [SerializeField] private AudioClip breakClip;
    [SerializeField, Range(0f, 2f)] private float breakVolume = 1f;

    public event Action<TailGem> Broken;
    public SpriteRenderer Renderer => sr;

    private EnemyHealth health;
    private SpriteRenderer sr;
    private Collider2D[] cols;
    private float animTime;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        sr = EnemyHitFlash.FindBodySprite(gameObject);
        cols = GetComponents<Collider2D>();
        health.Died += OnDied;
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
    }

    // 꼬리가 벽 안에 숨어 있을 때는 맞지 않게 함
    public void SetExposed(bool exposed)
    {
        foreach (Collider2D c in cols) c.enabled = exposed;
        health.Invulnerable = !exposed;
    }

    private void OnDied(EnemyHealth h)
    {
        if (sr != null && breakFrames != null && breakFrames.Length > 0)
            SpriteFrameEffect.Spawn(breakFrames, breakFps, transform.position, transform.rotation, transform.lossyScale, sr);
        if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position, breakVolume);
        Broken?.Invoke(this);
    }
}
