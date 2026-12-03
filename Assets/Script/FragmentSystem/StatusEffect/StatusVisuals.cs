using System.Collections.Generic;
using UnityEngine;

public enum StatusVisual { None, Burn, Poison, Freeze }

/// <summary>
/// 상태이상에 걸린 적 몸에 보이는 효과 (StatusHolder가 붙이고 켜고 끔). 상태마다 두 가지:
///  - 몸 겹침: 몸 그림을 그대로 따라 그리는 스프라이트에 셰이더(Fortuna/StatusOverlay)로 불꽃/거품/얼음 무늬
///  - 파티클: 몸 주변에서 불티가 튀거나(화상) 거품이 피어오르거나(독) 냉기가 반짝임(빙결)
/// 적이 죽으면 EnemyHealth가 스크립트를 꺼서 같이 사라짐.
/// </summary>
public class StatusVisuals : MonoBehaviour
{
    private class Fx
    {
        public SpriteRenderer overlay;
        public ParticleSystem particles;
    }

    private static Material baseOverlay, particleMaterial;
    private static readonly Dictionary<StatusVisual, Material> overlayMaterials = new();

    private readonly Dictionary<StatusVisual, Fx> effects = new();
    private SpriteRenderer body;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => overlayMaterials.Clear();

    public void Show(StatusVisual visual, bool on)
    {
        if (visual == StatusVisual.None) return;
        if (body == null) body = EnemyHitFlash.FindBodySprite(gameObject);
        if (body == null) return;
        if (!effects.TryGetValue(visual, out Fx fx))
        {
            if (!on) return;
            fx = Create(visual);
            if (fx == null) return;
            effects[visual] = fx;
        }
        fx.overlay.enabled = on;
        if (on) fx.particles.Play();
        else fx.particles.Stop(true, ParticleSystemStopBehavior.StopEmitting); // 남은 알갱이는 자연스럽게 사라짐
    }

    // 몸 그림이 애니메이션으로 바뀌거나 좌우로 뒤집혀도 겹침과 파티클이 따라가게
    private void LateUpdate()
    {
        foreach (Fx fx in effects.Values)
        {
            if (!fx.overlay.enabled) continue;
            fx.overlay.sprite = body.sprite;
            fx.overlay.flipX = body.flipX;
            fx.overlay.flipY = body.flipY;
            if (body.sprite == null) continue;
            Vector3 c = body.sprite.bounds.center; // 뒤집히면 그림 가운데도 피벗 반대쪽으로 감
            fx.particles.transform.localPosition = new Vector3(body.flipX ? -c.x : c.x, body.flipY ? -c.y : c.y, c.z);
        }
    }

    private void OnDisable()
    {
        foreach (Fx fx in effects.Values)
        {
            if (fx.overlay != null) fx.overlay.enabled = false;
            if (fx.particles != null) fx.particles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private Fx Create(StatusVisual visual)
    {
        if (baseOverlay == null) baseOverlay = Resources.Load<Material>("FX/StatusOverlay");
        if (particleMaterial == null) particleMaterial = Resources.Load<Material>("FX/SoftParticle");
        if (baseOverlay == null || particleMaterial == null) return null;
        if (!overlayMaterials.TryGetValue(visual, out Material mat)) // 상태마다 하나씩 (모든 적이 같이 씀)
        {
            mat = new Material(baseOverlay) { name = $"StatusOverlay ({visual})" };
            mat.SetFloat("_Mode", (int)visual - 1);
            overlayMaterials[visual] = mat;
        }

        var overlay = new GameObject($"Status_{visual}").AddComponent<SpriteRenderer>();
        overlay.transform.SetParent(body.transform, false);
        overlay.sharedMaterial = mat;
        overlay.sortingLayerID = body.sortingLayerID;
        overlay.sortingOrder = body.sortingOrder + 1;
        overlay.sprite = body.sprite;

        return new Fx { overlay = overlay, particles = CreateParticles(visual) };
    }

    private ParticleSystem CreateParticles(StatusVisual visual)
    {
        var go = new GameObject($"Status_{visual}_Particles");
        go.transform.SetParent(body.transform, false);
        Bounds b = body.sprite != null ? body.sprite.bounds : new Bounds(Vector3.up * 0.6f, Vector3.one);
        go.transform.localPosition = b.center;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 상태마다: 색(시작, 끝), 초당 개수, 수명, 크기, 위로 뜨는 속도, 좌우 흔들림
        (Color from, Color to, float rate, float life, Vector2 size, float rise, float sway) s = visual switch
        {
            StatusVisual.Burn => (new Color(1f, 0.85f, 0.3f), new Color(1f, 0.15f, 0.02f, 0f), 16f, 0.6f, new Vector2(0.08f, 0.18f), 1.6f, 0.35f),
            StatusVisual.Poison => (new Color(0.6f, 1f, 0.3f), new Color(0.2f, 0.6f, 0.1f, 0f), 6f, 1.1f, new Vector2(0.08f, 0.17f), 0.6f, 0.15f),
            _ => (new Color(0.85f, 0.95f, 1f), new Color(0.4f, 0.75f, 1f, 0f), 9f, 0.9f, new Vector2(0.05f, 0.12f), 0.15f, 0.1f),
        };

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = s.life;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(s.size.x, s.size.y);
        main.startColor = s.from;
        main.simulationSpace = ParticleSystemSimulationSpace.World; // 적이 움직이면 꼬리가 남음
        main.scalingMode = ParticleSystemScalingMode.Shape;          // 적이 커져도(엘리트) 알갱이 크기는 그대로, 생기는 범위만 커짐
        main.maxParticles = 40;

        var emission = ps.emission;
        emission.rateOverTime = s.rate;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(b.size.x * 0.7f, b.size.y * 0.7f, 0.1f);

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-s.sway, s.sway);
        velocity.y = new ParticleSystem.MinMaxCurve(s.rise * 0.7f, s.rise);
        velocity.z = new ParticleSystem.MinMaxCurve(-s.sway, s.sway);

        var color = ps.colorOverLifetime;
        color.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(s.from, 0f), new GradientColorKey(s.to, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        color.color = grad;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = particleMaterial;
        r.sortingLayerID = body.sortingLayerID;
        r.sortingOrder = body.sortingOrder + 2;
        return ps;
    }
}
