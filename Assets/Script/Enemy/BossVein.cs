using UnityEngine;

// 자고 있는 보스에 이어진 혈관. 한 번 맞으면 끊어져서 사라진다.
// 프리팹 구성: SpriteRenderer(혈관 그림) + Collider2D + EnemyHealth(체력 1) + BossVein
// EnemyHealth를 그대로 쓰므로 플레이어의 공이 일반 적과 똑같이 때려서 끊을 수 있다.
[RequireComponent(typeof(EnemyHealth))]
public class BossVein : MonoBehaviour
{
    [Header("끊어지는 연출")]
    [SerializeField] private Sprite[] cutFrames;       // Vein_Cut_Sheet를 자른 스프라이트 4장 (비워도 됨)
    [SerializeField] private float cutFps = 14f;
    [SerializeField] private AudioClip cutClip;        // 끊어지는 소리 (BossVeinCut.wav)
    [SerializeField, Range(0f, 4f)] private float cutVolume = 0.9f;

    // 끊어졌을 때 보스(BossVeinSleep)가 받아서 셈
    public event System.Action<BossVein> Cut;

    private EnemyHealth health;
    private SpriteRenderer sprite;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        health.Died += OnDied;
    }

    private void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
    }

    private void OnDied(EnemyHealth h)
    {
        // 혈관 오브젝트는 곧바로 지워지므로, 끊기는 연출은 별도 오브젝트로 남김
        SpriteFrameEffect.Spawn(cutFrames, cutFps, transform.position, transform.rotation,
                                transform.lossyScale, sprite);
        PlaySound();
        Cut?.Invoke(this);
    }

    private void PlaySound()
    {
        if (cutClip == null) return;
        float remain = cutVolume;
        while (remain > 0.001f)
        {
            float v = Mathf.Min(1f, remain);
            remain -= v;
            AudioSource.PlayClipAtPoint(cutClip, transform.position, v);
        }
    }
}