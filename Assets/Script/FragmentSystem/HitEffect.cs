using UnityEngine;

/// <summary>
/// 공이 부딪힌 자리에 잠깐 터지는 이펙트: 퍼지면서 사라지는 빛 + 벽 반대쪽으로 튀는 불꽃.
/// 사용: HitEffect.Spawn(point, normal, color, flashSprite, glowMaterial, strong)
/// </summary>
public class HitEffect : MonoBehaviour
{
    private const float Duration = 0.25f;
    private const float FlashSize = 0.6f;    // 빛이 퍼지는 최대 지름 (월드 단위)
    private const float SparkSize = 0.06f;
    private const float SparkSpeed = 4f;
    private const float SparkSpread = 70f;   // 법선 기준 좌우로 퍼지는 각도
    private const float StrongScale = 1.6f;  // 적을 맞혔을 때 배율

    private SpriteRenderer flash;
    private SpriteRenderer[] sparks;
    private Vector2[] sparkVel;
    private Color color;
    private float size, t;

    // point, normal은 바닥 좌표 (Ground3D.Root 아래에 눕혀서 그림)
    public static void Spawn(Vector2 point, Vector2 normal, Color color, Sprite flashSprite, Material glow, bool strong)
    {
        var fx = new GameObject("HitEffect").AddComponent<HitEffect>();
        fx.transform.SetParent(Ground3D.Root, false);
        fx.transform.localPosition = point;
        fx.color = color;
        float k = strong ? StrongScale : 1f;
        fx.size = FlashSize * k;

        fx.flash = NewSprite("Flash", fx.transform, flashSprite != null ? flashSprite : FragmentTooltip.Square, 40);
        if (glow != null) fx.flash.sharedMaterial = glow;

        int count = strong ? 10 : 6;
        fx.sparks = new SpriteRenderer[count];
        fx.sparkVel = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            fx.sparks[i] = NewSprite("Spark", fx.transform, FragmentTooltip.Square, 41);
            fx.sparks[i].transform.localScale = Vector3.one * (SparkSize * k);
            Vector2 d = Quaternion.Euler(0f, 0f, Random.Range(-SparkSpread, SparkSpread)) * normal;
            fx.sparkVel[i] = d * (SparkSpeed * k * Random.Range(0.5f, 1f));
        }
        fx.Update(); // 생성한 프레임부터 바로 보이게
    }

    private void Update()
    {
        float k = t / Duration;
        if (k >= 1f) { Destroy(gameObject); return; }
        float ease = 1f - (1f - k) * (1f - k); // 처음에 빠르게 퍼지고 끝에서 느려짐

        flash.transform.localScale = Vector3.one * (size * Mathf.Lerp(0.3f, 1f, ease));
        flash.color = WithAlpha(color, 1f - k);

        float drag = Mathf.Exp(-6f * Time.deltaTime); // 불꽃이 점점 느려짐
        for (int i = 0; i < sparks.Length; i++)
        {
            sparks[i].transform.localPosition += (Vector3)(sparkVel[i] * Time.deltaTime);
            sparkVel[i] *= drag;
            sparks[i].color = WithAlpha(Color.Lerp(Color.white, color, k), 1f - k);
        }
        t += Time.deltaTime;
    }

    private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    private static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, int order)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.transform.SetParent(parent, false);
        return sr;
    }
}
