using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 창자 보스 빔 공격 때 생기는 '끓는 마그마 바다' 데미지 구역. (3D 버전: 바닥 X-Z 평면에 깔림)
// - 이 스크립트 안의 '바닥 좌표 (x, y)'는 월드 (x, z). 높이는 SurfaceY (Director가 바닥 높이로 정해 줌)
//   경고 표시(Warn) -> 벽의 구멍에서 오물이 쏟아져 나와 반대쪽 벽까지 퍼지며 데미지 시작(Activate) -> (빔 공격) -> 오물이 사라짐(Deactivate)
// - 보이는 모양은 퍼지는 앞쪽과 가운데 쪽 가장자리가 물결치는 자연스러운 모양이고, 피해 판정은 항상 직사각형(오물이 퍼진 만큼)임
// - 바닥 그림은 정지된 타일 한 장 + 가끔 뽀글 올라오는 거품 몇 개
// - IntestineBossDirector가 부름. Director 프리팹의 루트에 이 컴포넌트를 붙이고 그림을 넣어 두면 설정이 저장됨.
public class IntestineSludgeZone : MonoBehaviour
{
    [Header("그림")]
    [Tooltip("오물 바닥 타일 (Gut_Line_Sludge_Tile.png). Import 설정에서 Wrap Mode를 Repeat로! 비우면 단색")]
    [SerializeField] private Texture2D sludgeTexture;
    [SerializeField] private float tileWorldSize = 8f;       // 타일 한 장이 차지하는 월드 크기(유닛). 512px / PPU 64 = 8
    [SerializeField] private Color sludgeTint = Color.white;
    [SerializeField] private Sprite[] bubbleFrames;          // 거품 터짐 애니메이션 (Gut_Line_SludgeBubble_Sheet 8장)
    [SerializeField] private float bubbleFps = 8f;
    [SerializeField] private Vector2 bubbleInterval = new Vector2(0.12f, 0.4f);   // 거품이 올라오는 간격(초)
    [SerializeField] private int maxBubbles = 8;
    [SerializeField] private Color inkColor = new Color(0.08f, 0.02f, 0.03f, 1f);       // 가장자리 외곽선
    [SerializeField] private Color edgeLightColor = new Color(1f, 0.45f, 0.08f, 0.9f);   // 가장자리 안쪽 밝은 선
    [SerializeField] private bool showInkLine = true;          // 가장자리 어두운 외곽선
    [SerializeField] private bool showEdgeLight = true;        // 가장자리 안쪽 빛나는 선 (끄면 안 보임)
    [SerializeField] private float inkWidth = 0.1f;
    [SerializeField] private float edgeLightWidth = 0.2f;
    [SerializeField] private int sortingOrder = 2;           // 바닥보다 위, 구멍(5)·보스·플레이어보다 아래. 플레이어가 가려지면 낮추고, 바닥에 묻히면 올리세요

    [Header("끓는 마그마 효과")]
    [Tooltip("마그마 빛이 숨쉬듯 밝아졌다 어두워지는 속도 (0 = 끔)")]
    [SerializeField] private float glowPulseSpeed = 2.4f;
    [Tooltip("밝기 변화 크기 (0 ~ 0.4)")]
    [Range(0f, 0.4f)][SerializeField] private float glowPulseAmount = 0.15f;
    [Tooltip("바닥 무늬가 천천히 흐르는 속도 (타일 / 초). (0, 0)이면 멈춤")]
    [SerializeField] private Vector2 flowSpeed = new Vector2(0.025f, 0.012f);

    [Header("경고 표시")]
    [SerializeField] private Sprite warningTile;             // 경고 줄무늬 타일 (Gut_Line_SludgeWarning). 비우면 단색
    [SerializeField] private Color warningColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color borderColor = new Color(1f, 0.4f, 0.08f, 1f);
    [SerializeField] private float borderWidth = 0.14f;
    [SerializeField] private float warningFadeOut = 0.25f;   // 오물이 나오기 직전, 경고가 사라지는 데 걸리는 시간 (경고 시간 끝 부분)

