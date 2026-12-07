using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 보호막 사제: 주변에서 '현재 체력이 가장 낮은 적'에게 몇 초간 무적 보호막을 씌움 (적 루트에 붙임)
// 흐름
//  1) 쿨타임마다 범위 안의 적 중에서 대상 고르기 (체력이 낮은 순으로 TargetCount명. 보통 1명, 엘리트면 2명)
//  2) 시전 모션 + 사제에서 대상마다 빛줄기 (Cast Time 동안) → 이때 사제나 대상을 공격하면 막을 수 있음
//  3) 대상에게 보호막(ShieldBuff): Shield Duration 동안 모든 피해 무시
//  4) 사제가 죽으면 사제가 건 보호막이 모두 바로 깨짐
// 이동은 EnemyChase3D로 함 (Surround Radius를 크게 하면 플레이어와 거리를 두고 뒤에 머묾)
public class EnemyShieldCaster : MonoBehaviour
{
    [Header("대상 고르기")]
    [SerializeField] private float castRange = 10f;          // 이 거리 안의 적에게만 걸 수 있음
    [Tooltip("켜면 체력이 깎인 적에게만 검. 모두 체력이 가득하면 기다림")]
    [SerializeField] private bool onlyDamaged = true;
    [Tooltip("켜면 '남은 체력 비율'이 가장 낮은 적, 끄면 '남은 체력 수치'가 가장 낮은 적")]
    [SerializeField] private bool useHealthRatio = false;
    [SerializeField] private bool canShieldSelf = false;     // 자기 자신에게도 걸 수 있는지

    [Header("시간")]
    [SerializeField] private float firstCastDelay = 2f;      // 깨어난 뒤 첫 시전까지(초)
    [SerializeField] private float cooldown = 7f;            // 시전 간격(초). 보호막 시간보다 길게
    [SerializeField] private float castTime = 0.8f;          // 시전 시간(초). 이 동안 빛줄기가 보임
    [SerializeField] private float shieldDuration = 3f;      // 보호막 유지 시간(초)
    [SerializeField] private float retryInterval = 0.5f;     // 대상이 없을 때 다시 찾는 간격(초)

    [Header("보호막 모양")]
    [SerializeField] private Sprite shieldSprite;            // 비워두면 기본 구슬 그림을 코드가 만들어 씀
    [SerializeField] private Color shieldColor = new Color(1f, 0.85f, 0.4f, 0.9f);
    [SerializeField] private float shieldSize = 1.15f;       // 적 그림 크기 대비 배율
    [SerializeField] private float shieldTilt = 60f;         // 카메라 기울기와 같게
    [SerializeField] private float blinkTime = 0.6f;         // 끝나기 이 시간 전부터 깜빡임

    [Header("빛줄기 (시전 중)")]
    [SerializeField] private Color beamColor = new Color(1f, 0.85f, 0.4f, 0.8f);
    [SerializeField] private float beamWidth = 0.08f;

    [Header("소리 (AudioLoader 이름, 비우면 없음)")]
    [SerializeField] private string castSfx = "SupportEnemyBuff";
    [SerializeField] private string shieldSfx = "";
    [SerializeField, Range(0f, 4f)] private float volume = 1f;

    private EnemyHealth health;
    private EnemyAnimation anim;
    private SpriteRenderer sprite;
    private readonly List<LineRenderer> beams = new List<LineRenderer>(); // 대상마다 빛줄기 하나 (필요할 때 만듦)
    private float nextCastTime;
    private bool casting;
    private readonly List<ShieldBuff> given = new List<ShieldBuff>();

