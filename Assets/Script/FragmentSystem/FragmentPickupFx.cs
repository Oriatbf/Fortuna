using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 조각을 먹을 때 플레이어 자리에서 조각 색으로 빛이 터지는 효과 (셰이더 Fortuna/PickupBurst, 머티리얼 Resources/FX/PickupBurst).
/// 카메라를 향한 사각형 하나에 셰이더가 고리, 빛줄기, 번쩍임을 그림. 게임이 느려지거나 멈춰도 원래 속도로 재생.
/// </summary>
public class FragmentPickupFx : MonoBehaviour
{
    private const float Duration = 0.6f;
    private const float Size = 3.2f;       // 월드 크기 (지름)
    private const float Brightness = 2.5f; // HDR 배율: 1보다 크면 Bloom으로 번짐

    private static readonly int ProgressId = Shader.PropertyToID("_Progress");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int SeedId = Shader.PropertyToID("_Seed");
    private static Material material;

    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock block;
    private Color color;
    private float seed, t;

    public static void Spawn(Vector3 at, Color fragmentColor)
    {
        if (material == null) material = Resources.Load<Material>("FX/PickupBurst");
        if (material == null) return;

        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "FragmentPickupFx";
        Destroy(go.GetComponent<Collider>());
        go.transform.position = at;
        go.transform.localScale = Vector3.one * Size;

        var fx = go.AddComponent<FragmentPickupFx>();
        fx.meshRenderer = go.GetComponent<MeshRenderer>();
        fx.meshRenderer.sharedMaterial = material;
        fx.meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        fx.meshRenderer.receiveShadows = false;
        Color c = Color.Lerp(fragmentColor, Color.white, 0.3f) * Brightness; // 어두운 조각 색도 빛나 보이게 살짝 밝힘
        c.a = 1f;
        fx.color = c;
        fx.seed = Random.value * Mathf.PI * 2f; // 빛줄기 각도가 매번 다르게
        fx.block = new MaterialPropertyBlock();
        fx.Apply();
    }

    private void LateUpdate()
    {
        t += Time.unscaledDeltaTime / Duration;
        if (t >= 1f) { Destroy(gameObject); return; }
        Apply();
    }

    private void Apply()
    {
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation; // 항상 화면을 향함
        block.SetFloat(ProgressId, t);
        block.SetColor(ColorId, color);
        block.SetFloat(SeedId, seed);
        meshRenderer.SetPropertyBlock(block);
    }
}
