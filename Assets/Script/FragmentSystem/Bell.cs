using DG.Tweening;
using UnityEngine;

/// <summary>
/// 종 (3D 씬): 공이 튕기면 꼭대기를 축으로 좌우로 흔들리고, 바닥에서 파동이 퍼져 주변 적에게 데미지.
/// 흔들리는 건 메시(그림)만이라 충돌 판정(루트의 캡슐)은 그대로. 거리 계산은 바닥 좌표 (x, z)
/// </summary>
public class Bell : SpecialObject
{
    [Header("파동")]
    [SerializeField] private float waveRadius = 4.5f;
    [Tooltip("파동 데미지 (콤보와 상관없이 고정)")]
    [SerializeField] private int waveDamage = 3;
    [SerializeField] private Color waveColor = new(1f, 0.85f, 0.4f, 0.9f);
    [SerializeField] private float waveTime = 0.35f;

    [Header("흔들림")]
    [SerializeField] private float swingAngle = 15f;
    [SerializeField] private float swingTime = 1f;

    private Transform swingPivot;

    // 프리팹에 SwingPivot 자식이 있으면 그걸 흔듦 (3D 종: 종 몸통 + 아래 사슬), 없으면 루트 메시로 만듦
    private void Awake()
    {
        swingPivot = transform.Find("SwingPivot");
        if (swingPivot == null) swingPivot = CreateSwingVisual();
    }

    public override void OnBallHit(BallContext ctx)
    {
        PlaySfx();
        Swing(ctx.ball != null && ctx.ball.transform.position.x < transform.position.x);
        Wave();
    }

    // 왼쪽에서 맞으면 아래쪽이 오른쪽으로 밀려남 (꼭대기 축, 앞뒤(z) 축 기준 반시계 = +각도 → 화면에서 좌우로 흔들림)
    private void Swing(bool fromLeft)
    {
        if (swingPivot == null) return;
        swingPivot.DOKill(true);
        swingPivot.DOPunchRotation(new Vector3(0f, 0f, fromLeft ? swingAngle : -swingAngle), swingTime, 4, 0.6f)
            .SetLink(gameObject);
    }

    private void Wave()
    {
        Vector2 origin = Ground3D.ToGround(transform.position); // 종이 선 바닥에서 퍼짐
        foreach (var enemy in FindObjectsByType<EnemyHealth>())
            if (Vector2.Distance(origin, Ground3D.ToGround(enemy.transform.position)) <= waveRadius)
                enemy.TakeDamage(waveDamage, waveColor);
        SpawnRing(origin);
        CameraFollowing.Shake(0.3f);
    }

    // 퍼지면서 흐려지는 고리 (바닥에 눕힘)
    private void SpawnRing(Vector2 origin)
    {
        var sr = new GameObject("BellWave").AddComponent<SpriteRenderer>();
        sr.sprite = Ring;
        sr.color = waveColor;
        sr.sortingOrder = 2;
        sr.transform.SetParent(Ground3D.Root, false);
        sr.transform.localPosition = new Vector3(origin.x, origin.y, Ground3D.Height - 0.03f); // Root의 local +z = 아래: 바닥 바로 위
        sr.transform.localScale = Vector3.one * 0.5f;
        sr.transform.DOScale(waveRadius * 2f, waveTime).SetEase(Ease.OutCubic).SetLink(sr.gameObject);
        sr.DOFade(0f, waveTime).SetEase(Ease.InQuad).SetLink(sr.gameObject);
        Destroy(sr.gameObject, waveTime);
    }

    // 원래 메시를 끄고, 꼭대기를 축으로 도는 자식에 같은 메시를 다시 그림 (콜라이더는 루트에 남아 안 흔들림)
    private Transform CreateSwingVisual()
    {
        if (!TryGetComponent(out MeshFilter filter) || !TryGetComponent(out MeshRenderer original) || filter.sharedMesh == null) return null;
        Bounds b = filter.sharedMesh.bounds; // 종 로컬 단위
        var pivot = new GameObject("SwingPivot").transform;
        pivot.SetParent(transform, false);
        pivot.localPosition = new Vector3(b.center.x, b.max.y, b.center.z);

        var visual = new GameObject("Visual") { layer = gameObject.layer };
        visual.transform.SetParent(pivot, false);
        visual.transform.localPosition = -pivot.localPosition; // 메시 자리는 원래 그대로
        visual.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
        var r = visual.AddComponent<MeshRenderer>();
        r.sharedMaterials = original.sharedMaterials;
        r.shadowCastingMode = original.shadowCastingMode;
        original.enabled = false;
        return pivot;
    }

    // 1유닛 지름 고리 (흰색이라 color로 칠함)
    private static Sprite ring;
    private static Sprite Ring
    {
        get
        {
            if (ring != null) return ring;
            const int size = 128;
            const float thickness = 6f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d) * Mathf.Clamp01(d - (r - thickness)); // 바깥 가장자리 띠만
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return ring = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }
    }
}
