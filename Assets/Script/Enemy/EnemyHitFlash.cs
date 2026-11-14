using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 적이 맞았을 때 몸이 흰색으로 반짝이는 효과.
// EnemyHealth가 자동으로 붙여 주므로, 프리팹에 직접 추가할 필요가 없다. (모든 적/보스에 적용됨)
public class EnemyHitFlash : MonoBehaviour
{
    [SerializeField] private float duration = 0.12f;   // 반짝이는 전체 시간(초). 앞쪽 절반은 완전 흰색, 뒤쪽 절반은 서서히 사라짐

    // 원본 그림 -> 흰색 실루엣 그림 (한 번 만들면 재사용)
    private static readonly Dictionary<Texture2D, Texture2D> whiteTextures = new Dictionary<Texture2D, Texture2D>();
    private static readonly Dictionary<Sprite, Sprite> whiteSprites = new Dictionary<Sprite, Sprite>();

    private SpriteRenderer source;    // 원래 그림
    private SpriteRenderer overlay;   // 그 위에 겹치는 흰색 그림
    private Coroutine routine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        whiteTextures.Clear();
        whiteSprites.Clear();
    }

    private void Awake()
    {
        source = GetComponentInChildren<SpriteRenderer>();
        if (source == null) return;

        // 원래 그림의 자식으로 만들어서 위치, 크기, 회전을 그대로 따라가게 함
        GameObject go = new GameObject("HitFlash");
        go.transform.SetParent(source.transform, false);

        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sortingLayerID = source.sortingLayerID;
        overlay.sortingOrder = source.sortingOrder + 1;
        overlay.sharedMaterial = source.sharedMaterial;
        overlay.enabled = false;
    }

    // 맞았을 때 EnemyHealth가 호출
    public void Flash()
    {
        if (source == null || overlay == null || !isActiveAndEnabled) return;
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(FlashRoutine());
    }

    private void OnDisable()
    {
        if (overlay != null) overlay.enabled = false;
        routine = null;
    }

    private IEnumerator FlashRoutine()
    {
        overlay.enabled = true;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            // 애니메이션으로 그림이 바뀌거나 좌우 반전되어도 따라감
            overlay.sprite = GetWhiteSprite(source.sprite);
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;

            // 앞쪽 절반은 완전 흰색, 뒤쪽 절반은 서서히 투명해짐
            float t = elapsed / duration;
            float alpha = t < 0.5f ? 1f : 1f - (t - 0.5f) * 2f;
            overlay.color = new Color(1f, 1f, 1f, alpha);

            elapsed += Time.unscaledDeltaTime;   // 시간이 멈춘 상태(보스 사망 연출)에서도 반짝이도록 실제 시간 사용
            yield return null;
        }

        overlay.enabled = false;
        routine = null;
    }

    // ---------- 흰색 실루엣 그림 만들기 ----------
    public static Sprite GetWhiteSprite(Sprite src)   // 다른 스크립트(보스 체력바 등)에서도 흰색 그림이 필요할 때 사용
    {
        if (src == null) return null;
        if (whiteSprites.TryGetValue(src, out Sprite cached) && cached != null) return cached;

        Texture2D white = GetWhiteTexture(src.texture);
        Vector2 pivot = new Vector2(src.pivot.x / src.rect.width, src.pivot.y / src.rect.height);
        Sprite made = Sprite.Create(white, src.rect, pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        whiteSprites[src] = made;
        return made;
    }

    // 원본 텍스처에서 투명도는 그대로 두고 색만 전부 흰색으로 바꾼 텍스처를 만듦
    private static Texture2D GetWhiteTexture(Texture2D src)
    {
        if (whiteTextures.TryGetValue(src, out Texture2D cached) && cached != null) return cached;

        RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        Graphics.Blit(src, rt);

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);

        Color32[] pixels = tex.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, pixels[i].a);
        tex.SetPixels32(pixels);
        tex.Apply();
        tex.filterMode = src.filterMode;

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        whiteTextures[src] = tex;
        return tex;
    }
}