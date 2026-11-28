using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 적을 맞혔을 때 공이 닿은 자리에서 공이 날아가던 방향으로 퍼지는 불똥 이펙트.
// 모양을 바꾸고 싶으면 아래 조절 값 고치면 됨.
public static class HitSparks
{
    // ───────── 조절 값 ─────────
    private const int   MinCount      = 22;     // 한 번에 튀는 불똥 개수 (최소)
    private const int   MaxCount      = 32;     // (최대)
    private const float SpreadAngle   = 28f;    // 퍼지는 각도(도). 클수록 넓게 퍼짐
    private const float SpeedMin      = 6f;     // 불똥 처음 속도
    private const float SpeedMax      = 13f;
    private const float LifeMin       = 0.3f;  // 불똥이 살아있는 시간(초)
    private const float LifeMax       = 0.5f;
    private const float SizeMin       = 0.25f;  // 불똥 굵기
    private const float SizeMax       = 0.12f;
    private const float StreakLength  = 7f;     // 길쭉한 정도 (불똥 꼬리 길이)
    private const float RiseAmount    = 0.2f;   // 위쪽으로 살짝 들리는 정도 (0이면 바닥과 평행)
    private const float Gravity       = 0.15f;  // 불똥이 아래로 처지는 정도
    private const int   SortingOrder  = 30;     // 적 그림보다 앞에 그려지게 큰 값
    private const int   PoolSize      = 12;     // 동시에 재사용하는 이펙트 수

    private static readonly List<ParticleSystem> pool = new List<ParticleSystem>();
    private static Material material;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pool.Clear();
        material = null;
    }

    // position: 불똥이 시작할 월드 위치(공이 닿은 곳), direction: 퍼져 나갈 월드 방향(공의 진행 방향)
    public static void Spawn(Vector3 position, Vector3 direction, Color color)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 1e-6f) direction = Vector3.forward;
        direction = (direction.normalized + Vector3.up * RiseAmount).normalized;

        ParticleSystem ps = GetFree();
        Transform t = ps.transform;
        t.SetPositionAndRotation(position, Quaternion.LookRotation(direction)); // 파티클은 +Z 방향으로 퍼짐

        // 속이 하얗고 겉이 콤보 색인 불똥 (불똥마다 둘 사이의 색)
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(Color.Lerp(color, Color.white, 0.65f), color);

        ps.Clear(true);
        ps.Play(true);
    }

    private static ParticleSystem GetFree()
    {
        pool.RemoveAll(p => p == null); // 씬이 바뀌어서 지워진 것 정리
        foreach (ParticleSystem p in pool)
            if (!p.IsAlive(true)) return p;

        if (pool.Count >= PoolSize) return pool[0]; // 다 쓰는 중이면 가장 오래된 것을 다시 사용

        ParticleSystem created = Create();
        pool.Add(created);
        return created;
    }

    private static ParticleSystem Create()
    {
        var go = new GameObject("HitSparks");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // 설정하는 동안 재생되지 않게

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(LifeMin, LifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(SpeedMin, SpeedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(SizeMin, SizeMax);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = Gravity;
        main.maxParticles = 64;

        // 한 순간에 확 터짐
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)MinCount, (short)MaxCount) });

        // 한 방향(+Z)으로 퍼지는 원뿔
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = SpreadAngle;
        shape.radius = 0.05f;

        // 처음엔 빠르다가 점점 느려짐
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.2f;
        limit.limit = new ParticleSystem.MinMaxCurve(SpeedMax, AnimationCurve.Linear(0f, 1f, 1f, 0.12f));

        // 점점 가늘어짐
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        // 끝으로 갈수록 투명해짐
        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = gradient;

        // 속도 방향으로 길쭉하게 늘어난 불똥(스파크 느낌)
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = StreakLength;
        renderer.velocityScale = 0.04f;
        renderer.cameraVelocityScale = 0f;
        renderer.sortingOrder = SortingOrder;
        renderer.sharedMaterial = GetMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        return ps;
    }

    // 빛나는(가산) 재질. URP 파티클 셰이더를 쓰고, 없으면 기본 스프라이트 셰이더로 대체
    private static Material GetMaterial()
    {
        if (material != null) return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        material = new Material(shader) { name = "HitSparks (runtime)" };

        if (shader.name.StartsWith("Universal Render Pipeline"))
        {
            material.SetFloat("_Surface", 1f);   // Transparent
            material.SetFloat("_Blend", 2f);     // Additive
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetColor("_BaseColor", Color.white);
        }
        return material;
    }
}
