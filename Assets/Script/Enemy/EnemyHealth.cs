using System.Collections;
using UnityEngine;

[RequireComponent(typeof(StatusHolder))]    //StatusHolder가 없을 시 항상 붙이기

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] private int enemyMaxHealth = 10;
    

    private int enemyCurrentHealth;
    
    public StatusHolder Status;



    private void Awake()
    {
        enemyCurrentHealth = enemyMaxHealth;
        // RequireComponent는 에디터에서 새로 붙일 때만 동작해서, 이미 씬에 있던 적은 없을 수 있음
        if (!TryGetComponent(out Status)) Status = gameObject.AddComponent<StatusHolder>();
    }

    public void TakeDamage(int damage,Color? color = null)
    {
        if (enemyCurrentHealth <= 0) return;
        ShowDamageText(damage, color ?? damageTextColor);
        enemyCurrentHealth -= damage;
        Debug.Log($"{name} 체력: {enemyCurrentHealth} / {enemyMaxHealth} (피해 {damage})");

        if (enemyCurrentHealth <= 0) Die();
    }

    private void Die()
    {
        Destroy(gameObject);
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
