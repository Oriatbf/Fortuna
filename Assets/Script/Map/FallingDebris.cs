using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 전투 중 천장에서 떨어지는 잔해 (RoomController가 Spawn으로 만듦)
// 1) 떨어질 자리에 그림자가 커지며 예고 → 2) 바위가 떨어짐, 범위 안 플레이어에게 피해
// 3) 한동안 Wall 레이어 장애물로 남음 (플레이어/적이 막히고 공이 튕김) → 4) 가라앉으며 사라짐
// ponytail: 프리팹 없이 기본 큐브/실린더로 만든 임시 모양. 잔해 그림이 생기면 프리팹 필드로 바꾸면 됨
public class FallingDebris : MonoBehaviour
{
    private static readonly List<FallingDebris> all = new List<FallingDebris>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); }

    private const float FallHeight = 12f;
    private const float FallTime = 0.3f;
    private const float SinkTime = 0.5f;

    private Vector3 ground;
    private float size, warnTime, stayTime;
    private int damage;

    // ground: 떨어질 바닥 위치(y = 바닥 높이), size: 바위 지름
    public static void Spawn(Vector3 ground, float size, float warnTime, float stayTime, int damage)
    {
        FallingDebris d = new GameObject("FallingDebris").AddComponent<FallingDebris>();
        d.transform.position = ground;
        d.ground = ground;
        d.size = size;
        d.warnTime = warnTime;
        d.stayTime = stayTime;
        d.damage = damage;
    }

    // 방 클리어/이동 시 남은 잔해 정리
    public static void ClearAll()
    {
        foreach (FallingDebris d in all.ToArray())
            if (d != null) Destroy(d.gameObject);
        all.Clear();
    }

    private void Awake() => all.Add(this);
    private void OnDestroy() => all.Remove(this);

    private IEnumerator Start()
    {
        // 1) 예고 그림자 (점점 커짐)
        Transform shadow = MakePart(PrimitiveType.Cylinder, new Color(0.08f, 0.04f, 0.04f));
        shadow.position = ground + Vector3.up * 0.02f;
        for (float t = 0f; t < warnTime; t += Time.deltaTime)
        {
            float s = Mathf.Lerp(0.2f, 1f, t / warnTime) * size;
            shadow.localScale = new Vector3(s, 0.005f, s);
            yield return null;
        }

        // 2) 낙하 (점점 빨라짐)
        Transform rock = MakePart(PrimitiveType.Cube, new Color(0.35f, 0.3f, 0.28f));
        rock.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
        rock.localScale = new Vector3(size, size * Random.Range(0.6f, 0.9f), size) * 0.8f;
        Vector3 rest = ground + Vector3.up * rock.localScale.y * 0.5f;
        for (float t = 0f; t < FallTime; t += Time.deltaTime)
        {
            float p = t / FallTime;
            rock.position = rest + Vector3.up * FallHeight * (1f - p * p);
            yield return null;
        }
        rock.position = rest;
        Destroy(shadow.gameObject);

        // 착지: 범위 안 플레이어 피해
        CameraFollowing.Shake(0.2f);
        foreach (Collider c in Physics.OverlapSphere(ground + Vector3.up * 0.5f, size * 0.6f))
        {
            PlayerHealth hp = c.GetComponentInParent<PlayerHealth>();
            if (hp != null) { hp.TakeDamage(damage); break; }
        }

        // 3) 장애물로 남음 (Wall 레이어 = 공의 wallMask라 공도 튕김)
        Collider rockCol = rock.GetComponent<Collider>();
        rock.gameObject.layer = LayerMask.NameToLayer("Wall");
        rockCol.enabled = true;
        yield return new WaitForSeconds(stayTime);

        // 4) 가라앉으며 사라짐
        rockCol.enabled = false;
        for (float t = 0f; t < SinkTime; t += Time.deltaTime)
        {
            rock.position = rest + Vector3.down * rock.localScale.y * (t / SinkTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    private Transform MakePart(PrimitiveType type, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(transform, true);
        Collider col = go.GetComponent<Collider>();
        if (type == PrimitiveType.Cylinder) Destroy(col); else col.enabled = false;
        go.GetComponent<Renderer>().material.color = color;
        return go.transform;
    }
}
