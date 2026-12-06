using System.Collections;
using UnityEngine;

// 자고 있다가 '혈관이 모두 끊기면' 또는 'HeartNode를 순서대로 모두 터뜨리면' 또는 '기둥에 묶인 끈(HeartTether)이 모두 끊기면' 깨어나는 보스 (보스 루트에 붙임)
// - 자식에 HeartTether 기둥이 있으면 기둥 끈 방식이 가장 먼저 (혈관과 HeartNode 퍼즐은 꺼짐)
// - 보스에 HeartNodePuzzle이 붙어 있으면 HeartNode 퍼즐 방식 (혈관은 자동으로 꺼짐)
// - 처음에는 눈을 감고 자는 상태: 피해를 받지 않고, 방에 들어오거나 맞아도 깨어나지 않음
// - 자식으로 달린 BossVein이 전부 끊기면 눈을 뜨는 애니메이션 후 깨어나서 패턴 시작
// - 혈관(BossVein 자식)이 하나도 없으면 아무 것도 하지 않음 (평소처럼 방에 들어오면 깨어남)
// 3D 버전: 3D Rigidbody를 쓰는 경우를 지원 (보스 루트에는 Rigidbody를 두지 않는 것을 권장: 공 판정이 혈관 대신 보스를 때림)
[RequireComponent(typeof(EnemyHealth))]
public class BossVeinSleep : MonoBehaviour
{
    [Header("혈관 사용")]
    [Tooltip("끄면 혈관이 모두 사라지고(꺼짐) 보스는 혈관 없이 평소처럼 방에 들어오면 깨어남. 켜면 혈관을 다 끊어야 깨어남. 보스가 생성될 때 읽음")]
    [SerializeField] private bool veinsEnabled = true;

    [Header("HeartNode 퍼즐")]
    [Tooltip("비워두면 같은 오브젝트의 HeartNodePuzzle을 자동으로 씀. 퍼즐이 있으면 혈관 대신 HeartNode를 모두 터뜨려야 깨어남")]
    [SerializeField] private HeartNodePuzzle heartNodePuzzle;

    [Header("깨어나는 연출")]
    [SerializeField] private Animator animator;                // 비워두면 자식에서 자동으로 찾음
    [SerializeField] private string wakeTrigger = "Wake";      // Animator의 Trigger 이름 (눈 뜨는 애니메이션)
    [SerializeField] private string sleepStateName = "HeartBossSleep";  // Animator에서 자는 상태의 이름
    [SerializeField] private string wakeStateName = "HeartBossWake";    // Animator에서 눈 뜨는 상태의 이름 (Trigger로 안 넘어갈 때 직접 재생하는 데 사용)
    [SerializeField] private float delayBeforeWake = 0.8f;     // 마지막 혈관이 끊긴 뒤, 눈 뜨기 시작하기까지 잠깐 정적(초)
    [SerializeField] private float wakeAnimTime = 0.7f;        // 눈 뜨는 애니메이션 길이(초). 이 시간이 지나면 패턴 시작 (8프레임 ÷ Samples 12 ≈ 0.67)
    [SerializeField] private string wakeSfx = "BossWake";      // 깨어날 때 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 4f)] private float wakeVolume = 1f;

    [Header("자는 동안 맞았을 때 (공격 불가)")]
    [Tooltip("자는 동안 공에 맞으면 나는 '공격 불가' 소리 (AudioLoader 이름, 비우면 없음)")]
    [SerializeField] private string immuneSfx = "BossImmune";
    [SerializeField, Range(0f, 4f)] private float immuneVolume = 1f;
    [Tooltip("소리가 너무 자주 겹치지 않게 하는 최소 간격(초)")]
    [SerializeField] private float immuneSfxCooldown = 0.15f;
    [Tooltip("자는 동안 맞으면 머리 위에 띄울 글자 (비우면 없음)")]
    [SerializeField] private string immuneText = "";
    private float nextImmuneSfxTime;