    [Header("퍼지는 모양")]
    [Tooltip("가운데 쪽 가장자리가 물결치는 크기(유닛)")]
    [SerializeField] private float edgeWobble = 0.35f;
    [Tooltip("앞쪽 가장자리가 들쭉날쭉하게 앞서거나 뒤처지는 정도 (0 = 일직선, 클수록 물줄기처럼 갈라짐)")]
    [Range(0f, 0.8f)][SerializeField] private float frontRoughness = 0.4f;

    [Header("시간")]
    [SerializeField] private float warningTime = 1.2f;       // 경고 표시 시간
    [SerializeField] private float spreadTime = 1.3f;        // 오물이 구멍에서 쏟아져 반대쪽 벽까지 퍼지는 시간 (퍼지기 시작할 때부터 피해 시작)
    [SerializeField] private float fadeOutTime = 0.5f;       // 사라지는 시간 (피해는 사라지기 시작할 때 끝남)

    [Header("피해")]
    [SerializeField] private int damage = 1;                 // 한 번에 주는 피해 (체력 1 = 하트 반 칸)
    [SerializeField] private float damageInterval = 0.6f;    // 구역 안에 있는 동안 피해 간격(초)
    [SerializeField] private float enterGrace = 0.2f;        // 구역에 들어온 뒤 첫 피해까지

    public bool IsActive => damaging;
    public float SurfaceY { get; set; }                       // 오물이 깔리는 높이 (바닥 표면 + 살짝)
    // 세로 모드: 오물이 위/아래(안쪽/카메라 쪽) 벽에서 쏟아져 앞뒤로 퍼짐 (보스가 위/아래 벽에서 빔을 쏠 때).
    // 내부 계산은 가로 모드와 같고, 월드에 놓을 때만 x와 z를 바꿈
    private bool vertical;
    private Rect worldRect;
    private Vector3 ToWorld3(float ix, float iy, float h) => vertical ? new Vector3(iy, h, ix) : new Vector3(ix, h, iy);
    private Vector2 ToInternal(Vector2 g) => vertical ? new Vector2(g.y, g.x) : g;
    [SerializeField] private float bubbleTilt = 60f;          // 거품 그림 기울기 (카메라를 향하게)
    public float WarningTime => warningTime;

    private const int NX = 64, NY = 28;

    private SpriteRenderer warnSr;
    private LineRenderer border, inkLine, edgeLine;
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    private Mesh mesh;
    private Material mat;
    private Rect rect;                    // 데미지 구역 전체(직사각형)
    private Vector3[] meshVerts;          // 마지막으로 만든 메시 꼭짓점 (UV 흐름용)
    private Vector2[] meshUvs;
    private Vector2 uvOffset;
    private float meshAlpha = 1f;
    private readonly float[] rowL = new float[NY + 1];   // 줄마다 오물이 퍼진 길이 (피해 판정에도 씀)
    private float originY;                               // 오물이 쏟아져 나오는 구멍의 높이
    private bool midlineAtBottom;
    private bool damaging, visible, meshOn;
    private float dmgTimer, bubbleTimer;
    private PlayerHealth player;
    private static Sprite whiteSprite;
    private int layerId;

    // 모양 난수 (구역이 만들어질 때마다 새로 정함)
    private float[] frontPh = new float[3], midPh = new float[3];
    private float startX, dir;
    private readonly List<Bubble> bubbles = new List<Bubble>();
    private class Bubble { public SpriteRenderer sr; public float t0; }
    private static float lastSharedHit = -999f;

