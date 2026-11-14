using UnityEngine;

// 심장 보스의 박동 애니메이션에 맞춰 쿵쿵 소리를 내는 스크립트.
public class BossBeatSound : MonoBehaviour
{
    [Header("Animator (비워두면 자식에서 자동으로 찾음)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string beatStateName = "HeartMonsterBeat";   // 박동 애니메이션 상태의 이름

    [Header("소리")]
    [SerializeField] private AudioClip lubClip;     // 첫 번째 '쿵' (BossHeartbeat_Lub.wav)
    [SerializeField] private AudioClip dubClip;     // 두 번째 '쿵' (BossHeartbeat_Dub.wav)
    [SerializeField, Range(0f, 4f)] private float volume = 1f;   // 1보다 크면 소리를 겹쳐 더 크게 냄

    [Header("소리가 나는 시점 (애니메이션 한 바퀴를 0~1로 봤을 때)")]
    [SerializeField, Range(0f, 1f)] private float lubPhase = 0.10f;   // 첫 번째 쿵: 몸이 커지기 직전 (8프레임 중 1번째 프레임 앞)
    [SerializeField, Range(0f, 1f)] private float dubPhase = 0.45f;   // 두 번째 쿵: 두 번째로 커지기 직전 (8프레임 중 4번째 프레임 앞)

    private float prevPhase = -1f;
    private int prevLoop = -1;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);

        // 박동 상태가 아니면(공격 예고, 죽음 등) 소리를 내지 않고 기준점을 초기화
        if (!info.IsName(beatStateName) || animator.IsInTransition(0))
        {
            prevPhase = -1f;
            prevLoop = -1;
            return;
        }

        int loop = Mathf.FloorToInt(info.normalizedTime);
        float phase = info.normalizedTime - loop;   // 0 ~ 1

        if (prevPhase >= 0f)
        {
            // 같은 바퀴 안에서 시점을 지났거나, 새 바퀴로 넘어오면서 지났는지 검사
            bool wrapped = loop != prevLoop;
            if (Crossed(prevPhase, phase, lubPhase, wrapped)) Play(lubClip);
            if (Crossed(prevPhase, phase, dubPhase, wrapped)) Play(dubClip);
        }
        prevPhase = phase;
        prevLoop = loop;
    }

    // prev -> cur 로 오는 사이에 point를 지났는지 (한 바퀴가 넘어가는 경우도 처리)
    private static bool Crossed(float prev, float cur, float point, bool wrapped)
    {
        if (!wrapped) return prev < point && cur >= point;
        return point > prev || point <= cur;
    }

    private void Play(AudioClip clip)
    {
        if (clip == null || volume <= 0f) return;

        // 볼륨이 1을 넘으면 같은 소리를 겹쳐서 재생
        float remaining = volume;
        while (remaining > 0.001f)
        {
            AudioSource.PlayClipAtPoint(clip, transform.position, Mathf.Min(1f, remaining));
            remaining -= 1f;
        }
    }
}