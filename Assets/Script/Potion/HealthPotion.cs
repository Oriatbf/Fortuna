using UnityEngine;

public class HealthPotion : MonoBehaviour
{
    [Header("포션 설정")]
    public int healAmount = 2;

    [Header("사운드 설정 (AudioCaster 등록 이름 기준)")]
    [Tooltip("AudioCaster에 등록된 회복 효과음 이름")]
    public string healSfxName = "Potion";

    [Range(0.5f, 2f)]
    public float healSfxPitch = 1f;

    [Tooltip("1보다 크면 소리가 겹쳐서 더 크게 재생됩니다.")]
    [Range(0f, 2f)]
    public float healSfxVolume = 1f;

    [Header("회복 이펙트 설정")]
    [Tooltip("비워두면 기본 내장 3D 초록빛 회복 파티클이 자동 생성됩니다.")]
    public GameObject healEffectPrefab;

    [Tooltip("기본 내장 파티클 색상")]
    public Color healColor = new Color(0.25f, 1f, 0.45f, 1f);

    private bool isConsumed = false;

    private void Awake()
    {
        // 프리팹에 3D Collider가 없을 경우 임시 감지용 SphereCollider 자동 생성
        Collider col = GetComponentInChildren<Collider>(true);
        if (col == null)
        {
            SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.6f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHeal(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHeal(other);
    }

    private void TryHeal(Collider other)
    {
        if (isConsumed || other == null) return;

        GameObject playerObj = RoomController.ResolvePlayerObject(other);
        if (playerObj == null) return;

        PlayerHealth playerHealth = playerObj.GetComponentInChildren<PlayerHealth>();
        if (playerHealth == null)
            playerHealth = playerObj.GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            if (playerHealth.CurrentHealth < playerHealth.MaxHealth)
            {
                isConsumed = true;
                playerHealth.IncreaseHealth(healAmount);

                PlayConsumeEffects(playerObj.transform);
                Destroy(gameObject);
            }
            else
            {
                Debug.Log("체력이 이미 가득 차서 포션을 먹을 수 없습니다!");
            }
        }
    }

    private void PlayConsumeEffects(Transform playerTransform)
    {
        Vector3 effectPos = playerTransform.position + Vector3.up * 0.8f;

        // 1. AudioManager를 통한 회복 효과음 재생
        if (!string.IsNullOrEmpty(healSfxName) && AudioManager.Inst != null)
        {
            AudioManager.Inst.PlaySFX(healSfxName, healSfxPitch, healSfxVolume);
        }

        // 2. 커스텀 파티클 프리팹이 있으면 플레이어 위치에 생성
        if (healEffectPrefab != null)
        {
            GameObject fx = Instantiate(healEffectPrefab, effectPos, Quaternion.identity, playerTransform);
            Destroy(fx, 2.5f);
            return;
        }

        // 3. 커스텀 프리팹이 없으면 기본 내장 3D 회복 파티클 생성
        SpawnDefaultHealParticles(playerTransform, effectPos);
    }

    private void SpawnDefaultHealParticles(Transform playerTransform, Vector3 worldPos)
    {
        GameObject fxObj = new GameObject("HealEffect");
        fxObj.transform.SetParent(playerTransform, true);
        fxObj.transform.position = worldPos;

        ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startColor = healColor;
        main.gravityModifier = -0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.45f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(healColor, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colorOverLifetime.color = grad;

        var sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        AnimationCurve curve = new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f)
        );
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

        ParticleSystemRenderer psRenderer = fxObj.GetComponent<ParticleSystemRenderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        if (shader != null)
        {
            Material mat = new Material(shader);
            mat.color = healColor;
            psRenderer.material = mat;
        }

        ps.Play();
        Destroy(fxObj, 1.5f);
    }
}