    // 프로젝트가 '도메인 리로드 끄기'(Enter Play Mode Options)로 설정되어 있어서 static 값이 플레이 사이에 남음.
    // 남아 있으면 이전 플레이의 마지막 피해 시각(예: 300초)이 그대로 있어서, 새 플레이에서 Time.time이 그 값을 넘을 때까지 마그마 피해가 안 들어감 → 플레이 시작마다 초기화
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { lastSharedHit = -999f; }

    private void OnDestroy()
    {
        if (warnSr != null) Destroy(warnSr.gameObject);
        if (border != null) Destroy(border.gameObject);
        if (inkLine != null) Destroy(inkLine.gameObject);
        if (edgeLine != null) Destroy(edgeLine.gameObject);
        if (meshRenderer != null) Destroy(meshRenderer.gameObject);
        if (mesh != null) Destroy(mesh);
        if (mat != null) Destroy(mat);
        ClearBubbles();
    }

    // ---------------- 외부에서 부르는 것 ----------------
    // 1) 경고 표시. midlineAtBottom = 구역의 아래쪽 변이 방 가운데 선임 (보스가 아래쪽에서 나와 구역이 위 절반일 때 true)
    // verticalMode = true면 세로 모드: midlineAtBottom은 '구역의 왼쪽 변(x 작은 쪽)이 방 가운데 선'이라는 뜻
    // borderOutline: 테두리를 이 점들로 그림 (여러 구역을 하나의 L자 경고로 보일 때). showBorder = false면 테두리 없음
    public IEnumerator Warn(Rect worldRect, int sortingLayerId, bool midlineAtBottom, bool verticalMode = false,
                            Vector3[] borderOutline = null, bool showBorder = true)
    {
        this.midlineAtBottom = midlineAtBottom;
        vertical = verticalMode;
        Build(worldRect, sortingLayerId);
        if (borderOutline != null && borderOutline.Length >= 2)
        {
            border.positionCount = borderOutline.Length;
            border.SetPositions(borderOutline);
        }
        damaging = false; visible = true; meshOn = false;
        SetMeshVisible(false);
        warnSr.gameObject.SetActive(true);
        border.gameObject.SetActive(showBorder);
        for (float t = 0f; t < warningTime; t += Time.deltaTime)
        {
            // 점점 빨리 깜빡임
            float k = t / Mathf.Max(0.01f, warningTime);
            float blink = 0.55f + 0.45f * Mathf.Sin(t * Mathf.Lerp(8f, 22f, k));
            // 경고 시간의 마지막 warningFadeOut 초 동안 서서히 사라짐 (오물이 나오기 직전에 경고가 없어짐)
            float fade = Mathf.Clamp01((warningTime - t) / Mathf.Max(0.01f, warningFadeOut));
            SetAlpha(warnSr, warningColor, blink * fade);
            SetBorder(borderColor, blink * fade);
            yield return null;
        }
        warnSr.gameObject.SetActive(false);
        border.gameObject.SetActive(false);
    }

    // 2) 오물이 벽의 구멍에서 쏟아져 반대쪽 벽까지 퍼짐 + 피해 시작.
    //    가로 모드: fromRight = 구멍이 오른쪽 벽, originWorldY = 구멍의 z
    //    세로 모드: fromRight = 구멍이 안쪽(위) 벽, originWorldY = 구멍의 x
    //    meshWorldRect: (선택) 오물이 실제로 덮을 사각형. 다른 구역과 살짝 겹쳐 틈이 안 생기게 경고보다 넓힐 때 사용
    public IEnumerator Activate(bool fromRight, float originWorldY, Rect? meshWorldRect = null)
    {
        if (meshWorldRect.HasValue)
        {
            Rect w = meshWorldRect.Value;
            rect = vertical ? new Rect(w.y, w.x, w.height, w.width) : w;
        }
        originY = Mathf.Clamp(originWorldY, rect.yMin, rect.yMax);
        if (!visible) yield break;
        damaging = true; dmgTimer = enterGrace;
        border.gameObject.SetActive(false);                    // 경고 테두리는 경고가 끝나면 없앰
        dir = fromRight ? -1f : 1f;
        startX = fromRight ? rect.xMax : rect.xMin;
        for (int i = 0; i < 3; i++) { frontPh[i] = Random.Range(0f, 6.28f); midPh[i] = Random.Range(0f, 6.28f); }
        SetMeshAlpha(1f);
        SetMeshVisible(true);
        meshOn = true;
        bubbleTimer = Random.Range(0.2f, 0.6f);

        for (float t = 0f; t < spreadTime; t += Time.deltaTime)
        {
            Reveal(Mathf.Clamp01(t / Mathf.Max(0.01f, spreadTime)));
            yield return null;
        }
        Reveal(1f);
        warnSr.gameObject.SetActive(false);
    }