    [Header("혈관이 끊길 때 보스가 밀려나는 것 방지")]
    [SerializeField] private float pinSeconds = 1f;            // 혈관이 끊긴 뒤 이 시간 동안 보스를 끊기기 직전 자리에 붙잡아 둠 (0이면 끔)

    [Header("디버그")]
    [SerializeField] private bool logMoves = false;             // 보스가 갑자기 옮겨지면 Console에 원인 단서를 남김

    [Header("혈관이 끊길 때 보스 반응")]
    [SerializeField] private float flinchDuration = 0.18f;     // 몸이 움찔하는 시간 (0이면 없음)
    [SerializeField] private float flinchStrength = 0.08f;     // 움찔하는 세기(거리)

    private EnemyHealth health;
    private EnemySleep sleep;
    private BossVein[] veins;
    private HeartTether[] tethers;
    private bool usePuzzle;
    private int remaining;
    private Transform visual;
    private bool waking;
    private Vector3 lastPosition;   // 바로 전 프레임의 위치 (밀려나기 전 자리를 알기 위해)
    private float pinUntil;         // 이 시간까지 위치를 붙잡아 둠
    private Vector3 pinPosition;

    public int RemainingVeins => remaining;
    public bool IsWaking => waking;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        // Animator가 여러 개 있을 수 있어서(루트와 Visual 등), 'Wake' Trigger가 있는 것을 고름
        if (animator == null || !HasTrigger(animator, wakeTrigger))
        {
            foreach (Animator a in GetComponentsInChildren<Animator>(true))
                if (HasTrigger(a, wakeTrigger)) { animator = a; break; }
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }

        veins = GetComponentsInChildren<BossVein>(true);
        tethers = GetComponentsInChildren<HeartTether>(true);
        if (heartNodePuzzle == null) heartNodePuzzle = GetComponent<HeartNodePuzzle>();
        if (tethers.Length > 0 && heartNodePuzzle != null) heartNodePuzzle.enabled = false;   // 기둥 끈이 있으면 HeartNode 퍼즐 대신
        usePuzzle = tethers.Length == 0 && heartNodePuzzle != null && heartNodePuzzle.enabled;
        if (usePuzzle || tethers.Length > 0)
        {
            // HeartNode 퍼즐이나 기둥 끈을 쓰면 혈관은 쓰지 않음
            foreach (BossVein v in veins) if (v != null) v.gameObject.SetActive(false);
            veins = new BossVein[0];
        }
        else if (!veinsEnabled)
        {
            // 혈관을 끔: 그림과 콜라이더가 모두 사라지고, 혈관이 없는 보스처럼 동작
            foreach (BossVein v in veins) if (v != null) v.gameObject.SetActive(false);
            enabled = false;
            return;
        }
        if (!usePuzzle && veins.Length == 0 && tethers.Length == 0)
        {
            enabled = false;   // 혈관도 퍼즐도 없는 보스는 평소 방식대로
            return;
        }

        // 자는 상태는 EnemySleep이 맡음. 없으면 붙임. 방/피격으로는 깨어나지 않게 잠금
        sleep = GetComponent<EnemySleep>();
        if (sleep == null) sleep = gameObject.AddComponent<EnemySleep>();
        sleep.Locked = true;
        health.Invulnerable = true;
        health.InvulnerableHit += OnHitWhileSleeping;

