using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 전투 중 천장에서 떨어지는 잔해 (RoomController가 Spawn으로 만듦)
// 1) 떨어질 자리에 그림자가 커지며 예고 → 2) 바위가 떨어짐, 범위 안 플레이어에게 피해
// 3) 한동안 Wall 레이어 장애물로 남음 (플레이어/적이 막히고 공이 튕김) → 4) 가라앉으며 사라짐
// 바위 모양은 Resources/Debris의 프리팹(용암 균열 바위) 중 하나를 무작위로. 프리팹은 바닥 가운데가 피벗, 바닥 지름 1,
// 충돌체(convex MeshCollider)는 꺼진 채로 저장돼 있음.
// 기본 도형(CreatePrimitive)은 쓰지 않음: URP 기본 재질은 에디터 전용이라 빌드에서 보라색이 됨
public class FallingDebris : MonoBehaviour
{
    private static readonly List<FallingDebris> all = new List<FallingDebris>();
    private static GameObject[] rockPrefabs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); rockPrefabs = null; }

    private const float FallHeight = 20f;
    private const float FallTime = 0.1f;
    private const float SinkTime = 0.5f;
    private const float LandShake = 0.45f;   // 착지 화면 흔들림 (플레이어 피격 0.5와 비슷하게 묵직하게)

    private static Material dustMat;         // 흙먼지/돌 부스러기용 (반투명). 불티는 LavaFx.ParticleMaterial(가산)

    private Vector3 ground;
    private float size, warnTime, stayTime;
    private int damage;
    private bool drawAbove;
    private int aboveLayer, aboveOrder;

    // ground: 떨어질 바닥 위치(y = 바닥 높이), size: 바위 지름
    public static FallingDebris Spawn(Vector3 ground, float size, float warnTime, float stayTime, int damage)
    {
        FallingDebris d = new GameObject("FallingDebris").AddComponent<FallingDebris>();
        d.transform.position = ground;
        d.ground = ground;
        d.size = size;
        d.warnTime = warnTime;
        d.stayTime = stayTime;
        d.damage = damage;
        return d;
    }

    // 바위와 착지 먼지를 이 스프라이트(보스 등)보다 위에 그림.
    // 바위는 불투명 재질이라 원래 스프라이트보다 먼저 그려져 sortingOrder가 안 먹음 → 반투명 순서(3000)로 옮겨서 정렬을 따르게 함
    public void DrawAbove(SpriteRenderer sr)
    {
        if (sr == null) return;
        drawAbove = true;
        aboveLayer = sr.sortingLayerID;
        aboveOrder = sr.sortingOrder + 2;   // +1은 보스 반짝임(HitFlash)
    }

    // 방 클리어/이동 시 남은 잔해 정리
    public static void ClearAll()
    {
        foreach (FallingDebris d in all.ToArray())
            if (d != null) Destroy(d.gameObject);
        all.Clear();
    }

    private void Awake() => all.Add(this);
    private void OnDestroy()
    {
        all.Remove(this);
        if (drawAbove) foreach (Renderer r in GetComponentsInChildren<Renderer>()) Destroy(r.material);   // DrawAbove로 복제한 재질
    }

    private IEnumerator Start()
    {
        // 1) 예고 그림자 (점점 커짐)
        // 기본 도형(CreatePrimitive)의 기본 재질은 빌드에서 셰이더가 빠져 보라색이 됨 → 스프라이트 기본 재질은 항상 들어감
        var shadowSr = new GameObject("Warning").AddComponent<SpriteRenderer>();
        shadowSr.sprite = StatusZone.Disc;
        shadowSr.color = new Color(0.9f, 0.08f, 0.05f, 0.85f);   // 빨간 예고
        shadowSr.sortingOrder = 2;
        Transform shadow = shadowSr.transform;
        shadow.SetParent(transform, false);
        shadow.SetPositionAndRotation(ground + Vector3.up * 0.02f, Quaternion.Euler(90f, 0f, 0f)); // 바닥(XZ)에 눕힘
        for (float t = 0f; t < warnTime; t += Time.deltaTime)
        {
            float s = Mathf.Lerp(0.2f, 1f, t / warnTime) * size;
            shadow.localScale = new Vector3(s, s, 1f);
            yield return null;
        }

        // 2) 낙하 (점점 빨라짐)
        Transform rock = MakeRock(out float height);
        Vector3 rest = ground; // 프리팹 피벗이 바닥
        for (float t = 0f; t < FallTime; t += Time.deltaTime)
        {
            float p = t / FallTime;
            rock.position = rest + Vector3.up * FallHeight * (1f - p * p);
            yield return null;
        }
        rock.position = rest;
        Destroy(shadow.gameObject);

        // 착지: 화면 흔들림 + 이펙트 + 범위 안 플레이어 피해
        CameraFollowing.Shake(LandShake);
        ImpactFx();
        AudioManager.Inst.PlaySFX("DebrisImpact", Random.Range(0.9f, 1.1f));   // 여러 개 떨어져도 단조롭지 않게 음높이 조금씩
        if (damage > 0)   // 0이면 연출용 (보스 사망 등): 맞아도 피격 반응 없음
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
        GameObject prefab = rockPrefabs[Random.Range(0, rockPrefabs.Length)];
        Transform rock = Instantiate(prefab, transform).transform;
        rock.rotation = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f)); // 바닥이 평평해서 살짝만 기울임
        rock.localScale = Vector3.one * size * Random.Range(0.8f, 0.95f);
        height = rock.GetComponent<Renderer>().bounds.size.y;
        if (drawAbove)
            foreach (Renderer r in rock.GetComponentsInChildren<Renderer>())
            {
                r.material.renderQueue = 3000;   // 이 바위만 복제 재질 (OnDestroy에서 지움)
                r.sortingLayerID = aboveLayer;
                r.sortingOrder = aboveOrder;
            }
        return rock;
    }

    // 착지 이펙트: 바닥을 따라 퍼지는 흙먼지 + 위로 튀었다 떨어지는 돌 부스러기 + 용암 균열 바위의 불티
    private void ImpactFx()
    {
        if (dustMat == null)
        {
            dustMat = new Material(Shader.Find("Sprites/Default")) { name = "DebrisDust" };
            dustMat.mainTexture = StatusZone.Disc.texture;
        }
        Burst(dustMat, ParticleSystemShapeType.Circle, 18, new Color(0.45f, 0.39f, 0.35f, 0.6f),
              new Vector2(0.6f, 1.1f) * size, new Vector2(1.5f, 3.5f), new Vector2(0.5f, 0.9f), 0f, 1.8f);
        Burst(dustMat, ParticleSystemShapeType.Hemisphere, 12, new Color(0.28f, 0.24f, 0.22f),
              new Vector2(0.08f, 0.18f) * size, new Vector2(4f, 7f), new Vector2(0.6f, 0.9f), 2.5f, 1f);
        Burst(LavaFx.ParticleMaterial, ParticleSystemShapeType.Hemisphere, 16, new Color(1f, 0.6f, 0.15f),
              new Vector2(0.05f, 0.12f), new Vector2(3f, 6f), new Vector2(0.3f, 0.6f), 1.2f, 0.4f);
    }

    // 착지 자리에서 한 번 터지는 파티클. endSize: 수명 끝 크기 배율 (먼지는 퍼지며 커지고, 부스러기/불티는 작아짐)
    private void Burst(Material mat, ParticleSystemShapeType shapeType, int count, Color color,
                       Vector2 startSize, Vector2 speed, Vector2 life, float gravity, float endSize)
    {
        var go = new GameObject("DebrisImpact");
        go.transform.SetPositionAndRotation(ground + Vector3.up * 0.1f, Quaternion.Euler(-90f, 0f, 0f)); // 로컬 Z = 위, 로컬 XY = 바닥
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize.x, startSize.y);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.shapeType = shapeType;
        shape.radius = size * 0.4f;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = LavaFx.Gradient(Color.white, Color.white, 1f, 0f); // 점점 투명해짐

        var sz = ps.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, endSize));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.sortingOrder = 4;
        if (drawAbove) { r.sortingLayerID = aboveLayer; r.sortingOrder = aboveOrder + 1; }   // 먼지도 보스 위로

        ps.Emit(count);
        Destroy(go, life.y + 0.1f);
    }
}