    // 3) 오물이 사라지고 원래대로
    public IEnumerator Deactivate()
    {
        damaging = false;
        if (!visible) yield break;
        for (float t = 0f; t < fadeOutTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.SmoothStep(0f, 1f, t / Mathf.Max(0.01f, fadeOutTime));
            SetMeshAlpha(k);
            yield return null;
        }
        HideNow();
    }

    // 이 사각형(월드 x, z) 안에 있는 가장자리 선은 그리지 않음: 옆 구역과 맞닿은 곳에 선이 생기지 않게. width 0이면 끔
    public void SuppressEdgesIn(Rect worldRect) { suppressRect = worldRect; }
    private Rect suppressRect;
    private bool Suppressed(Vector3 p) => suppressRect.width > 0f && suppressRect.Contains(new Vector2(p.x, p.z));

    // 다른 구역(같은 보스의 두 번째 오물 구역)이 Inspector 설정을 그대로 쓰도록 복사
    public void CopySettingsFrom(IntestineSludgeZone s)
    {
        if (s == null || s == this) return;
        sludgeTexture = s.sludgeTexture; tileWorldSize = s.tileWorldSize; sludgeTint = s.sludgeTint;
        bubbleFrames = s.bubbleFrames; bubbleFps = s.bubbleFps; bubbleInterval = s.bubbleInterval; maxBubbles = s.maxBubbles;
        inkColor = s.inkColor; edgeLightColor = s.edgeLightColor; showInkLine = s.showInkLine; showEdgeLight = s.showEdgeLight;
        inkWidth = s.inkWidth; edgeLightWidth = s.edgeLightWidth; sortingOrder = s.sortingOrder;
        glowPulseSpeed = s.glowPulseSpeed; glowPulseAmount = s.glowPulseAmount; flowSpeed = s.flowSpeed;
        warningTile = s.warningTile; warningColor = s.warningColor; borderColor = s.borderColor; borderWidth = s.borderWidth;
        warningFadeOut = s.warningFadeOut; edgeWobble = s.edgeWobble; frontRoughness = s.frontRoughness;
        warningTime = s.warningTime; spreadTime = s.spreadTime; fadeOutTime = s.fadeOutTime;
        damage = s.damage; damageInterval = s.damageInterval; enterGrace = s.enterGrace; bubbleTilt = s.bubbleTilt;
    }

    public float EdgeWobble => edgeWobble;

    // 즉시 없앰 (보스가 죽거나 꺼질 때)
    public void HideNow()
    {
        damaging = false; visible = false; meshOn = false;
        if (warnSr != null) warnSr.gameObject.SetActive(false);
        if (border != null) border.gameObject.SetActive(false);
        SetMeshVisible(false);
        ClearBubbles();
    }

