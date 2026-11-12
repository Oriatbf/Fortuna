using UnityEngine;

// 심장 모양 보스가 두근두근 뛰는 모션.
public class BossHeartbeat : MonoBehaviour
{
    [Header("대상 (비워두면 자식의 SpriteRenderer를 자동으로 찾음)")]
    [SerializeField] private Transform visual;

    [Header("박동")]
    [SerializeField] private float beatsPerMinute = 70f;          // 체력이 가득 찼을 때 1분에 몇 번 뛰는지
    [SerializeField] private float beatsPerMinuteLowHealth = 130f;// 체력이 거의 없을 때의 박동 수
    [SerializeField] private float firstBeatSize = 0.12f;         // 첫 번째 '두근'이 커지는 정도 (0.01 = 1%)
    [SerializeField] private float secondBeatSize = 0.07f;        // 두 번째 '두근'이 커지는 정도 (0.01 = 1%)

    private EnemyHealth health;
    private Vector3 baseScale;
    private float beatPhase;   // 0 ~ 1 : 한 번 뛰는 동안의 진행도

    // true인 동안은 박동을 멈추고 크기에 손대지 않음 (패턴 예고 중에 BossController가 사용)
    public bool Paused { get; set; }

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();

        if (visual == null)
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null) visual = sr.transform;
        }

        if (visual == null || visual == transform)
        {
            Debug.LogWarning("BossHeartbeat: 그림이 붙은 '자식' 오브젝트가 필요해요.", this);
            enabled = false;
            return;
        }

        baseScale = visual.localScale;
    }

    private void Update()
    {
        if (Paused)
        {
            beatPhase = 0f;   // 멈췄다가 다시 시작할 때 '두근'부터 시작하도록
            return;
        }

        // 체력이 줄수록 박동이 빨라짐
        float healthRatio = health != null ? health.HealthRatio : 1f;
        float bpm = Mathf.Lerp(beatsPerMinuteLowHealth, beatsPerMinute, healthRatio);

        beatPhase += bpm / 60f * Time.deltaTime;
        beatPhase -= Mathf.Floor(beatPhase);   // 0 ~ 1 사이로 유지

        // 첫번째 두근 - 두번째 두근 - 나머지는 쉬는 시간
        float pulse = firstBeatSize * Bump(beatPhase, 0.08f, 0.06f)
                    + secondBeatSize * Bump(beatPhase, 0.30f, 0.06f);

        visual.localScale = baseScale * (1f + pulse);
    }

    // center 지점에서 1이고 양옆으로 부드럽게 0으로 줄어드는 종 모양 곡선
    private static float Bump(float t, float center, float width)
    {
        float x = (t - center) / width;
        return Mathf.Exp(-x * x);
    }

    private void OnDisable()
    {
        if (visual != null && visual != transform) visual.localScale = baseScale;
    }
}