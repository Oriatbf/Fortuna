using System.Collections;
using UnityEngine;

public class T_Enemy : MonoBehaviour
{
    [SerializeField] private float damageTextHeight = 1f;   // 머리 위 높이
    [SerializeField] private float damageTextDuration = 0.8f;
    [SerializeField] private float damageTextRise = 1f;     // 떠오르는 거리
    [SerializeField] private Color damageTextColor = Color.red;

    public void GetDamage(int damage)
    {
        ShowDamageText(damage);
    }

    // ponytail: 기본 TextMesh 사용. TMP Essentials 임포트 후 폰트 퀄리티 필요하면 TextMeshPro로 교체
    void ShowDamageText(int damage)
    {
        var go = new GameObject("DamageText");
        go.transform.position = transform.position + Vector3.up * damageTextHeight;

        var text = go.AddComponent<TextMesh>();
        text.text = damage.ToString();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 64;
        text.characterSize = 0.05f;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = damageTextColor;

        var mr = go.GetComponent<MeshRenderer>();
        mr.material = text.font.material;
        mr.sortingOrder = 100; // 스프라이트 위에 그리기

        Destroy(go, damageTextDuration); // 적이 먼저 사라져도 텍스트는 정리됨
        StartCoroutine(FloatUp(go.transform, text));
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
}