    // ---------------- 내부 ----------------
    private void Update()
    {
        if (!visible) return;
        UpdateBubbles();
        UpdateMagma();

        if (!damaging) return;
        if (player == null) player = FindAnyObjectByType<PlayerHealth>();
        if (player == null) return;

        if (InsideSludge(ToInternal(Gut3D.G(player.transform.position))))
        {
            dmgTimer -= Time.deltaTime;
            if (dmgTimer <= 0f)
            {
                // 두 구역이 겹친 곳에서 한꺼번에 두 번 맞지 않게: 모든 오물 구역이 피해 간격을 함께 씀
                if (lastSharedHit > Time.time) lastSharedHit = -999f;   // 혹시 이전 플레이 값이 남아 있으면 버림
                if (Time.time - lastSharedHit >= damageInterval * 0.9f) { player.TakeDamage(damage); lastSharedHit = Time.time; }
                dmgTimer = damageInterval;
            }
        }
        else dmgTimer = enterGrace;   // 나갔다 들어오면 다시 잠깐 여유
    }

    // ----- 오물 모양 -----
    private float Wobble(float x)
    {
        return edgeWobble * (0.55f * Mathf.Sin(x * 0.9f + midPh[0]) + 0.3f * Mathf.Sin(x * 2.3f + midPh[1]) + 0.15f * Mathf.Sin(x * 5.1f + midPh[2]));
    }

    private float RowNoise(float v)   // -1 ~ 1
    {
        return 0.5f * Mathf.Sin(v * 7.3f + frontPh[0]) + 0.3f * Mathf.Sin(v * 13.1f + frontPh[1]) + 0.2f * Mathf.Sin(v * 23f + frontPh[2]);
    }

