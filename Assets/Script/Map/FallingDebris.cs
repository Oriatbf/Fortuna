using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 전투 중 천장에서 떨어지는 잔해 (RoomController가 Spawn으로 만듦)
// 1) 떨어질 자리에 그림자가 커지며 예고 → 2) 바위가 떨어짐, 범위 안 플레이어에게 피해
// 3) 한동안 Wall 레이어 장애물로 남음 (플레이어/적이 막히고 공이 튕김) → 4) 가라앉으며 사라짐
// 바위 모양은 Resources/Debris의 프리팹(용암 균열 바위) 중 하나를 무작위로. 프리팹은 바닥 가운데가 피벗, 바닥 지름 1,
// 충돌체(convex MeshCollider)는 꺼진 채로 저장돼 있음. 프리팹이 없으면 기본 큐브
public class FallingDebris : MonoBehaviour
{
    private static readonly List<FallingDebris> all = new List<FallingDebris>();
    private static GameObject[] rockPrefabs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); rockPrefabs = null; }

    private const float FallHeight = 20f;
    private const float FallTime = 0.1f;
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
        Transform rock = MakeRock(out float height);
        Vector3 rest = ground + Vector3.up * (rock.GetComponent<MeshCollider>() != null ? 0f : height * 0.5f); // 프리팹은 피벗이 바닥, 큐브는 가운데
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
        int wall = LayerMask.NameToLayer("Wall");
        foreach (Transform t in rock.GetComponentsInChildren<Transform>()) t.gameObject.layer = wall;
        rockCol.enabled = true;
        yield return new WaitForSeconds(stayTime);

        // 4) 가라앉으며 사라짐
        rockCol.enabled = false;
        for (float t = 0f; t < SinkTime; t += Time.deltaTime)
        {
            rock.position = rest + Vector3.down * height * (t / SinkTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    // 용암 균열 바위 프리팹 하나 (크기 = size 근처, 방향 무작위). height: 바위 높이 (가라앉을 거리)
    private Transform MakeRock(out float height)
    {
        rockPrefabs ??= Resources.LoadAll<GameObject>("Debris");
        if (rockPrefabs.Length == 0)
        {
            Transform cube = MakePart(PrimitiveType.Cube, new Color(0.35f, 0.3f, 0.28f));
            cube.rotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-15f, 15f));
            cube.localScale = new Vector3(size, size * Random.Range(0.6f, 0.9f), size) * 0.8f;
            height = cube.localScale.y;
            return cube;
        }
        GameObject prefab = rockPrefabs[Random.Range(0, rockPrefabs.Length)];
        Transform rock = Instantiate(prefab, transform).transform;
        rock.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f)); // 바닥이 평평해서 살짝만 기울임
        rock.localScale = Vector3.one * size * Random.Range(0.8f, 0.95f);
        height = rock.GetComponent<Renderer>().bounds.size.y;
        return rock;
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
