using System.Collections;
using DG.Tweening;
using UnityEngine;

[RequireComponent(typeof(StatusHolder))]    //StatusHolder가 없을 시 항상 붙이기

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int enemyMaxHealth = 10;
    [SerializeField] private float destroyDelay = 2f;   // 사망 후 오브젝트를 지우는 시간(초). 사망 모션 + 시체가 남아 있는 시간

    private int enemyCurrentHealth;
    private EnemyHitFlash hitFlash;

    public bool IsDead { get; private set; }

    // true면 피해를 받지 않음 (자고 있는 보스 등). 보스 본체는 잠든 동안 이 값이 켜져 있음
    public bool Invulnerable { get; set; }

    // 죽는 순간(다른 스크립트가 꺼지기 전에) 한 번 알려줌: 보스 혈관이 끊김을 알리는 데 사용
    public event System.Action<EnemyHealth> Died;

    public float HealthRatio => enemyMaxHealth > 0 ? (float)enemyCurrentHealth / enemyMaxHealth : 0f; // 0~1 (처형 조건)

    public int CurrentHealth => enemyCurrentHealth;
    public int MaxHealth => enemyMaxHealth;
    //public float HealthRatio => enemyMaxHealth > 0 ? (float)enemyCurrentHealth / enemyMaxHealth : 0f;   // 0 ~ 1 (보스 페이즈 판단 등에 사용)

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

    public void TakeDamage(int damage,Color? color = null)
    {
        if (IsDead || Invulnerable) return;
        ShowDamageText(damage, color ?? damageTextColor);
        enemyCurrentHealth -= damage;
        Debug.Log($"{name} 체력: {enemyCurrentHealth} / {enemyMaxHealth} (피해 {damage})");

        if (hitFlash != null) hitFlash.Flash();

        // 잠든 상태에서 맞았다면 깨움 (EnemySleep이 있을 때만)
        EnemySleep sleep = GetComponent<EnemySleep>();
        if (sleep != null) sleep.OnDamaged();

        if (enemyCurrentHealth <= 0) Die();
    }

    private void Die()
    {
        IsDead = true;
        Died?.Invoke(this);

        // 이동, 공격 등 다른 스크립트를 모두 끔
        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
        {
            if (behaviour == this || behaviour is EnemyAnimation || behaviour is EnemyHitFlash || behaviour is BossDeath) continue; // 사망모션과 마지막 피격모션은 남겨둠
            behaviour.enabled = false;
        }

        // 물리와 충돌을 끔 (시체가 게임에 관여하는 것 방지)
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
        foreach (Collider2D col in GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        // 보스 사망 연출(BossDeath)이 있으면 그쪽에 맡기고, 연출이 끝난 뒤에 지움
        BossDeath bossDeath = GetComponent<BossDeath>();
        if (bossDeath != null)
        {
            bossDeath.Begin();
            Destroy(gameObject, bossDeath.TotalDuration);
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

    // 1초 동안 떠오르다 사라지는 안내 글자 (핀볼 결과, 콤보 보상 등)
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