        // 움찔하며 흔들 대상: 그림이 붙은 자식(Visual). 보스 루트는 절대 흔들지 않음 (루트를 흔들면 보스가 옮겨짐)
        if (animator != null && animator.transform != transform) visual = animator.transform;
        else
        {
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && sr.transform != transform) visual = sr.transform;
        }

        if (usePuzzle)
        {
            heartNodePuzzle.Solved += OnPuzzleSolved;
            return;
        }
        if (tethers.Length > 0)
        {
            remaining = tethers.Length;
            foreach (HeartTether t in tethers)
            {
                t.Bind(transform);
                t.Cut += OnTetherCut;
            }
            return;
        }
        remaining = veins.Length;
        foreach (BossVein v in veins) v.Cut += OnVeinCut;
    }

    // HeartNode를 찾지 못하면 퍼즐 없이 평소처럼 (방에 들어오면 깨어남)
    private void Start()
    {
        if (!usePuzzle) return;
        if (heartNodePuzzle.Collect() > 0) return;
        Debug.LogWarning("[BossVeinSleep] HeartNodePuzzle이 HeartNode를 하나도 못 찾았어요. 퍼즐 없이 평소처럼 동작합니다.", this);
        heartNodePuzzle.Solved -= OnPuzzleSolved;
        usePuzzle = false;
        sleep.Locked = false;
        health.Invulnerable = false;
        enabled = false;
    }

    private void OnPuzzleSolved()
    {
        if (waking) return;
        if (flinchDuration > 0f && visual != null) StartCoroutine(Flinch());
        StartCoroutine(WakeRoutine());
    }

    private static bool HasTrigger(Animator a, string name)
    {
        if (a == null || a.runtimeAnimatorController == null || string.IsNullOrEmpty(name)) return false;
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.name == name && p.type == AnimatorControllerParameterType.Trigger) return true;
        return false;
    }

    private void OnDestroy()
    {
        if (health != null) health.InvulnerableHit -= OnHitWhileSleeping;
        if (heartNodePuzzle != null) heartNodePuzzle.Solved -= OnPuzzleSolved;
        if (tethers != null) foreach (HeartTether t in tethers) if (t != null) t.Cut -= OnTetherCut;
        if (veins == null) return;
        foreach (BossVein v in veins) if (v != null) v.Cut -= OnVeinCut;
    }

    // 매 프레임 자리를 기억해 두고, 혈관이 끊긴 직후에는 그 자리로 되돌림
    // (배치할 때 옮기는 것은 막지 않음: 혈관이 끊기기 전에는 아무것도 고정하지 않음)
    private void LateUpdate()
    {
        if (logMoves && Time.timeSinceLevelLoad > 1f && Vector3.Distance(transform.position, lastPosition) > 0.05f)
        {
            Rigidbody rb = GetComponent<Rigidbody>();
            Debug.LogWarning($"[BossVeinSleep] 보스 위치가 갑자기 바뀜: {lastPosition} → {transform.position} " +
                             $"(부모={(transform.parent != null ? transform.parent.name : "없음")}, " +
                             $"rb={(rb != null ? (rb.isKinematic ? "Kinematic" : "Dynamic") : "없음")}, 남은 혈관={remaining}, 깨어나는 중={waking})", this);
        }

        if (Time.time < pinUntil)
        {
            transform.position = pinPosition;
            Rigidbody rb = GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;   // 3D 물리로 밀리던 속도도 지움
        }
        lastPosition = transform.position;
    }

    private void OnTetherCut(HeartTether tether) => OnVeinCut(null);   // 끈이 끊김 = 혈관이 끊긴 것과 같게 셈

    private void OnVeinCut(BossVein vein)
    {
        if (pinSeconds > 0f && !waking)
        {
            pinPosition = lastPosition;                 // 끊기기 직전 프레임의 자리
            pinUntil = Time.time + pinSeconds;
            transform.position = pinPosition;
        }

        remaining--;
        if (flinchDuration > 0f && visual != null) StartCoroutine(Flinch());
        if (remaining <= 0 && !waking) StartCoroutine(WakeRoutine());
    }

    private IEnumerator Flinch()
    {
        Vector3 start = visual.localPosition;   // 움찔하기 직전의 자리를 기준으로 흔들고, 끝나면 그 자리로 되돌림
        float t = 0f;
        while (t < flinchDuration && visual != null)
        {
            t += Time.deltaTime;
            float k = 1f - t / flinchDuration;
            visual.localPosition = start + (Vector3)(Random.insideUnitCircle * flinchStrength * k);
            yield return null;
        }
        if (visual != null) visual.localPosition = start;
    }

    private IEnumerator WakeRoutine()
    {
        waking = true;
        // 컷씬이 붙어 있으면: 카메라가 보스로 이동 + 레터박스 등장 (그 시간만큼 기다리는 것을 대신함)
        // (보스가 자는 동안 EnemySleep이 컴포넌트를 꺼 두므로 enabled 대신 Play Cutscene 체크 칸으로 판단)
        BossWakeCutscene cutscene = GetComponent<BossWakeCutscene>();
        if (cutscene != null && !cutscene.PlayCutscene) cutscene = null;
        if (cutscene != null) yield return cutscene.Intro();
        else yield return new WaitForSeconds(delayBeforeWake);

        if (animator == null)
            Debug.LogWarning("[BossVeinSleep] Animator를 못 찾았어요. 눈 뜨는 연출이 나오지 않아요.", this);
        else
        {
            bool hasParam = false;
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == wakeTrigger && p.type == AnimatorControllerParameterType.Trigger) hasParam = true;
            if (!hasParam)
                Debug.LogWarning($"[BossVeinSleep] Animator에 '{wakeTrigger}' Trigger 파라미터가 없어요. (대소문자 확인)", this);

            animator.SetTrigger(wakeTrigger);
            Debug.Log($"[BossVeinSleep] 깨어남 시작: Wake Trigger 발사 (Animator={animator.name})");

            // Trigger가 Sleep → Wake 전환을 못 일으켰으면(전환 조건 설정 문제 등) 눈 뜨는 상태를 직접 재생
            yield return null; yield return null; yield return null;
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(0);
            if (!animator.IsInTransition(0) && st.IsName(sleepStateName) && !string.IsNullOrEmpty(wakeStateName))
            {
                Debug.LogWarning("[BossVeinSleep] Wake Trigger로 상태가 안 넘어가서 눈 뜨는 상태를 직접 재생합니다. " +
                                 "Animator의 Sleep → Wake 전환 조건(Wake)과 Has Exit Time을 확인하세요.", this);
                animator.Play(wakeStateName, 0, 0f);
            }
        }
        PlayWakeSound();

        yield return new WaitForSeconds(wakeAnimTime);

        // 컷씬: 포효 → 레터박스가 빠지면서 동시에 깨어남(체력바 등장)
        if (cutscene != null)
        {
            yield return cutscene.Roar(animator);
            cutscene.Outro(this);
        }

        health.Invulnerable = false;
        sleep.Unlock();   // 이때부터 BossController 등이 켜져 패턴 시작, 체력바도 나타남
    }

    // 자는 동안(깨어나기 전) 맞으면 '공격 불가' 소리
    private void OnHitWhileSleeping(EnemyHealth h)
    {
        if (waking || sleep == null || !sleep.Locked) return;
        if (Time.time < nextImmuneSfxTime) return;
        nextImmuneSfxTime = Time.time + immuneSfxCooldown;
        if (!string.IsNullOrEmpty(immuneSfx) && immuneVolume > 0f && AudioManager.Inst != null)
            AudioManager.Inst.PlaySFX(immuneSfx, Random.Range(0.95f, 1.05f), immuneVolume);
        if (!string.IsNullOrEmpty(immuneText))
            EnemyHealth.Popup(immuneText, transform.position + Vector3.up * 1.5f, new Color(0.75f, 0.8f, 0.9f));
    }

    private void PlayWakeSound()
    {
        if (string.IsNullOrEmpty(wakeSfx) || wakeVolume <= 0f || AudioManager.Inst == null) return;
        AudioManager.Inst.PlaySFX(wakeSfx, 1f, wakeVolume); // 볼륨 1 초과는 겹쳐 재생
    }
}