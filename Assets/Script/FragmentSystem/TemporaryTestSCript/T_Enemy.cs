using System.Collections;
using UnityEngine;

public class T_Enemy : MonoBehaviour
{
    [SerializeField] private float damageTextHeight = 1f;   // 머리 위 높이
    [SerializeField] private float damageTextDuration = 0.8f;
    [SerializeField] private float damageTextRise = 1f;     // 떠오르는 거리
    [SerializeField] private Color damageTextColor = Color.red;

    private StatusHolder _status;

    // 걸린 상태이상 목록 (없으면 자동으로 붙임)
    public StatusHolder Status
    {
        get
        {
            if (_status == null && !TryGetComponent(out _status))
                _status = gameObject.AddComponent<StatusHolder>();
            return _status;
        }
    }

    // color를 주면 그 색으로 숫자 표시 (화상/독 틱 데미지 구분용)
    public void GetDamage(int damage, Color? color = null)
    {
        ShowDamageText(damage, color ?? damageTextColor);
    }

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
}