    // u(0~1) 만큼 퍼진 모양으로 메시와 가장자리 선을 다시 만듦
    // 오물이 벽 구멍(originY 높이)에서 쏟아져 나와 반원 모양으로 퍼지다가 구역 전체를 덮음
    private void Reveal(float u)
    {
        float yWall = midlineAtBottom ? rect.yMax : rect.yMin;
        float yMid0 = midlineAtBottom ? rect.yMin : rect.yMax;
        float inward = midlineAtBottom ? 1f : -1f;       // 가운데 선에서 벽 쪽으로 향하는 y 방향
        int vc = (NX + 1) * (NY + 1);
        var verts = new Vector3[vc];
        var uvs = new Vector2[vc];

        // 퍼지는 반지름: 구멍에서 가장 먼 모서리까지 닿도록 넉넉히
        float far = Mathf.Max(originY - rect.yMin, rect.yMax - originY);
        float rMax = Mathf.Sqrt(rect.width * rect.width + far * far) * 1.4f;
        float R = rMax * (1f - Mathf.Pow(1f - u, 1.5f));

        for (int j = 0; j <= NY; j++)
        {
            float v = j / (float)NY;
            float y0 = yWall + (yMid0 - yWall) * v;
            float dy = y0 - originY;
            float r = R * (1f + frontRoughness * 0.25f * RowNoise(v));     // 줄마다 조금씩 앞서거나 뒤처짐
            float len = r * r > dy * dy ? Mathf.Sqrt(r * r - dy * dy) : 0f;   // 구멍을 중심으로 한 원
            // 퍼지는 도중에만 앞쪽이 잔물결침
            float ripple = 0.25f * Mathf.Sin(v * 31f + u * 9f) * Mathf.Clamp01(len / 2f) * (1f - u);
            rowL[j] = Mathf.Clamp(len + ripple, 0f, rect.width);
        }

        for (int j = 0; j <= NY; j++)
        {
            float v = j / (float)NY;
            for (int i = 0; i <= NX; i++)
            {
                float x = startX + dir * (i / (float)NX) * rowL[j];
                float yMid = yMid0 + Wobble(x);
                float y = yWall + (yMid - yWall) * v;
                int k = j * (NX + 1) + i;
                verts[k] = ToWorld3(x, y, SurfaceY);
                uvs[k] = new Vector2(verts[k].x / tileWorldSize, verts[k].z / tileWorldSize) + uvOffset;   // 바닥 (x, z) + 흐름
            }
        }
        if (mesh == null) { mesh = new Mesh(); mesh.name = "SludgeMesh"; meshFilter.sharedMesh = mesh; }
        if (mesh.vertexCount != vc)
        {
            var tris = new int[NX * NY * 6];
            int t = 0;
            for (int j = 0; j < NY; j++)
                for (int i = 0; i < NX; i++)
                {
                    int a = j * (NX + 1) + i, b = a + 1, c = a + (NX + 1), d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            mesh.Clear();
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
        }
        else { mesh.vertices = verts; mesh.uv = uvs; }
        mesh.RecalculateBounds();
        meshVerts = verts; meshUvs = uvs;

        // 가장자리 선: 오물이 있는 줄만 따라감. 앞쪽 가장자리(벽쪽 -> 가운데쪽) 다음 가운데 쪽 가장자리(앞 -> 시작 벽). 벽 쪽 변에는 선을 안 그림
        var ink = new List<Vector3>(); var lite = new List<Vector3>();
        for (int j = 0; j <= NY; j++)
        {
            if (rowL[j] < 0.08f) continue;
            Vector3 p = verts[j * (NX + 1) + NX];
            if (Suppressed(p)) continue;   // 옆 구역과 맞닿은 곳은 선 없음
            ink.Add(p + Vector3.up * 0.01f); lite.Add(p - ToWorld3(dir * 0.22f, 0f, 0f) + Vector3.up * 0.01f);
        }
        if (rowL[NY] >= 0.08f)
            for (int i = NX - 1; i >= 0; i--)
            {
                Vector3 p = verts[NY * (NX + 1) + i];
                if (Suppressed(p)) continue;
                ink.Add(p + Vector3.up * 0.01f); lite.Add(p + ToWorld3(0f, inward * 0.22f, 0.01f));
            }
        inkLine.positionCount = ink.Count; inkLine.SetPositions(ink.ToArray());
        edgeLine.positionCount = lite.Count; edgeLine.SetPositions(lite.ToArray());
    }

    // 이 위치에 지금 오물이 퍼져 있는가 (피해 판정 + 거품 위치). 최종적으로는 구역 전체(직사각형)가 됨
    private bool InsideSludge(Vector2 p, float margin = 0f)
    {
        if (!meshOn) return false;
        if (p.x < rect.xMin + margin || p.x > rect.xMax - margin || p.y < rect.yMin + margin || p.y > rect.yMax - margin) return false;
        float yWall = midlineAtBottom ? rect.yMax : rect.yMin;
        float yMid0 = midlineAtBottom ? rect.yMin : rect.yMax;
        float v = Mathf.Clamp01((p.y - yWall) / (yMid0 - yWall));
        float f = v * NY; int j = Mathf.Min((int)f, NY - 1); float k = f - j;
        float len = Mathf.Lerp(rowL[j], rowL[j + 1], k);
        float d = (p.x - startX) * dir;
        return d >= 0f && d <= len - margin;
    }

    private void SetMeshVisible(bool on)
    {
        if (meshRenderer != null) meshRenderer.gameObject.SetActive(on);
        if (inkLine != null) inkLine.gameObject.SetActive(on && showInkLine);
        if (edgeLine != null) edgeLine.gameObject.SetActive(on && showEdgeLight);
    }

    private void SetMeshAlpha(float a)
    {
        meshAlpha = a;
        if (mat != null) { Color c = TintColor(); c.a *= a; mat.color = c; }
        if (inkLine != null) { Color c = inkColor; c.a *= a; inkLine.startColor = inkLine.endColor = c; }
        if (edgeLine != null) { Color c = edgeLightColor; c.a *= a; edgeLine.startColor = edgeLine.endColor = c; }
    }

    // 마그마가 숨쉬듯 밝기가 변하고, 무늬가 천천히 흐름
    private void UpdateMagma()
    {
        if (!meshOn || mat == null) return;
        if (glowPulseSpeed > 0f && glowPulseAmount > 0f)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(Time.time * glowPulseSpeed) * 0.7f + 0.15f * Mathf.Sin(Time.time * glowPulseSpeed * 2.7f + 1.3f);
            float k = 1f - glowPulseAmount + glowPulseAmount * p;
            Color c = TintColor(); c.r *= k; c.g *= k; c.b *= k; c.a *= meshAlpha;
            mat.color = c;
        }
        if (flowSpeed != Vector2.zero && mesh != null && meshVerts != null && meshUvs != null && meshVerts.Length == mesh.vertexCount)
        {
            // 흐름 위치를 시간으로 정함: 두 구역이 겹쳐도 무늬가 똑같이 이어짐
            Vector2 target = new Vector2(Mathf.Repeat(flowSpeed.x * Time.time, 1f), Mathf.Repeat(flowSpeed.y * Time.time, 1f));
            Vector2 step = target - uvOffset;
            uvOffset = target;
            for (int i = 0; i < meshUvs.Length; i++) meshUvs[i] += step;
            mesh.uv = meshUvs;
        }
    }