    // 한 번에 보호막을 거는 적 수 (서포트 엘리트면 MapGenerator가 늘림)
    public int TargetCount { get; set; } = 1;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        anim = GetComponent<EnemyAnimation>();
        sprite = GetComponentInChildren<SpriteRenderer>();
        if (health != null) health.Died += OnDied;
    }

    // 깨어날 때(EnemySleep이 다시 켤 때) 바로 쓰지 않게
    private void OnEnable() => nextCastTime = Time.time + firstCastDelay;

    private void OnDisable()
    {
        casting = false;
        HideBeams(0);
    }

    private void OnDestroy()
    {
        if (health != null) health.Died -= OnDied;
        BreakAll();
    }

    private void OnDied(EnemyHealth h)
    {
        StopAllCoroutines();
        casting = false;
        HideBeams(0);
        BreakAll();
    }

    // 사제가 건 보호막을 모두 깨뜨림
    private void BreakAll()
    {
        foreach (ShieldBuff b in given)
            if (b != null && b.Caster == this) b.Break();
        given.Clear();
    }

    private void Update()
    {
        if (casting || Time.time < nextCastTime) return;
        if (health != null && health.IsDead) return;

        List<EnemyHealth> targets = FindTargets();
        if (targets.Count == 0) { nextCastTime = Time.time + retryInterval; return; }

        nextCastTime = Time.time + cooldown;
        StartCoroutine(CastRoutine(targets));
    }

    // 범위 안에서 체력이 낮은 순으로 TargetCount명
    private List<EnemyHealth> FindTargets()
    {
        List<EnemyHealth> list = new List<EnemyHealth>();
        Vector3 me = transform.position;

        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (e == null || e.IsDead || e.Invulnerable) continue;     // 이미 무적(보호막 중, 잠든 보스 등)은 제외
            if (e.Master != null) continue;                            // 다른 적의 몸 일부(보스 혈관 등)는 제외
            if (!canShieldSelf && e == health) continue;
            EnemySleep sleep = e.GetComponent<EnemySleep>();
            if (sleep != null && sleep.IsAsleep) continue;             // 아직 잠든 적(다른 방) 제외
            if (onlyDamaged && e.CurrentHealth >= e.MaxHealth) continue;

            Vector3 d = e.transform.position - me; d.y = 0f;
            if (d.magnitude > castRange) continue;

            list.Add(e);
        }
        list.Sort((a, b) => HealthValue(a).CompareTo(HealthValue(b)));
        if (list.Count > TargetCount) list.RemoveRange(TargetCount, list.Count - TargetCount);
        return list;
    }

    private float HealthValue(EnemyHealth e) => useHealthRatio ? e.HealthRatio : e.CurrentHealth;

    private IEnumerator CastRoutine(List<EnemyHealth> targets)
    {
        casting = true;
        if (anim != null) anim.PlayAttack(castTime);   // 시전 모션 = Animator의 Attack
        PlaySfx(castSfx);

        float t = 0f;
        while (t < castTime)
        {
            // 시전 중에 죽거나 다른 보호막을 받은 대상은 빠짐. 모두 빠지면 취소
            targets.RemoveAll(e => e == null || e.IsDead || e.Invulnerable);
            if (targets.Count == 0) { EndCast(); yield break; }
            HideBeams(targets.Count);
            for (int i = 0; i < targets.Count; i++) UpdateBeam(Beam(i), targets[i], t / castTime);
            t += Time.deltaTime;
            yield return null;
        }

        bool shielded = false;
        foreach (EnemyHealth target in targets)
        {
            if (target == null || target.IsDead || target.Invulnerable) continue;
            ShieldBuff b = ShieldBuff.Apply(target, this, shieldDuration, shieldColor, shieldSprite, shieldSize, shieldTilt, blinkTime);
            if (!given.Contains(b)) given.Add(b);
            shielded = true;
        }
        given.RemoveAll(x => x == null);
        if (shielded) PlaySfx(shieldSfx);
        EndCast();
    }

    private void EndCast()
    {
        casting = false;
        HideBeams(0);
    }

    private LineRenderer Beam(int i)
    {
        while (beams.Count <= i) beams.Add(CreateBeam());
        return beams[i];
    }

    // from번째 빛줄기부터 끝까지 숨김
    private void HideBeams(int from)
    {
        for (int i = from; i < beams.Count; i++)
            if (beams[i] != null) beams[i].enabled = false;
    }

    private Vector3 Center(Component c)
    {
        SpriteRenderer sr = c.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.bounds.center : c.transform.position + Vector3.up;
    }

    private LineRenderer CreateBeam()
    {
        GameObject go = new GameObject("ShieldBeam");
        go.transform.SetParent(transform, false);
        LineRenderer beam = go.AddComponent<LineRenderer>();
        beam.positionCount = 2;
        beam.useWorldSpace = true;
        beam.numCapVertices = 4;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh != null) beam.material = new Material(sh);
        if (sprite != null)
        {
            beam.sortingLayerID = sprite.sortingLayerID;
            beam.sortingOrder = sprite.sortingOrder + 10;
        }
        beam.enabled = false;
        return beam;
    }

    // progress 0→1: 빛줄기가 점점 굵고 진해짐
    private void UpdateBeam(LineRenderer beam, EnemyHealth target, float progress)
    {
        if (beam == null) return;
        beam.enabled = true;
        beam.SetPosition(0, Center(this));
        beam.SetPosition(1, Center(target));
        float w = beamWidth * Mathf.Lerp(0.3f, 1.2f, progress);
        beam.startWidth = w; beam.endWidth = w;
        Color c = beamColor;
        c.a *= Mathf.Lerp(0.3f, 1f, progress) * (0.8f + 0.2f * Mathf.Sin(Time.time * 25f));
        beam.startColor = c; beam.endColor = c;
    }

    private void PlaySfx(string sfx)
    {
        if (string.IsNullOrEmpty(sfx) || volume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, 1f, volume);
    }

    // Scene 창: 노란 원 = 시전 범위
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, castRange);
    }
}
