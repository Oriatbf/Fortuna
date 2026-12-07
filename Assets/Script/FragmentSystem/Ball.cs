using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Ball : MonoBehaviour
{
    [SerializeField] private float speed;
    [SerializeField] private float radius; //공의 반지름
    [SerializeField] private LayerMask wallMask;
    [Tooltip("적 판정 레이어. 맞으면 데미지/HitEnemy 발동 후 튕김 (적이 Default 레이어라 기본값 Default)")]
    [SerializeField] private LayerMask enemyMask = 1; // 1 = Default 레이어
    [SerializeField] private int maxBouncesPerFrame = 4;

    public float Radius => radius;
    public LayerMask WallMask => wallMask;

    public const float SkinWidth = 0.01f; //벽에 딱 안 붙게 함

    private BallContext _ballContext;

    // 공은 Ground3D.Root(바닥 평면) 아래에서 움직임: 위치/방향/경로는 전부 바닥 좌표 (localPosition x, y = 월드 x, z)
    private Vector2 dir;
    private FragmentData[] _fragments = Array.Empty<FragmentData>(); // 발사 시점에 격자판에 설치된 조각

    private readonly RaycastHit[] _hits = new RaycastHit[8]; // CapsuleCast 결과 (매 프레임 new 안 하려고 재사용)

    // 바닥 좌표로 옮긴 충돌. 화면 가장자리는 콜라이더가 없어서 transform이 null
    private struct Hit
    {
        public float distance;
        public Vector2 point, normal;
        public Transform transform;

        //-------------HeartNode 때문에 추가------------------
        public Collider collider;
        //---------------------------------------------------
    }

    // 판정 = 바닥에 세운 기둥(캡슐)을 dir로 밀어 봄 → 높이와 상관없이 바닥 평면에서의 원 판정(2D 때)과 같음
    private const float CastBottom = 0.05f; // 바닥 콜라이더가 생겨도 안 걸리게 살짝 띄움
    private const float CastTop = 2f;       // 벽(1.5)보다 높게
    private int Cast(Vector2 origin, Vector2 direction, float maxDistance, int mask)
    {
        float r = CurrentRadius;
        Vector3 p1 = Ground3D.ToWorld(origin, CastBottom + r), p2 = Ground3D.ToWorld(origin, Mathf.Max(CastBottom + r, CastTop - r));
        return Physics.CapsuleCastNonAlloc(p1, p2, r, Ground3D.ToWorld(direction, 0f), _hits, maxDistance, mask, QueryTriggerInteraction.Ignore);
    }


    private void Awake()
    {
        // 공 자신의 레이어가 판정 마스크에 있으면 CircleCast가 자기 콜라이더에 맞아서 매 프레임 튕기다 바로 사라짐
        if (((wallMask | enemyMask) & (1 << gameObject.layer)) != 0)
            Debug.LogWarning($"[Ball] 공 레이어({LayerMask.LayerToName(gameObject.layer)})가 Wall/Enemy Mask에 들어 있음. 공을 Projectile 레이어로 옮기세요.", this);


        CreateHalo();
        CreateLight();
        if (baseScale == Vector3.zero) baseScale = transform.localScale; // 분열 복제본은 원래 공의 값을 물려받음
        Alive++;
    }

    private void OnDestroy() => Alive--;

    // ───────────────────────── 날아가는 공 수 / 회수 ─────────────────────────

    /// <summary>지금 날아가는 공 수 (분열/추가 발사 포함). 0이어야 다음 발사 가능 (PlayerShooter)</summary>
    public static int Alive { get; private set; }

    /// <summary>지금까지 나온 가장 높은 콤보. 전투방이 시작할 때 0으로 돌리고 끝날 때 골드로 바꿈 (RoomController)</summary>
    public static int BestCombo { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Alive = 0; BestCombo = 0; } // Domain Reload를 꺼도 플레이마다 0부터

    /// <summary>날아가는 공 전부 회수: 콤보를 끊고 바로 사라짐 (사라질 때 발동하는 조각은 안 터짐)</summary>
    public static void RecallAll()
    {
        foreach (var ball in FindObjectsByType<Ball>())
        {
            HitEffect.Spawn(ball.transform.localPosition, Vector2.up, Color.white, null, null, strong: false);
            Destroy(ball.gameObject);
        }
    }

    // ───────────────────────── 콤보 연출 ─────────────────────────

    [Header("콤보 연출")]
    [Tooltip("튕길 때마다 공이 이만큼 커짐 (보이는 크기만, 충돌 판정은 그대로)")]
    [SerializeField] private float growPerBounce = 0.06f;
    [SerializeField] private float maxGrow = 1.6f;
    [Tooltip("튕김 소리는 콤보마다 도레미파솔라시도로 한 음씩 올라가고 이 배율에서 멈춤 (2 = 한 옥타브 위 도, 4 = 두 옥타브)")]
    [SerializeField] private float maxPitch = 4f;
    [Tooltip("부딪힐 때 카메라 흔들림 (0~1)")]
    [SerializeField] private float wallHitShake = 0.05f;
    [SerializeField] private float enemyHitShake = 0.25f;
    [Tooltip("콤보가 오를 때마다 콤보 1당 이만큼 더 흔들림 (콤보가 높을수록 세게). 부딪힘 흔들림에 더해짐")]
    [SerializeField] private float shakePerCombo = 0.03f;
    [SerializeField] private float maxComboShake = 0.5f;

    // 분열 복제본이 이미 커진 크기에서 또 커지지 않게 원래 크기를 기억 (직렬화돼야 Instantiate가 값을 복사함)
    [SerializeField, HideInInspector] private Vector3 baseScale;
    [SerializeField, HideInInspector] private float visualGrow = 1f; // 콤보로 커진 배율 (보이는 크기만). 복제본도 물려받게 직렬화

    // 튕길 때(콤보가 오를 때): 화면 위 COMBO 갱신 + 공 커짐 + 소리 음 올림 + 화면 흔들림
    private void ShowCombo()
    {
        int combo = _ballContext.combo;
        BestCombo = Mathf.Max(BestCombo, combo);
        ComboDisplay.Report(this, combo);
        visualGrow = Mathf.Min(1f + combo * growPerBounce, maxGrow);
        AudioManager.Inst.PlaySFX("Bounce", ComboPitch(combo));
        CameraFollowing.Shake(Mathf.Min(combo * shakePerCombo, maxComboShake));
    }

    private static readonly int[] MajorScale = { 0, 2, 4, 5, 7, 9, 11 }; // 도레미파솔라시 (도에서 몇 반음 위인지)

    // 콤보 1 = 원래 음(도), 2 = 레, 3 = 미 ... 8 = 한 옥타브 위 도. 반음 하나 = 2^(1/12)배
    private float ComboPitch(int combo)
    {
        int step = Mathf.Max(0, combo - 1);
        int semitones = step / 7 * 12 + MajorScale[step % 7];
        return Mathf.Min(Mathf.Pow(2f, semitones / 12f), maxPitch);
    }

    // 부딪힌 자리에 빛 + 불꽃. 콤보 색, 적이면 더 크게
    private void SpawnHitEffect(Hit hit)
    {
        Sprite flash = TryGetComponent(out SpriteRenderer body) ? body.sprite : null;
        bool enemy = _ballContext.target != null; // Move에서 이번에 맞은 적으로 정해 둠
        HitEffect.Spawn(hit.point, hit.normal, ComboDisplay.ColorFor(_ballContext.curBounceCnt), flash, haloMaterial, enemy);
        /*----------------------불똥 이펙트 추가---------------------*/
        // 적을 맞혔으면 공이 날아가던 방향(적 뒤쪽)으로 퍼지는 불똥
        if (enemy)
            HitSparks.Spawn(Ground3D.ToWorld(hit.point, Ground3D.Height), Ground3D.ToWorld(_strikeDir, 0f), 
                ComboDisplay.ColorFor(_ballContext.curBounceCnt));
        /*---------------------------------------------------------*/
        CameraFollowing.Shake(enemy ? enemyHitShake : wallHitShake);
    }

    private void LateUpdate()
    {
        transform.localScale = baseScale * (visualGrow * splitLook * SizeMultiplier); // 콤보, 분열(보이기만) × 크기 능력(판정 포함)
        EmitFlame();
    }

    [Header("콤보 불꽃")]
    [Tooltip("이 콤보부터 공 뒤로 불꽃 꼬리가 나옴")]
    [SerializeField] private int flameStartCombo = 3;
    [Tooltip("이 콤보에서 불꽃이 가장 크고 길고 촘촘함")]
    [SerializeField] private int flameFullCombo = 12;
    [SerializeField] private Color flameLowColor = new(1f, 0.55f, 0.1f);  // 콤보가 낮을 때 끝 색 (주황)
    [SerializeField] private Color flameHighColor = new(0.9f, 0.1f, 0.05f); // 콤보가 높을 때 끝 색 (빨강)

    private Vector2 _flameFrom;
    private float _flameAcc = -1f; // -1 = 아직 불꽃 안 나옴

    // 지나온 거리마다 불꽃을 깔아서, 공이 빨라도 꼬리가 끊기지 않음
    private void EmitFlame()
    {
        int combo = _ballContext?.combo ?? 0;
        Vector2 to = transform.localPosition;
        if (combo < flameStartCombo) { _flameAcc = -1f; return; }
        if (_flameAcc < 0f) { _flameAcc = 0f; _flameFrom = to; }

        float t = Mathf.Clamp01((combo - flameStartCombo) / (float)Mathf.Max(1, flameFullCombo - flameStartCombo));
        float r = CurrentRadius * visualGrow * splitLook; // 분열 공은 불꽃도 작게
        float step = r * Mathf.Lerp(0.9f, 0.35f, t); // 콤보가 높을수록 촘촘하게
        _flameAcc += Vector2.Distance(_flameFrom, to);
        int n = Mathf.Min((int)(_flameAcc / step), 40);
        _flameAcc = Mathf.Min(_flameAcc - n * step, step);

        TryGetComponent(out SpriteRenderer body);
        int layer = body != null ? body.sortingLayerID : 0, order = body != null ? body.sortingOrder - 2 : 0; // 후광(-1)보다 뒤
        Color end = Color.Lerp(flameLowColor, flameHighColor, t);
        float life = Mathf.Lerp(0.15f, 0.35f, t);
        for (int i = 1; i <= n; i++)
        {
            Vector2 p = Vector2.Lerp(_flameFrom, to, i / (float)n);
            ComboFlame.Spawn(p + UnityEngine.Random.insideUnitCircle * (r * 0.3f), UnityEngine.Random.insideUnitCircle * r,
               2f * r * Mathf.Lerp(0.8f, 1.5f, t) * UnityEngine.Random.Range(0.8f, 1.1f), end, life, layer, order);
            if (UnityEngine.Random.value < t * 0.3f) // 콤보가 높으면 작은 불똥이 튐
                ComboFlame.Spawn(p, UnityEngine.Random.insideUnitCircle.normalized * (r * 6f), r * 0.35f, end, 0.3f, layer, order + 1);
        }
        _flameFrom = to;
    }

    // ───────────────────────── 연출 (회전, 빛) ─────────────────────────

    [Header("연출")]
    [Tooltip("초당 회전 각도. 이미지만 돌고 충돌 판정(원)은 그대로")]
    [SerializeField] private float spinSpeed = 540f;
    [Tooltip("공 뒤에 깔리는 후광 머티리얼 (Fortuna/SpriteGlow, Halo Only). 비우면 후광 없음")]
    [SerializeField] private Material haloMaterial;
    [SerializeField] private float haloScale = 1.6f; // 공 이미지보다 몇 배 크게


    [Tooltip("조각 모양 공에서 한 칸의 월드 크기")]
    [SerializeField] private float shapeCellSize = 0.1875f;
    public float ShapeCellSize => shapeCellSize; // 차징 연출(ChargeAssembly)이 같은 크기로 모양을 맞춤

    private static FragmentData _plainPiece;
    private static readonly Color PlainColor = new(0.93f, 0.89f, 0.85f); // 뼈빛 흰색 (UITheme.Text)

    /// <summary>
    /// 조각을 하나도 안 붙였으면 조각 한 칸짜리 정사각형 모양을 돌려줌 (효과 없는 기본 조각).
    /// 공(Init)과 차징 연출(ChargeAssembly)이 같이 써서, 붙인 조각이 있을 때와 똑같이 모이고 흩어짐
    /// </summary>
    public static IReadOnlyDictionary<Vector2Int, FragmentData> OrPlain(IReadOnlyDictionary<Vector2Int, FragmentData> shape)
    {
        if (shape != null && shape.Count > 0) return shape;
        if (_plainPiece == null)
        {
            _plainPiece = ScriptableObject.CreateInstance<FragmentData>();
            _plainPiece.name = _plainPiece.displayName = "기본 조각";
            _plainPiece.cells = new[] { Vector2Int.zero };
            _plainPiece.color = PlainColor;
            _plainPiece.hideFlags = HideFlags.HideAndDontSave;
        }
        return new Dictionary<Vector2Int, FragmentData> { { Vector2Int.zero, _plainPiece } };
    }

   [Tooltip("공에 붙는 포인트 라이트 세기. 바닥/벽(DarkFantasyToon)에 빛 웅덩이가 생김. 0이면 빛 없음")]
   [SerializeField] private float lightIntensity = 2f;
   [SerializeField] private float lightRange = 3f;
   [SerializeField] private Color lightColor = new(1f, 0.6f, 0.5f);

   private void CreateLight()
   {
      if (lightIntensity <= 0f || transform.Find("BallLight") != null) return; // 분열 복제본은 이미 빛을 갖고 있음
      var l = new GameObject("BallLight").AddComponent<Light>();
      l.type = LightType.Point;
      l.color = lightColor;
      l.intensity = lightIntensity;
      l.range = lightRange; // 공 크기(transform 스케일)와 상관없음
      l.shadows = LightShadows.None;
      l.transform.SetParent(transform, false);
   }


    private void CreateHalo()
    {
        if (transform.Find("GlowHalo") != null) return; // 분열 복제본은 이미 후광을 갖고 있음
        if (TryGetComponent(out SpriteRenderer body)) AddHalo(body);
    }

    // 같은 스프라이트를 크게 뒤에 깔아서 빛이 퍼지는 것처럼 보이게
    public void AddHalo(SpriteRenderer body) // 차징 연출(ChargeAssembly)이 프리팹에서 불러 같은 후광을 씀
    {
        if (haloMaterial == null) return;
        var halo = new GameObject("GlowHalo").AddComponent<SpriteRenderer>();
        halo.sprite = body.sprite;
        halo.color = body.color;
        halo.sharedMaterial = haloMaterial;
        halo.sortingLayerID = body.sortingLayerID;
        halo.sortingOrder = body.sortingOrder - 1; // 본체 뒤
        halo.transform.SetParent(body.transform, false);
        halo.transform.localScale = Vector3.one * haloScale;
    }

    // 격자판에 붙인 조각 모양대로 공을 다시 그림. 아무것도 안 붙였으면 기본 공 그대로
    // 충돌은 회전해도 모양을 다 덮는 원 (ponytail: 칸별 정확한 충돌 아님, 필요하면 칸마다 BoxCast)
    private void BuildShape(IReadOnlyDictionary<Vector2Int, FragmentData> shape)
    {
        if (shape == null || shape.Count == 0 || !TryGetComponent(out SpriteRenderer body)) return;
        body.enabled = false;
        var oldHalo = transform.Find("GlowHalo");
        if (oldHalo != null) oldHalo.gameObject.SetActive(false);

        // 모양을 감싸는 사각형의 가운데가 공 중심 (FragmentData.CellCenter와 같은 방식)
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var c in shape.Keys) { min = Vector2.Min(min, c); max = Vector2.Max(max, c); }
        Vector2 center = (min + max) * 0.5f;

        var root = new GameObject("Shape").transform;
        root.SetParent(transform, false);
        root.localScale = Vector3.one * (shapeCellSize / transform.lossyScale.x); // 칸 스프라이트 1유닛 → shapeCellSize
        BuildPieces(shape, root, body.sortingLayerID, body.sortingOrder, AddHalo);

        float reach = 0f; // 중심에서 가장 먼 칸 모서리까지 (칸 단위)
        foreach (var c in shape.Keys)
            reach = Mathf.Max(reach, new Vector2(c.x - center.x, c.y - center.y).magnitude + 0.7071f); // 칸 반 대각선
        radius = reach * shapeCellSize;
    }

    /// <summary>
    /// 붙인 칸 모양을 조각별 묶음(BallPiece)으로 만들어 parent 아래에 둠. 칸 1개 = 1유닛 (parent 스케일로 실제 크기 조절).
    /// 모양을 감싸는 사각형 가운데가 (0,0), 격자판 y는 아래로 증가. 묶음 위치는 그 조각 칸들의 가운데
    /// (부서질 때 조각 하나가 제자리를 축으로 돌며 날아가게). 공(BuildShape)과 차징 연출(ChargeAssembly)이 같이 씀
    /// </summary>
    public static List<BallPiece> BuildPieces(IReadOnlyDictionary<Vector2Int, FragmentData> shape, Transform parent,
       int sortingLayer, int sortingOrder, Action<SpriteRenderer> decorate)
    {
        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var c in shape.Keys) { min = Vector2.Min(min, c); max = Vector2.Max(max, c); }
        Vector2 center = (min + max) * 0.5f;
        Vector2 Offset(Vector2Int c) => new(c.x - center.x, -(c.y - center.y));

        var cellPrefab = InventoryManager.Inst.CellPrefab;
        var pieces = new List<BallPiece>();
        foreach (var group in shape.GroupBy(kv => kv.Value))
        {
            Vector2 mid = Vector2.zero;
            foreach (var kv in group) mid += Offset(kv.Key);
            mid /= group.Count();

            var piece = new GameObject(group.Key.displayName).AddComponent<BallPiece>();
            piece.data = group.Key;
            piece.enabled = false; // 공에 붙어 있는 동안은 가만히
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = mid;
            foreach (var kv in group)
            {
                var cell = Instantiate(cellPrefab, piece.transform);
                cell.transform.localPosition = Offset(kv.Key) - mid;
                cell.transform.localScale = Vector3.one;
                cell.color = group.Key.color;
                cell.sortingLayerID = sortingLayer;
                cell.sortingOrder = sortingOrder;
                decorate?.Invoke(cell);
            }
            pieces.Add(piece);
        }
        return pieces;
    }

    // launchSpeed를 주면 프리팹의 speed 대신 사용 (PlayerShooter 차징 속도)
    // shape: 격자판에 붙인 칸 → 공 모양 (InventoryManager.PlacedCells)
    public void Init(BallContext ctx, Vector2 dir, FragmentData[] fragments = null, float launchSpeed = -1f,
       IReadOnlyDictionary<Vector2Int, FragmentData> shape = null)
    {
        shape = OrPlain(shape); // 조각이 없으면 한 칸짜리 정사각형
        BuildShape(shape);
        _ballContext = ctx;
        this.dir = dir.normalized;
        if (fragments != null) _fragments = fragments;
        if (launchSpeed > 0f) speed = launchSpeed;
        ApplyShapeWeight(shape); // Launch 조각(튕김 증가 등)보다 먼저 깎아야 그 효과가 안 사라짐
        _path.Add(transform.localPosition); // 부메랑이 돌아올 마지막 자리 = 발사한 자리
        Fire(BallEventType.Launch);
        FireExtraShots();
    }

    /*------------------------넉백 추가-------------------------*/
    [Header("넉백")]
    [Tooltip("적을 맞혔을 때 적이 밀려나는 거리(m). 0이면 넉백 없음")]
    [SerializeField] private float knockbackDistance = 0.5f;
    private Vector2 _strikeDir; // 적을 때리는 순간의 공 진행 방향 (튕기기 전)
    /*---------------------------------------------------------*/

    [Header("모양 무게")]
    [Tooltip("모양의 긴 변이 이 칸 수까지는 페널티 없음")]
    [SerializeField] private int freeShapeSize = 4;
    [Tooltip("긴 변이 이 칸 수만큼 더 넘어갈 때마다 튕김 -1 더 (1이면 5x5 -1, 6x6 -2, 7x7 -3)")]
    [SerializeField, Min(1)] private int sizePerLostBounce = 1;
    [SerializeField] private int minBounces = 1;

    // 모양이 클수록(판정이 넓어 맞히기 쉬울수록) 덜 튕김. 분열 복제본은 깎인 값을 그대로 물려받음
    private void ApplyShapeWeight(IReadOnlyDictionary<Vector2Int, FragmentData> shape)
    {
        if (shape == null) return;
        _ballContext.leftBounceCnt = ShapeBounces(shape.Keys, _ballContext.leftBounceCnt);
    }

    // 인벤토리 미리보기도 이걸 씀 (프리팹에서 호출해도 됨)
    // 판정 원은 모양의 가장 먼 칸까지 덮어서, 칸 수가 아니라 가로/세로 중 긴 변으로 판단
    public int ShapeBounces(IEnumerable<Vector2Int> cells, int bounces) => SideBounces(ShapeSide(cells), bounces);

    // 긴 변이 side인 모양의 튕김
    public int SideBounces(int side, int bounces)
    {
        int lost = LostBounces(side);
        return lost == 0 ? bounces : Mathf.Max(minBounces, bounces - lost);
    }

    // 모양의 긴 변 (칸 수). 빈 모양은 0
    public static int ShapeSide(IEnumerable<Vector2Int> cells)
    {
        var list = cells.ToList();
        if (list.Count == 0) return 0;
        return Mathf.Max(list.Max(c => c.x) - list.Min(c => c.x), list.Max(c => c.y) - list.Min(c => c.y)) + 1;
    }

    // 긴 변이 side일 때 줄어드는 튕김 수 = 크기 구간: 4 이하 0, 5 → 1, 6 → 2, 7 → 3
    public int LostBounces(int side) => Mathf.Max(0, Mathf.CeilToInt((side - freeShapeSize) / (float)sizePerLostBounce));

    // 구간 lost의 가장 큰 크기 (0 → 4, 1 → 5 ...). 인벤토리 격자판에 이 크기 테두리를 그림
    public int TierSize(int lost) => freeShapeSize + lost * sizePerLostBounce;

    // 모든 조각의 조건을 먼저 판정하고 그다음 효과 적용
    // (점화가 이번에 건 화상 때문에 화염증폭 조건이 같은 타격에서 맞아버리지 않게)
    private void Fire(BallEventType evt)
    {
        var passed = new bool[_fragments.Length];
        for (int i = 0; i < _fragments.Length; i++) passed[i] = _fragments[i].Passes(evt, _ballContext);
        for (int i = 0; i < _fragments.Length; i++)
            if (_fragments[i].Activate(evt, _ballContext, passed[i]))
                Debug.Log($"[Fragment] {_fragments[i].displayName} 발동 ({evt}) → combo {_ballContext.combo}");
    }

    private void Update()
    {
        CheckKeyCasts();
        // 시간을 느리게 해도(산데비스탄 등 TimeManager.SetTimeScale) 공은 원래 속도. 멈췄을 때(timeScale 0, 조각 고르기 창 등)는 같이 멈춤
        float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        if (_returnIndex >= 0) ReturnMove(CurrentSpeed * dt);
        else Move(CurrentSpeed * dt);
        transform.Rotate(0f, 0f, spinSpeed * dt); // 이동은 position만 쓰니 회전해도 궤적엔 영향 없음
    }

    // 범퍼 등으로 잠깐 빨라짐: multiplier배에서 duration초 동안 원래 속도로 줄어듦
    // ponytail: 분열 복제본은 안 물려받음 (Instantiate가 직렬화 안 된 값은 안 복사)
    private float _boost = 1f, _boostEnd, _boostDuration = 1f;
    public void Boost(float multiplier, float duration)
    {
        _boost = multiplier;
        _boostDuration = Mathf.Max(0.01f, duration);
        _boostEnd = Time.unscaledTime + _boostDuration;
    }
    private float CurrentSpeed => speed * Mathf.Lerp(1f, _boost, Mathf.Clamp01((_boostEnd - Time.unscaledTime) / _boostDuration));

    private void Move(float distance)
    {
        Vector2 pos = transform.localPosition;

        for (int i = 0; i < maxBouncesPerFrame && distance > 0f; i++)
        {
            if (!TryCast(pos, distance + SkinWidth, out Hit hit))
            {
                pos += dir * distance;
                break;
            }

            // 벽 직전까지 이동
            float travel = Mathf.Max(hit.distance - SkinWidth, 0f);
            pos += dir * travel;
            distance -= travel;

            // 이번에 부딪힌 적 (벽이면 null). 튕김/소멸 이벤트보다 먼저 정해야 그 조각들이 이전에 맞은 적을 건드리지 않음
            // 화면 가장자리는 콜라이더가 없어서 transform이 null (= 벽)

            // _ballContext.target = hit.transform != null ? hit.transform.GetComponent<EnemyHealth>() : null;
            //---------------------------HeartNode 때문에 추가---------------------------------
            var receiver = hit.collider != null ? hit.collider.GetComponentInParent<IBallHitReceiver>() : null;
            _ballContext.target = receiver == null && hit.transform != null ? hit.transform.GetComponent<EnemyHealth>() : null;
            //--------------------------------------------------------------------------------

            _lastHitEnemy = _ballContext.target;
            var special = _ballContext.target == null && hit.transform != null ? hit.transform.GetComponent<SpecialObject>() : null;

            // 튕기는 순간 발동하는 조각(감전 등)이 ctx.ball 위치를 읽으니, 이벤트 전에 실제 튕긴 자리로 옮겨 둠
            transform.localPosition = pos;
            _path.Add(pos);
            /*-------------------------넉백 추가----------------------------*/
            _strikeDir = dir; // 튕기기 전 진행 방향 = 적이 밀려날 방향
            /*---------------------------------------------------------*/
            Bounce(hit.normal);
            if (_ballContext.target != null)
            {
                _ballContext.enemyBounceCnt += 1;
                Fire(BallEventType.HitEnemy);
                StrikeTarget();
            }
            else if (special != null) // 종/기둥: 콤보를 더 주고 특수 오브젝트 이벤트
            {
                _ballContext.gimicBounceCnt += 1;
                _ballContext.combo += special.ComboGain;
                special.OnBallHit(_ballContext); // 콤보를 더한 뒤라 종 파동 데미지가 이번 콤보 기준
                Fire(BallEventType.HitSpecialObject);
            }
            else _ballContext.combo += 1; // 벽: 콤보 +1
            ShowCombo();
            SpawnHitEffect(hit); // 콤보를 더한 뒤라 이펙트 색이 이번 콤보 기준

            //-------------HeartNode 때문에 추가------------------
            if (receiver != null) receiver.OnBallHit(this);
            //---------------------------------------------------

            // Bounce/HitEnemy 때 발동한 SplitEffect가 분열을 요청했으면 지금 튕긴 자리에서 분열
            if (_ballContext.splitCount > 0) Split(pos, hit.normal);

            // 튕김을 다 썼으면 이번 튕김(데미지/콤보/조각 발동)까지 다 적용하고 그 자리에서 소멸 (튕김 5면 5번째에 맞고 사라짐)
            // 이번 튕김에 발동한 조각이 튕김을 늘려 줬으면 계속 감
            if (_ballContext.leftBounceCnt <= 0)
            {
                transform.localPosition = pos;
                if (!StartReturn()) Die(); // 부메랑이면 사라지지 않고 돌아감
                return;
            }
        }

        transform.localPosition = pos;
    }

    private EnemyHealth _lastHitEnemy; // 마지막으로 튕긴 적 (벽이면 null). 겹친 채로 또 맞지 않게 (TryCast)

    // 이동 방향으로 가장 가까운 "진짜" 충돌만 찾음.
    // 그냥 CircleCast를 쓰면, 튕긴 뒤 적이 계속 다가와 공과 겹쳤을 때 거리 0으로 또 맞은 걸로 잡혀서
    // 한 적을 여러 번 때림 (한 프레임에 최대 maxBouncesPerFrame번)
    private bool TryCast(Vector2 origin, float maxDistance, out Hit best)
    {
        int count = Cast(origin, dir, maxDistance, wallMask | enemyMask); // 트리거(조각 먹기 등)는 무시

        best = default;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = _hits[i];
            Vector2 hitNormal = Ground3D.ToGround(h.normal); // 세로 기둥 판정이라 벽 옆면 법선은 바닥과 평행
            Vector2 hitPoint = Ground3D.ToGround(h.point);
            var overlapped = h.distance <= 0f ? h.transform.GetComponent<EnemyHealth>() : null;
            if (overlapped != null)
            {
                // 이미 겹쳐 있는 적: 방금 튕긴 적이면 빠져나가게 둠 (그 적이 공 쪽으로 파고들어 또 맞는 것 방지)
                // 처음 겹친 적(공 쪽으로 걸어 들어온 적, 붙은 채 발사)은 맞은 걸로 침. 무시하면 그대로 뚫고 지나감
                if (overlapped == _lastHitEnemy) continue;
                if (!Outward(h.collider, origin, out hitNormal) || Vector2.Dot(dir, hitNormal) >= 0f) continue; // 이미 그 적에게서 멀어지는 중
                hitPoint = origin - hitNormal * CurrentRadius;
            }
            else if (h.distance <= 0f)
            {
                // 이미 겹친 벽 (팽창으로 공이 커져서 벽에 파묻힌 경우 등): 캐스트가 주는 normal은 이동 반대 방향이라 믿으면
                // 제자리에서 계속 거꾸로 튕기며 콤보가 한 번에 터짐 → 벽 바깥쪽을 직접 구하고, 이미 빠져나가는 중이면 무시
                if (!Outward(h.collider, origin, out hitNormal) || Vector2.Dot(dir, hitNormal) >= 0f) continue;
                hitPoint = origin - hitNormal * CurrentRadius;
            }
            else
            {
                if (hitNormal.sqrMagnitude < 1e-6f) continue; // 윗면/아랫면 (세로 기둥이라 거의 없음)
                hitNormal.Normalize();
                if (Vector2.Dot(dir, hitNormal) >= 0f) continue; // 이미 그 면에서 멀어지는 중
            }
            if (h.distance < bestDistance)
            {
                //---------------HeartNode 때문에 collider=h.collider 추가-------------------
                best = new Hit { distance = h.distance, point = hitPoint, normal = hitNormal, transform = h.transform, collider = h.collider };
                bestDistance = h.distance;
            }
        }

        // 화면 가장자리도 벽 (공이 카메라 밖으로 안 나감)
        if (TryCameraEdge(origin, out float edge, out Vector2 normal) && edge <= maxDistance && edge < bestDistance)
        {
            best = default;
            best.distance = edge;
            best.normal = normal;
            best.point = origin + dir * edge - normal * CurrentRadius;
            bestDistance = edge;
        }
        return bestDistance < float.MaxValue;
    }

    // 겹친 콜라이더에서 공 중심 쪽으로 나가는 바닥 방향 (겹친 채 잡힌 충돌은 normal이 이동 반대 방향이라 직접 계산)
    private static bool Outward(Collider c, Vector2 origin, out Vector2 normal)
    {
        Vector3 at = Ground3D.ToWorld(origin, Ground3D.Height);
        bool closestOk = !(c is MeshCollider mc && !mc.convex); // 오목한 메시 콜라이더는 ClosestPoint를 못 씀
        Vector2 away = origin - Ground3D.ToGround(closestOk ? c.ClosestPoint(at) : c.bounds.ClosestPoint(at));
        if (away.sqrMagnitude < 1e-6f) away = origin - Ground3D.ToGround(c.bounds.center); // 공 중심이 안에 들어가 있으면
        normal = away.sqrMagnitude < 1e-6f ? Vector2.zero : away.normalized;
        return normal != Vector2.zero;
    }

    // 이동 방향으로 공이 화면 가장자리에 닿을 때까지 거리. 이미 밖이면 0 (카메라가 움직여 공이 밖에 남아도 바로 안으로 튕김)
    // 화면 가장자리 = 화면에 보이는 바닥 범위 (기울인 원근 카메라면 사다리꼴 안쪽 직사각형)
    private bool TryCameraEdge(Vector2 origin, out float distance, out Vector2 normal)
    {
        distance = float.MaxValue;
        normal = Vector2.zero;
        Camera cam = Camera.main;
        if (cam == null) return false;

        Rect view = Ground3D.ViewRect(cam);
        Vector2 center = view.center;
        Vector2 half = Vector2.Max(Vector2.zero, view.size * 0.5f - Vector2.one * CurrentRadius);
        for (int axis = 0; axis < 2; axis++)
        {
            if (dir[axis] == 0f) continue;
            float side = Mathf.Sign(dir[axis]); // 가는 쪽 가장자리만
            float t = (center[axis] + side * half[axis] - origin[axis]) / dir[axis];
            if (t >= distance) continue;
            distance = t;
            normal = Vector2.zero;
            normal[axis] = -side;
        }
        distance = Mathf.Max(0f, distance);
        return normal != Vector2.zero;
    }

    [Header("튕김 보정 (반사 방향 근처의 적 쪽으로 살짝 꺾음)")]
    [Tooltip("적이 1마리 남았을 때: 반사 방향에서 이 각도 안에 적이 있으면 그 적 쪽으로 꺾음")]
    [SerializeField] private float assistAngleSingle = 35f;
    [Tooltip("적이 5마리 이상일 때의 보정 각도. 적이 많으면 원래 반사각 위주")]
    [SerializeField] private float assistAngleCrowd = 8f;
    [Tooltip("꺾는 비율 (1이면 적 정중앙으로, 0.5면 그 절반만)")]
    [SerializeField, Range(0f, 1f)] private float assistStrength = 0.85f;
    [Tooltip("이 거리(월드 단위)보다 먼 적은 보정하지 않음")]
    [SerializeField] private float assistRange = 18f;

    private void Bounce(Vector2 wallNormal)
    {

        // 입사각 = 반사각, 그다음 근처 적 쪽으로 살짝 보정
        dir = Vector2.Reflect(dir, wallNormal).normalized;
        dir = AssistAim(transform.localPosition, dir, wallNormal);
        _ballContext.curBounceCnt += 1; // 튕긴 횟수 ("N번째 튕김마다" 조건용). 콤보와는 따로 셈
        _ballContext.leftBounceCnt -= 1;
        Fire(BallEventType.Bounce);
    }

    // 반사 방향에서 cone 안에 있는 가장 가까운 각도의 적 쪽으로 꺾음. 적이 적을수록 cone이 넓음 (1마리 남으면 잡기 쉽게)
    // 방금 맞힌 적은 빼고(같은 적에 바로 다시 박히지 않게), 꺾은 방향이 벽 쪽이면 원래 반사각
    // ponytail: 튕길 때마다 적을 전부 훑음. 적이 수백 마리면 방(RoomController)의 적 목록을 쓰게 바꾸면 됨
    private Vector2 AssistAim(Vector2 pos, Vector2 reflected, Vector2 wallNormal)
    {
        int alive = 0;
        float bestAngle = float.MaxValue;
        Vector2 bestDir = reflected;
        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>()) // 꺼진 방의 적은 비활성이라 안 잡힘
        {
            if (e.IsDead || e.Invulnerable) continue;
            alive++;
            if (e == _ballContext.target) continue;
            Vector2 to = Ground3D.ToGround(e.transform.position) - pos;
            float d = to.magnitude;
            if (d < 0.01f || d > assistRange) continue;
            float angle = Vector2.Angle(reflected, to);
            if (angle < bestAngle) { bestAngle = angle; bestDir = to / d; }
        }
        if (alive == 0 || bestAngle == float.MaxValue) return reflected;

        float cone = Mathf.Lerp(assistAngleSingle, assistAngleCrowd, Mathf.InverseLerp(1f, 5f, alive));
        if (bestAngle > cone) return reflected;
        Vector2 aimed = Vector3.RotateTowards(reflected, bestDir, bestAngle * assistStrength * Mathf.Deg2Rad, 0f);
        return Vector2.Dot(aimed, wallNormal) < 0.15f ? reflected : aimed.normalized;
    }

    // 맞기 전 콤보로 때리고(최소 1) 콤보 +2. 이 타격으로 죽으면 콤보 +3 + 처치 이벤트
    private void StrikeTarget()
    {
        var enemy = _ballContext.target;

        // 탱커(ComboArmor): 콤보가 높으면 막음. 피해 없이 벽처럼 튕김
        var armor = enemy.GetComponent<ComboArmor>();
        if (armor != null && armor.Blocks(_ballContext.combo))
        {
            armor.OnBlocked(_ballContext.combo);
            _ballContext.combo += armor.ComboGainOnBlock;
            return;
        }

        bool wasAlive = !enemy.IsDead;
        enemy.TakeDamage(_ballContext.Damage);
        /*-------------------------넉백 추가-------------------------*/
        if (wasAlive && !enemy.IsDead) enemy.Knockback(Ground3D.ToWorld(_strikeDir, 0f), knockbackDistance);
        /*---------------------------------------------------------*/
        _ballContext.combo += wasAlive ? 2 : 1; // 죽는 중인 적(시체)은 벽처럼 +1
        if (!wasAlive || !enemy.IsDead) return;
        _ballContext.combo += 3;
        Fire(BallEventType.KillEnemy);
    }

    // ───────────────────────── 키 입력 발동 ─────────────────────────

    private readonly System.Collections.Generic.List<KeyCode> _firedKeys = new();

    // 이 공이 가진 조각 중 "공에서 발동"(CastOrigin.Balls) 키 조건이 있으면, 그 키를 누른 프레임에 KeyPressed 이벤트
    // 플레이어 시전(CastOrigin.Player)은 InventoryManager가 처리
    private void CheckKeyCasts()
    {
        if (T_DebugConsole.IsOpen || SettingUI.IsOpen || _ballContext == null) return; // anyKeyDown은 Shift 같은 보조키만 누르면 안 켜질 수 있어서 안 씀
        _firedKeys.Clear();
        foreach (var f in _fragments)
        {
            if (f == null || f.conditions == null) continue;
            foreach (var c in f.conditions)
            {
                if (c is not KeyBindingCondition k || k.origin != CastOrigin.Balls) continue;
                if (!Input.GetKeyDown(k.key) || _firedKeys.Contains(k.key)) continue;
                _firedKeys.Add(k.key); // 같은 키를 쓰는 조각이 여럿이어도 이벤트는 한 번 (Fire가 조각을 전부 확인함)
                _ballContext.pressedKey = k.key;
                _ballContext.castOrigin = CastOrigin.Balls;
                Fire(BallEventType.KeyPressed);
                _ballContext.pressedKey = KeyCode.None;
            }
        }
    }

    // ───────────────────────── 분열 ─────────────────────────

    [Tooltip("분열된 공이 벽과 최소 이 각도(도)는 떨어져서 날아감. 벽 쪽으로 파고들지 않게")]
    [SerializeField] private float splitMinWallAngle = 10f;
    [Tooltip("분열로 생긴 공의 데미지 = 부모 공 데미지 × 이 값 (또 분열하면 또 곱함). 콤보는 모든 공이 같이 올림")]
    [SerializeField, Range(0f, 1f)] private float splitDamageScale = 0.5f;
    [Tooltip("분열로 생긴 공은 메인 공과 구분되게 보이는 크기와 투명도에 이 값을 곱함 (판정은 그대로)")]
    [SerializeField] private float splitLookScale = 0.75f;
    [SerializeField, Range(0f, 1f)] private float splitAlpha = 0.55f;
    [SerializeField, HideInInspector] private float splitLook = 1f; // 분열로 작아진 배율 (보이는 크기만). 복제본도 물려받게 직렬화

    // 반사 방향(dir)을 가운데 두고 부채꼴로 분열. 원래 공은 가운데 방향, 나머지는 복제해서 발사
    private void Split(Vector2 pos, Vector2 normal)
    {
        int count = _ballContext.splitCount;
        _ballContext.splitCount = 0;
        _ballContext.splitGeneration += 1; // 복제본도 같은 세대를 물려받음
        Fire(BallEventType.BallSplit);

        Vector2[] dirs = SplitDirections(dir, normal, count, _ballContext.splitSpread, splitMinWallAngle);
        int keep = dirs.Length / 2; // 홀수면 정확히 가운데(= 원래 반사 방향)
        for (int i = 0; i < dirs.Length; i++)
        {
            if (i == keep) continue;
            Ball clone = Instantiate(this, transform.parent); // 같은 바닥 평면 아래
            clone.transform.localPosition = pos;
            clone._lastHitEnemy = _lastHitEnemy; // 적을 맞히고 분열하면 복제본이 그 적과 겹친 채 태어나서 같은 적을 또 때리지 않게
            var ctx = _ballContext.CloneForSplit(clone);
            ctx.damageScale *= splitDamageScale;
            clone.InitSplit(ctx, dirs[i], _fragments, speed, _path);
            clone.LookSplit();
        }
        dir = dirs[keep];
    }

    // 분열 공: 메인 공보다 작고 흐리게. 부모 모습에 곱하니 분열을 거듭할수록 더 작고 흐려짐 (꺼진 조각(BallPiece)은 그대로)
    private void LookSplit()
    {
        splitLook *= splitLookScale;
        foreach (var r in GetComponentsInChildren<SpriteRenderer>())
        {
            Color c = r.color;
            c.a *= splitAlpha;
            r.color = c;
        }
    }

    // 분열/추가 발사로 생긴 공: 발사(Launch) 이벤트 없이 상태만 넘겨받음. path는 부메랑이 되짚을 길 (복사해서 따로 씀)
    private void InitSplit(BallContext ctx, Vector2 newDir, FragmentData[] fragments, float launchSpeed, List<Vector2> path)
    {
        _ballContext = ctx;
        dir = newDir.normalized;
        _fragments = fragments;
        speed = launchSpeed;
        _path = new List<Vector2>(path);
    }

    // ───────────────────────── 추가 발사 / 부메랑 / 크기 ─────────────────────────

    private List<Vector2> _path = new(); // 발사한 자리 + 튕긴 자리들 (부메랑이 거꾸로 되짚음)
    private int _returnIndex = -1;       // 0 이상이면 돌아오는 중: 다음에 갈 _path 칸
    private readonly HashSet<EnemyHealth> _returnHits = new(); // 돌아오는 길에 이미 때린 적

    private float SizeMultiplier => 1f + (_ballContext?.sizeBonus ?? 0f);
    private float CurrentRadius => radius * SizeMultiplier; // GrowEffect로 커지면 판정도 같이

    // 발사 때 ExtraShotEffect가 요청한 공을 분열 공으로 날림 (1개여도 분열 판정). 같은 각도가 여러 개면 그 방향을 가운데로 부채꼴
    // 메인 공은 세대가 그대로라 첫 튕김의 분열 조각이 계속 발동함
    private void FireExtraShots()
    {
        if (_ballContext.extraShotAngles.Count == 0) return;
        Fire(BallEventType.BallSplit); // 복제 전에 불러야 분열 탄성의 튕김 +1을 추가 공도 물려받음

        foreach (var group in _ballContext.extraShotAngles.GroupBy(a => a))
        {
            Vector2 center = Rotate(dir, group.Key);
            foreach (Vector2 d in SplitDirections(center, center, group.Count(), _ballContext.splitSpread, splitMinWallAngle))
            {
                Ball clone = Instantiate(this, transform.parent); // 같은 바닥 평면, 같은 자리
                var ctx = _ballContext.CloneForSplit(clone);
                ctx.damageScale *= splitDamageScale;
                ctx.splitGeneration += 1;
                clone.InitSplit(ctx, d, _fragments, speed, _path);
                clone.LookSplit();
            }
        }
        _ballContext.extraShotAngles.Clear();
    }

    // 튕김을 다 쓴 자리에서 부메랑 시작. 한 번만 (돌아온 뒤엔 사라짐)
    private bool StartReturn()
    {
        if (!_ballContext.boomerang || _path.Count == 0) return false;
        _ballContext.boomerang = false;
        _returnIndex = _path.Count - 2; // 지금 자리(마지막 튕긴 자리)는 이미 _path 끝에 있음 → 바로 전 튕긴 자리부터
        _returnHits.Clear();
        return true;
    }

    // 지나온 길을 거꾸로 따라감. 벽은 무시(이미 지나온 길), 길 위의 적은 관통하며 한 번씩 때림. 발사한 자리에 오면 사라짐
    private void ReturnMove(float distance)
    {
        Vector2 pos = transform.localPosition;
        while (distance > 0f && _returnIndex >= 0)
        {
            Vector2 to = _path[_returnIndex] - pos;
            float len = to.magnitude;
            float step = Mathf.Min(distance, len);
            if (len > 0f)
            {
                dir = to / len;
                HitEnemiesAlong(pos, step);
                pos += dir * step;
            }
            distance -= step;
            if (step >= len) _returnIndex--; // 그 자리 도착 → 다음 자리
        }
        transform.localPosition = pos;
        if (_returnIndex < 0) Die();
    }

    private void HitEnemiesAlong(Vector2 from, float distance)
    {
        int count = Cast(from, dir, distance, enemyMask);
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = _hits[i];
            var enemy = h.transform.GetComponent<EnemyHealth>();
            if (enemy == null || !_returnHits.Add(enemy)) continue;
            _ballContext.target = enemy;
            /*----------------------넉백 추가---------------------------*/
            _strikeDir = dir;
            /*---------------------------------------------------------*/
            Fire(BallEventType.HitEnemy);
            StrikeTarget(); // 돌아오는 길의 타격도 콤보 +2, 처치 +3
            ShowCombo();
            Vector2 n = Ground3D.ToGround(h.normal);
            SpawnHitEffect(new Hit
            {
                point = h.distance > 0f ? Ground3D.ToGround(h.point) : from, // 겹친 채 잡히면 point가 (0,0,0)
                normal = n.sqrMagnitude > 1e-6f ? n.normalized : -dir,
            });
        }
    }

    // reflected를 가운데로 count개를 spread도 간격으로 부채꼴. 벽(normal)과 minWallAngle도 이상 떨어지게
    public static Vector2[] SplitDirections(Vector2 reflected, Vector2 normal, int count, float spread, float minWallAngle)
    {
        var dirs = new Vector2[count];
        float minDot = Mathf.Sin(minWallAngle * Mathf.Deg2Rad); // 법선과의 내적이 이보다 작으면 벽에 너무 붙음
        for (int i = 0; i < count; i++)
        {
            Vector2 d = Rotate(reflected, (i - (count - 1) * 0.5f) * spread);
            if (Vector2.Dot(d, normal) < minDot) // 벽 쪽으로 파고들면 벽 바로 위 각도로 눌러 줌
            {
                Vector2 tangent = (d - Vector2.Dot(d, normal) * normal).normalized; // 벽을 따라가는 방향
                d = tangent * Mathf.Cos(minWallAngle * Mathf.Deg2Rad) + normal * minDot;
            }
            dirs[i] = d.normalized;
        }
        return dirs;
    }

    private static Vector2 Rotate(Vector2 v, float deg)
    {
        float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private void Die()
    {
        Fire(BallEventType.BallDestroyed);
        Shatter();
        Destroy(gameObject);
    }

    // 공 모양이 조각 단위로 분리돼 통째로 흩어짐 (바닥에 남았다가 다음 차징 때 ChargeAssembly가 주워 감)
    // 조각을 안 붙인 기본 공은 남길 조각이 없어서 반짝이고 사라짐
    private void Shatter()
    {
        Vector2 center = transform.localPosition;
        var pieces = GetComponentsInChildren<BallPiece>(true);
        if (pieces.Length == 0)
        {
            HitEffect.Spawn(center, -dir, Color.white, null, null, strong: false);
            return;
        }
        foreach (var piece in pieces)
        {
            Vector2 away = (Vector2)transform.parent.InverseTransformPoint(piece.transform.position) - center; // 바닥 좌표로
            away = away.sqrMagnitude > 1e-6f ? away.normalized : UnityEngine.Random.insideUnitCircle.normalized; // 조각 하나뿐이면 아무 쪽으로
            piece.Release(away * UnityEngine.Random.Range(3f, 5f) + dir * 2f, UnityEngine.Random.Range(-360f, 360f)); // 가던 방향으로 조금 더
        }
    }

}