    private Color TintColor() { return sludgeTexture != null ? sludgeTint : new Color(0.9f, 0.3f, 0.05f, 1f); }

    // ----- 거품 -----
    private void UpdateBubbles()
    {
        // 지난 거품 정리 + 프레임 진행
        for (int i = bubbles.Count - 1; i >= 0; i--)
        {
            Bubble b = bubbles[i];
            int f = (int)((Time.time - b.t0) * bubbleFps);
            if (b.sr == null || f >= bubbleFrames.Length) { if (b.sr != null) Destroy(b.sr.gameObject); bubbles.RemoveAt(i); continue; }
            b.sr.sprite = bubbleFrames[f];
        }
        if (!meshOn || bubbleFrames == null || bubbleFrames.Length == 0) return;

        bubbleTimer -= Time.deltaTime;
        if (bubbleTimer > 0f || bubbles.Count >= maxBubbles) return;
        bubbleTimer = Random.Range(bubbleInterval.x, bubbleInterval.y);

        // 오물이 퍼진 곳 안쪽에서 아무 데나 (몇 번 시도해서 안 맞으면 이번엔 건너뜀)
        Vector2 pos = Vector2.zero; bool found = false;
        for (int tries = 0; tries < 8 && !found; tries++)
        {
            pos = new Vector2(Random.Range(rect.xMin, rect.xMax), Random.Range(rect.yMin + 0.7f, rect.yMax - 0.7f));
            found = InsideSludge(pos, 0.8f);
        }
        if (!found) return;
        float x = pos.x, y = pos.y;
        var go = new GameObject("SludgeBubble");
        go.transform.position = ToWorld3(x, y, SurfaceY + 0.05f);
        go.transform.rotation = Quaternion.Euler(bubbleTilt, 0f, 0f);   // 거품은 카메라를 향해 솟음
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = bubbleFrames[0];
        sr.sortingLayerID = layerId; sr.sortingOrder = sortingOrder + 3;
        bubbles.Add(new Bubble { sr = sr, t0 = Time.time });
    }

    private void ClearBubbles()
    {
        foreach (Bubble b in bubbles) if (b.sr != null) Destroy(b.sr.gameObject);
        bubbles.Clear();
    }

