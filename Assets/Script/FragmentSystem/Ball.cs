using System;
using System.Collections.Generic;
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

   private Vector2 dir;
   private FragmentData[] _fragments = Array.Empty<FragmentData>(); // 발사 시점에 격자판에 설치된 조각

   private readonly RaycastHit2D[] _hits = new RaycastHit2D[8]; // CircleCast 결과 (매 프레임 new 안 하려고 재사용)

   private void Awake()
   {
      // 공 자신의 레이어가 판정 마스크에 있으면 CircleCast가 자기 콜라이더에 맞아서 매 프레임 튕기다 바로 사라짐
      if (((wallMask | enemyMask) & (1 << gameObject.layer)) != 0)
         Debug.LogWarning($"[Ball] 공 레이어({LayerMask.LayerToName(gameObject.layer)})가 Wall/Enemy Mask에 들어 있음. 공을 Projectile 레이어로 옮기세요.", this);

      CreateHalo();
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
         HitEffect.Spawn(ball.transform.position, Vector2.up, Color.white, null, null, strong: false);
         Destroy(ball.gameObject);
      }
   }

   // ───────────────────────── 콤보 연출 ─────────────────────────

   [Header("콤보 연출")]
   [Tooltip("튕길 때마다 공이 이만큼 커짐 (보이는 크기만, 충돌 판정은 그대로)")]
   [SerializeField] private float growPerBounce = 0.06f;
   [SerializeField] private float maxGrow = 1.6f;
   [Tooltip("튕길 때마다 튕김 소리 음이 이만큼 올라감")]
   [SerializeField] private float pitchPerBounce = 0.06f;
   [SerializeField] private float maxPitch = 2f;
   [Tooltip("부딪힐 때 카메라 흔들림 (0~1)")]
   [SerializeField] private float wallHitShake = 0.05f;
   [SerializeField] private float enemyHitShake = 0.25f;

   // 분열 복제본이 이미 커진 크기에서 또 커지지 않게 원래 크기를 기억 (직렬화돼야 Instantiate가 값을 복사함)
   [SerializeField, HideInInspector] private Vector3 baseScale;
   [SerializeField, HideInInspector] private float visualGrow = 1f; // 콤보로 커진 배율 (보이는 크기만). 복제본도 물려받게 직렬화

   // 튕길 때: 화면 위 COMBO 갱신 + 공 커짐 + 소리 음 올림
   private void ShowCombo()
   {
      int combo = _ballContext.combo;
      BestCombo = Mathf.Max(BestCombo, combo);
      ComboDisplay.Report(this, combo);
      visualGrow = Mathf.Min(1f + combo * growPerBounce, maxGrow);
      AudioManager.Inst.PlaySFX("Bounce", Mathf.Min(1f + (combo - 1) * pitchPerBounce, maxPitch)); // 첫 튕김은 원래 음
   }

   // 부딪힌 자리에 빛 + 불꽃. 콤보 색, 적이면 더 크게
   private void SpawnHitEffect(RaycastHit2D hit)
   {
      Sprite flash = TryGetComponent(out SpriteRenderer body) ? body.sprite : null;
      bool enemy = _ballContext.target != null; // Move에서 이번에 맞은 적으로 정해 둠
      HitEffect.Spawn(hit.point, hit.normal, ComboDisplay.ColorFor(_ballContext.curBounceCnt), flash, haloMaterial, enemy);
      CameraFollowing.Shake(enemy ? enemyHitShake : wallHitShake);
   }

   private void LateUpdate()
   {
      transform.localScale = baseScale * (visualGrow * SizeMultiplier); // 콤보(보이기만) × 크기 능력(판정 포함)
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

   private void CreateHalo()
   {
      if (transform.Find("GlowHalo") != null) return; // 분열 복제본은 이미 후광을 갖고 있음
      if (TryGetComponent(out SpriteRenderer body)) AddHalo(body);
   }

   // 같은 스프라이트를 크게 뒤에 깔아서 빛이 퍼지는 것처럼 보이게
   private void AddHalo(SpriteRenderer body)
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

      float reach = 0f; // 중심에서 가장 먼 칸 모서리까지 (칸 단위)
      var cellPrefab = InventoryManager.Inst.CellPrefab;
      foreach (var (c, data) in shape)
      {
         Vector2 offset = new(c.x - center.x, -(c.y - center.y)); // 격자판 y는 아래로 증가
         var cell = Instantiate(cellPrefab, root);
         cell.transform.localPosition = offset;
         cell.transform.localScale = Vector3.one;
         cell.color = data.color;
         cell.sortingLayerID = body.sortingLayerID;
         cell.sortingOrder = body.sortingOrder;
         AddHalo(cell);
         reach = Mathf.Max(reach, offset.magnitude + 0.7071f); // 칸 반 대각선
      }
      radius = reach * shapeCellSize;
   }

   // launchSpeed를 주면 프리팹의 speed 대신 사용 (PlayerShooter 차징 속도)
   // shape: 격자판에 붙인 칸 → 공 모양 (InventoryManager.PlacedCells)
   public void Init(BallContext ctx,Vector2 dir, FragmentData[] fragments = null, float launchSpeed = -1f,
      IReadOnlyDictionary<Vector2Int, FragmentData> shape = null)
   {
      BuildShape(shape);
      _ballContext = ctx;
      this.dir = dir.normalized;
      if (fragments != null) _fragments = fragments;
      if (launchSpeed > 0f) speed = launchSpeed;
      ApplyShapeWeight(shape); // Launch 조각(튕김 증가 등)보다 먼저 깎아야 그 효과가 안 사라짐
      _path.Add(transform.position); // 부메랑이 돌아올 마지막 자리 = 발사한 자리
      Fire(BallEventType.Launch);
      FireExtraShots();
   }

   [Header("모양 무게")]
   [Tooltip("이 칸 수까지는 페널티 없음 (십자가 하나 = 5칸)")]
   [SerializeField] private int freeShapeCells = 5;
   [Tooltip("가로, 세로가 각각 이 칸 수까지는 페널티 없음 (십자가 하나 = 3x3)")]
   [SerializeField] private int freeShapeLength = 3;
   [Tooltip("가로나 세로가 넘은 1칸이 넘은 칸 몇 개만큼 무거운지 (가로, 세로 따로 셈. 0이면 길이 페널티 없음)")]
   [SerializeField, Min(0f)] private float extraCellsPerLength = 2f;
   [Tooltip("넘은 칸 1개당 공 속도가 줄어드는 비율")]
   [SerializeField] private float slowPerExtraCell = 0.03f;
   [SerializeField, Range(0.1f, 1f)] private float minShapeSpeed = 0.4f;
   [Tooltip("넘은 칸이 이만큼 쌓일 때마다 튕김 횟수 -1 (0이면 안 줄어듦)")]
   [SerializeField] private int extraCellsPerLostBounce = 5;
   [SerializeField] private int minBounces = 1;

   // 모양이 클수록(판정이 넓어 맞히기 쉬울수록) 느리고 덜 튕김. 분열 복제본은 깎인 값을 그대로 물려받음
   private void ApplyShapeWeight(IReadOnlyDictionary<Vector2Int, FragmentData> shape)
   {
      if (shape == null) return;
      speed *= ShapeSpeedMultiplier(shape.Keys);
      _ballContext.leftBounceCnt = ShapeBounces(shape.Keys, _ballContext.leftBounceCnt);
   }

   // 넘은 칸 = 칸 수가 freeShapeCells를 넘은 만큼 + 가로/세로가 freeShapeLength를 넘은 칸마다 extraCellsPerLength개
   // 판정 원은 모양의 가장 먼 칸까지 덮어서, 칸 수보다 길이가 판정 크기를 정함
   private float ExtraCells(IEnumerable<Vector2Int> cells)
   {
      int count = 0;
      Vector2Int min = default, max = default;
      foreach (var c in cells)
      {
         min = count == 0 ? c : Vector2Int.Min(min, c);
         max = count == 0 ? c : Vector2Int.Max(max, c);
         count++;
      }
      if (count == 0) return 0f;
      Vector2Int size = max - min + Vector2Int.one;
      int extraLength = Mathf.Max(0, size.x - freeShapeLength) + Mathf.Max(0, size.y - freeShapeLength);
      return Mathf.Max(0, count - freeShapeCells) + extraLength * extraCellsPerLength;
   }

   // 인벤토리 미리보기도 이걸 씀 (프리팹에서 호출해도 됨)
   public float ShapeSpeedMultiplier(IEnumerable<Vector2Int> cells) =>
      Mathf.Clamp(1f - ExtraCells(cells) * slowPerExtraCell, minShapeSpeed, 1f);
   public int ShapeBounces(IEnumerable<Vector2Int> cells, int bounces)
   {
      float extra = ExtraCells(cells);
      return extra <= 0f || extraCellsPerLostBounce <= 0 ? bounces
         : Mathf.Max(minBounces, bounces - Mathf.FloorToInt(extra / extraCellsPerLostBounce));
   }

   // 조각마다 trigger/condition 확인 후 능력 발동
   private void Fire(BallEventType evt)
   {
      foreach (var f in _fragments)
         if (f.TryActivate(evt, _ballContext))
            Debug.Log($"[Fragment] {f.displayName} 발동 ({evt}) → combo {_ballContext.combo}");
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
      Vector2 pos = transform.position;

      for (int i = 0; i < maxBouncesPerFrame && distance > 0f; i++)
      {
         if (!TryCast(pos, distance + SkinWidth, out RaycastHit2D hit))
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
         _ballContext.target = hit.transform != null ? hit.transform.GetComponent<EnemyHealth>() : null;
         var special = _ballContext.target == null && hit.transform != null ? hit.transform.GetComponent<SpecialObject>() : null;

         // 남은 튕김 횟수가 없으면 벽에 닿은 위치에서 소멸
         if (_ballContext.leftBounceCnt <= 0)
         {
            transform.position = pos;
            SpawnHitEffect(hit);
            if (!StartReturn(pos)) Die(); // 부메랑이면 사라지지 않고 돌아감
            return;
         }
         // 튕기는 순간 발동하는 조각(감전 등)이 ctx.ball 위치를 읽으니, 이벤트 전에 실제 튕긴 자리로 옮겨 둠
         transform.position = pos;
         _path.Add(pos);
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

         // Bounce/HitEnemy 때 발동한 SplitEffect가 분열을 요청했으면 지금 튕긴 자리에서 분열
         if (_ballContext.splitCount > 0) Split(pos, hit.normal);
      }

      transform.position = pos;
   }

   // 이동 방향으로 가장 가까운 "진짜" 충돌만 찾음.
   // 그냥 CircleCast를 쓰면, 튕긴 뒤 적이 계속 다가와 공과 겹쳤을 때 거리 0으로 또 맞은 걸로 잡혀서
   // 한 적을 여러 번 때림 (한 프레임에 최대 maxBouncesPerFrame번)
   private bool TryCast(Vector2 origin, float maxDistance, out RaycastHit2D best)
   {
      var filter = new ContactFilter2D { useLayerMask = true, layerMask = wallMask | enemyMask, useTriggers = false }; // 조각 먹기 트리거 등은 무시
      int count = Physics2D.CircleCast(origin, CurrentRadius, dir, filter, _hits, maxDistance);

      best = default;
      float bestDistance = float.MaxValue;
      for (int i = 0; i < count; i++)
      {
         RaycastHit2D h = _hits[i];
         if (Vector2.Dot(dir, h.normal) >= 0f) continue; // 이미 그 면에서 멀어지는 중
         // 이미 겹쳐 있는 적은 무시하고 빠져나가게 둠 (방금 맞힌 적이 공 쪽으로 파고든 경우)
         // 벽은 겹쳐도 튕겨야 벽을 뚫고 나가지 않아서 적만
         if (h.distance <= 0f && h.transform.GetComponent<EnemyHealth>() != null) continue;
         if (h.distance < bestDistance)
         {
            best = h;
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

   // 이동 방향으로 공이 화면 가장자리에 닿을 때까지 거리. 이미 밖이면 0 (카메라가 움직여 공이 밖에 남아도 바로 안으로 튕김)
   // ponytail: orthographic 카메라만. 원근 카메라면 화면 벽 없음
   private bool TryCameraEdge(Vector2 origin, out float distance, out Vector2 normal)
   {
      distance = float.MaxValue;
      normal = Vector2.zero;
      Camera cam = Camera.main;
      if (cam == null || !cam.orthographic) return false;

      Vector2 center = cam.transform.position;
      Vector2 half = Vector2.Max(Vector2.zero, new Vector2(cam.orthographicSize * cam.aspect, cam.orthographicSize) - Vector2.one * CurrentRadius);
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

   private void Bounce(Vector2 wallNormal)
   {
      
      // 입사각 = 반사각
      dir = Vector2.Reflect(dir, wallNormal).normalized;
      _ballContext.curBounceCnt += 1; // 튕긴 횟수 ("N번째 튕김마다" 조건용). 콤보와는 따로 셈
      _ballContext.leftBounceCnt -= 1;
      Fire(BallEventType.Bounce);
   }

   // 맞기 전 콤보로 때리고(최소 1) 콤보 +2. 이 타격으로 죽으면 콤보 +3 + 처치 이벤트
   private void StrikeTarget()
   {
      var enemy = _ballContext.target;
      bool wasAlive = !enemy.IsDead;
      enemy.TakeDamage(_ballContext.Damage);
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
      if (T_DebugConsole.IsOpen || _ballContext == null) return; // anyKeyDown은 Shift 같은 보조키만 누르면 안 켜질 수 있어서 안 씀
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
         Ball clone = Instantiate(this, pos, Quaternion.identity);
         clone.InitSplit(_ballContext.CloneForSplit(clone), dirs[i], _fragments, speed, _path);
      }
      dir = dirs[keep];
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

   // 발사 때 ExtraShotEffect가 요청한 각도로 공을 하나씩 더 날림 (데미지/튕김/조각은 분열처럼 물려받음)
   private void FireExtraShots()
   {
      foreach (float angle in _ballContext.extraShotAngles)
      {
         Ball clone = Instantiate(this, transform.position, Quaternion.identity);
         clone.InitSplit(_ballContext.CloneForSplit(clone), Rotate(dir, angle), _fragments, speed, _path);
      }
      _ballContext.extraShotAngles.Clear();
   }

   // 튕김을 다 쓴 자리에서 부메랑 시작. 한 번만 (돌아온 뒤엔 사라짐)
   private bool StartReturn(Vector2 pos)
   {
      if (!_ballContext.boomerang || _path.Count == 0) return false;
      _ballContext.boomerang = false;
      _path.Add(pos);
      _returnIndex = _path.Count - 2; // 지금 자리 바로 전 튕긴 자리부터
      _returnHits.Clear();
      return true;
   }

   // 지나온 길을 거꾸로 따라감. 벽은 무시(이미 지나온 길), 길 위의 적은 관통하며 한 번씩 때림. 발사한 자리에 오면 사라짐
   private void ReturnMove(float distance)
   {
      Vector2 pos = transform.position;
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
      transform.position = pos;
      if (_returnIndex < 0) Die();
   }

   private void HitEnemiesAlong(Vector2 from, float distance)
   {
      var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyMask, useTriggers = false };
      int count = Physics2D.CircleCast(from, CurrentRadius, dir, filter, _hits, distance);
      for (int i = 0; i < count; i++)
      {
         var enemy = _hits[i].transform.GetComponent<EnemyHealth>();
         if (enemy == null || !_returnHits.Add(enemy)) continue;
         _ballContext.target = enemy;
         Fire(BallEventType.HitEnemy);
         StrikeTarget(); // 돌아오는 길의 타격도 콤보 +2, 처치 +3
         ShowCombo();
         SpawnHitEffect(_hits[i]);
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
      Destroy(gameObject);
   }

}
