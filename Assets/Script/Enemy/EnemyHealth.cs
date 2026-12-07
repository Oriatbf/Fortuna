using DG.Tweening;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(StatusHolder))]    //StatusHolder가 없을 시 항상 붙이기

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int enemyMaxHealth = 10;
    [SerializeField] private float destroyDelay = 2f;   // 사망 후 오브젝트를 지우는 시간(초). 사망 모션 + 시체가 남아 있는 시간

    private int enemyCurrentHealth;
    private EnemyHitFlash hitFlash;

    private bool dead;

    // ---- 체력 공유 (분열 슬라임) ----
    // 분신(분열로 생긴 슬라임)은 JoinMaster()로 원본에 연결됨. 연결되면 체력/사망을 원본과 함께 씀.
    private EnemyHealth master;
    private readonly List<EnemyHealth> followers = new List<EnemyHealth>();
    private EnemyHealth Root => master != null ? master : this;
    public EnemyHealth Master => master;
    public void JoinMaster(EnemyHealth m)
    {
        if (m == null || m == this) return;
        master = m;
        m.followers.Add(this);
    }

    public bool IsDead => dead || (master != null && master.dead);

    // true면 피해를 받지 않음 (자고 있는 보스 등). 보스 본체는 잠든 동안 이 값이 켜져 있음
    public bool Invulnerable { get; set; }

    // 무적(Invulnerable)이라 피해를 막았을 때 알려줌: 자는 보스의 '공격 불가' 소리 등에 사용
    public event System.Action<EnemyHealth> InvulnerableHit;

    // 죽는 순간(다른 스크립트가 꺼지기 전에) 한 번 알려줌: 보스 혈관이 끊김을 알리는 데 사용
    public event System.Action<EnemyHealth> Died;

    public float HealthRatio => enemyMaxHealth > 0 ? (float)enemyCurrentHealth / enemyMaxHealth : 0f; // 0~1 (처형 조건) (보스 페이즈 판단 등에 사용)

    public int CurrentHealth => Root.enemyCurrentHealth;
    public int MaxHealth => Root.enemyMaxHealth;

    public StatusHolder Status;


    private void Awake()
    {
        enemyCurrentHealth = enemyMaxHealth;

        // 맞았을 때 흰색으로 반짝이는 효과 (프리팹에 없으면 자동으로 붙임)
        hitFlash = GetComponent<EnemyHitFlash>();
        if (hitFlash == null) hitFlash = gameObject.AddComponent<EnemyHitFlash>();

        // RequireComponent는 에디터에서 새로 붙일 때만 동작해서, 이미 씬에 있던 적은 없을 수 있음
        if (!TryGetComponent(out Status)) Status = gameObject.AddComponent<StatusHolder>();
    }

    public void TakeDamage(int damage, Color? color = null)
    {
        if (IsDead) return;
        if (Invulnerable) { InvulnerableHit?.Invoke(this); return; }
        ShowDamageText(damage, color ?? damageTextColor);
        EnemyHealth root = Root;   // 분신이면 원본의 체력을 깎음
        root.enemyCurrentHealth -= damage;
        Debug.Log($"{name} 체력: {root.enemyCurrentHealth} / {root.enemyMaxHealth} (피해 {damage})");

        if (hitFlash != null) hitFlash.Flash();

        // 피격 모션 (죽는 피해면 사망 모션이 나오므로 건너뜀)
        if (root.enemyCurrentHealth > 0)
        {
            EnemyAnimation hitAnim = GetComponent<EnemyAnimation>();
            if (hitAnim != null) hitAnim.PlayHit();
        }

        // 잠든 상태에서 맞았다면 깨움 (EnemySleep이 있을 때만)
        EnemySleep sleep = GetComponent<EnemySleep>();
        if (sleep != null) sleep.OnDamaged();

        if (root.enemyCurrentHealth <= 0) root.Die();
    }

    // 공에 맞아 밀려남 (3D 추적 적만. 보스처럼 EnemyChase3D가 없으면 아무 일 없음)
    public void Knockback(Vector3 worldDir, float distance)
    {
        if (IsDead || Invulnerable || distance <= 0f) return;
        EnemyChase3D chase = GetComponent<EnemyChase3D>();
        if (chase != null) chase.Knockback(worldDir, distance);
    }

    // 외부(보스 관리 스크립트 등)에서 즉시 죽일 때 사용
    public void Kill() { Die(); }

    /// <summary>최대 체력에 k를 곱하고 가득 채움 (엘리트 등. 생성 직후에 부름)</summary>
    public void MultiplyMaxHealth(float k)
    {
        enemyMaxHealth = Mathf.Max(1, Mathf.RoundToInt(enemyMaxHealth * k));
        enemyCurrentHealth = enemyMaxHealth;
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        Died?.Invoke(this);
        if (EndingComic.IsBoss(this)) EndingComic.BossDied(); // 보스를 다 잡으면 승리 만화

        // 체력을 공유하는 분신들도 함께 죽음
        foreach (EnemyHealth f in followers.ToArray())
            if (f != null) f.Die();

        // 이동, 공격 등 다른 스크립트를 모두 끔
        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
        {
            if (behaviour == this || behaviour is EnemyAnimation || behaviour is EnemyHitFlash ||
                behaviour is BossDeath || behaviour is SlimeBossController || behaviour is IntestineBossDirector ||
                behaviour is EnemyPopDeath) continue; // 사망모션과 마지막 피격모션은 남겨둠
            behaviour.enabled = false;
        }

        // 물리와 충돌을 끔 (시체가 게임에 관여하는 것 방지)
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            if (rb.bodyType != RigidbodyType2D.Static) rb.linearVelocity = Vector2.zero;   // Static 몸에는 속도를 줄 수 없음(경고 방지)
            rb.simulated = false;
        }
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;
       

        // 3D 적: 같은 처리를 3D 물리에도 (2D 적은 이 부분이 아무 일도 안 함)
        Rigidbody rb3 = GetComponent<Rigidbody>();
        if (rb3 != null)
        {
            if (!rb3.isKinematic) rb3.linearVelocity = Vector3.zero;   // Kinematic 몸에는 속도를 줄 수 없음(경고 방지)
            rb3.isKinematic = true;
        }
        foreach (Collider col3 in GetComponentsInChildren<Collider>())
            col3.enabled = false;

        // 보스 사망 연출(BossDeath)이 있으면 그쪽에 맡기고, 연출이 끝난 뒤에 지움
        BossDeath bossDeath = GetComponent<BossDeath>();
        if (bossDeath != null)
        {
            bossDeath.Begin();
            Destroy(gameObject, bossDeath.TotalDuration);
            return;
        }

        // 슬라임 보스는 스스로 죽는 연출(납작해지며 사라짐)을 재생
        SlimeBossController slime = GetComponent<SlimeBossController>();
        if (slime != null)
        {
            slime.BeginDeath();
            Destroy(gameObject, slime.DeathDuration);
            return;
        }

        // 창자 보스는 스스로 퇴장 연출(구멍으로 들어감)을 하고 지움
        IntestineBossDirector gut = GetComponent<IntestineBossDirector>();
        if (gut == null && master != null) gut = master.GetComponent<IntestineBossDirector>();   // 3페이즈 머리 (원본 = 보스 루트): 바로 사라지지 않고 퇴장 연출을 따라감
        if (gut != null)
        {
            gut.BeginDeath();
            Destroy(gameObject, gut.DeathDuration);
            return;
        }

        // 펑 터지며 죽는 연출(EnemyPopDeath)이 있으면 그쪽에 맡기고, 연출이 끝난 뒤에 지움
        EnemyPopDeath pop = GetComponent<EnemyPopDeath>();
        if (pop != null)
        {
            pop.Begin();
            Destroy(gameObject, pop.TotalDuration);
            return;
        }

        // 사망 모션이 있으면 재생하고 잠시 뒤에 지움
        EnemyAnimation anim = GetComponent<EnemyAnimation>();
        if (anim != null) anim.PlayDeath();

        Destroy(gameObject, anim != null && anim.HasAnimator ? destroyDelay : 0f);
    }

    #region 피해량 디버깅

    private float damageTextHeight = 1f;   // 머리 위 높이
    private float damageTextDuration = 0.8f;
    private float damageTextRise = 1f;     // 떠오르는 거리
    private Color damageTextColor = Color.red;



    void ShowDamageText(int damage, Color color)
    {
        var text = CreateText("DamageText", transform.position + Vector3.up * damageTextHeight, color);
        text.text = damage.ToString();

        Destroy(text.gameObject, damageTextDuration); // 적이 먼저 사라져도 텍스트는 정리됨
        StartCoroutine(FloatUp(text.transform, text));
    }

    // 월드에 뜨는 글자 (데미지 숫자, 디버프 UI 공용)
    // ponytail: 기본 TextMesh 사용. TMP Essentials 임포트 후 폰트 퀄리티 필요하면 TextMeshPro로 교체
    public static TextMesh CreateText(string name, Vector3 position, Color color)
    {
        var go = new GameObject(name);
        go.transform.position = position;

        var text = go.AddComponent<TextMesh>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 64;
        text.characterSize = 0.05f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;

        var mr = go.GetComponent<MeshRenderer>();
        mr.material = text.font.material;
        mr.sortingOrder = 100; // 스프라이트 위에 그리기
        return text;
    }

    // 1초 동안 떠오르다 사라지는 안내 글자 (콤보 보상 등)
    public static void Popup(string message, Vector3 position, Color color, float size = 0.05f)
    {
        var text = CreateText("Popup", position, color);
        text.text = message;
        text.characterSize = size;
        text.GetComponent<MeshRenderer>().sortingOrder = 101;
        text.transform.DOMoveY(position.y + 1f, 1f).SetLink(text.gameObject);
        Destroy(text.gameObject, 1f);
    }

    IEnumerator FloatUp(Transform t, TextMesh text)
    {
        Vector3 start = t.position;
        Color c = text.color;
        for (float time = 0; time < damageTextDuration && t != null; time += Time.deltaTime)
        {
            float p = time / damageTextDuration;
            t.position = start + Vector3.up * (damageTextRise * p);
            c.a = 1 - p;
            text.color = c;
            yield return null;
        }
    }


    #endregion
}