    // ----- 만들기 -----
    private void Build(Rect worldRect, int layerId)
    {
        this.worldRect = worldRect; this.layerId = layerId;
        rect = vertical ? new Rect(worldRect.y, worldRect.x, worldRect.height, worldRect.width) : worldRect;   // 내부 계산용
        for (int i = 0; i < rowL.Length; i++) rowL[i] = 0f;
        if (warnSr == null) warnSr = new GameObject("SludgeWarning").AddComponent<SpriteRenderer>();
        if (border == null)
        {
            border = MakeLine("SludgeBorder", 4);
            border.loop = true;
        }
        if (meshRenderer == null)
        {
            var go = new GameObject("SludgeSea");
            meshFilter = go.AddComponent<MeshFilter>();
            meshRenderer = go.AddComponent<MeshRenderer>();
            mat = new Material(Shader.Find("Sprites/Default"));
            meshRenderer.sharedMaterial = mat;
            meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            inkLine = MakeLine("SludgeInk", 2);
            edgeLine = MakeLine("SludgeEdgeLight", 2);
        }
        mat.mainTexture = sludgeTexture != null ? sludgeTexture : Texture2D.whiteTexture;
        SetMeshAlpha(1f);

        meshRenderer.sortingLayerID = layerId; meshRenderer.sortingOrder = sortingOrder;
        inkLine.sortingLayerID = layerId; inkLine.sortingOrder = sortingOrder + 2;
        edgeLine.sortingLayerID = layerId; edgeLine.sortingOrder = sortingOrder + 1;
        inkLine.startWidth = inkLine.endWidth = inkWidth;
        edgeLine.startWidth = edgeLine.endWidth = edgeLightWidth;

        PlaceWarning();
        border.sortingLayerID = layerId; border.sortingOrder = sortingOrder + 2;
        border.startWidth = border.endWidth = borderWidth;
        border.positionCount = 4;
        Vector2 c = worldRect.center, h = worldRect.size * 0.5f;
        border.SetPosition(0, new Vector3(c.x - h.x, SurfaceY + 0.02f, c.y - h.y));
        border.SetPosition(1, new Vector3(c.x - h.x, SurfaceY + 0.02f, c.y + h.y));
        border.SetPosition(2, new Vector3(c.x + h.x, SurfaceY + 0.02f, c.y + h.y));
        border.SetPosition(3, new Vector3(c.x + h.x, SurfaceY + 0.02f, c.y - h.y));
        if (mesh != null) mesh.Clear();
    }

    private LineRenderer MakeLine(string n, int points)
    {
        var go = new GameObject(n);
        var lr = go.AddComponent<LineRenderer>();
        lr.material = new Material(Shader.Find("Sprites/Default"));
        lr.useWorldSpace = true; lr.positionCount = points;
        lr.numCornerVertices = 3; lr.numCapVertices = 3;
        lr.alignment = LineAlignment.TransformZ;            // 바닥에 눕혀 그림
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        return lr;
    }

    // 경고 표시는 사각형 전체에 줄무늬를 깖
    private void PlaceWarning()
    {
        warnSr.sortingLayerID = layerId; warnSr.sortingOrder = sortingOrder - 1;
        warnSr.transform.position = new Vector3(worldRect.center.x, SurfaceY + 0.01f, worldRect.center.y);
        warnSr.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 바닥에 눕힘 (그림 가로 = x, 세로 = z)
        if (warningTile != null)
        {
            warnSr.sprite = warningTile;
            warnSr.drawMode = SpriteDrawMode.Tiled;
            warnSr.tileMode = SpriteTileMode.Continuous;
            warnSr.size = worldRect.size;
            warnSr.transform.localScale = Vector3.one;
        }
        else
        {
            if (whiteSprite == null)
            {
                var tex = new Texture2D(4, 4); var px = new Color[16];
                for (int i = 0; i < 16; i++) px[i] = Color.white;
                tex.SetPixels(px); tex.Apply(); tex.filterMode = FilterMode.Point;
                whiteSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // 1유닛 크기
            }
            warnSr.sprite = whiteSprite;
            warnSr.drawMode = SpriteDrawMode.Simple;
            warnSr.transform.localScale = new Vector3(worldRect.width, worldRect.height, 1f);
        }
    }

    private void SetAlpha(SpriteRenderer sr, Color baseColor, float a)
    {
        if (sr == null) return;
        Color c = baseColor; c.a = baseColor.a * a; sr.color = c;
    }

    private void SetBorder(Color c, float a)
    {
        if (border == null) return;
        c.a *= a; border.startColor = border.endColor = c;
    }
}