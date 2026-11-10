using System;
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
   }

   // ───────────────────────── 연출 (회전, 빛) ─────────────────────────

   [Header("연출")]
   [Tooltip("초당 회전 각도. 이미지만 돌고 충돌 판정(원)은 그대로")]
   [SerializeField] private float spinSpeed = 540f;
   [Tooltip("공 뒤에 깔리는 후광 머티리얼 (Fortuna/SpriteGlow, Halo Only). 비우면 후광 없음")]
   [SerializeField] private Material haloMaterial;
   [SerializeField] private float haloScale = 1.6f; // 공 이미지보다 몇 배 크게

   // 같은 스프라이트를 크게 뒤에 깔아서 빛이 퍼지는 것처럼 보이게
   private void CreateHalo()
   {
      if (haloMaterial == null || transform.Find("GlowHalo") != null) return; // 분열 복제본은 이미 후광을 갖고 있음
      if (!TryGetComponent(out SpriteRenderer body)) return;

      var halo = new GameObject("GlowHalo").AddComponent<SpriteRenderer>();
      halo.sprite = body.sprite;
      halo.sharedMaterial = haloMaterial;
      halo.sortingLayerID = body.sortingLayerID;
      halo.sortingOrder = body.sortingOrder - 1; // 공 본체 뒤
      halo.transform.SetParent(transform, false);
      halo.transform.localScale = Vector3.one * haloScale;
   }

   // launchSpeed를 주면 프리팹의 speed 대신 사용 (PlayerShooter 차징 속도)
   public void Init(BallContext ctx,Vector2 dir, FragmentData[] fragments = null, float launchSpeed = -1f)
   {
      _ballContext = ctx;
      this.dir = dir.normalized;
      if (fragments != null) _fragments = fragments;
      if (launchSpeed > 0f) speed = launchSpeed;
      Fire(BallEventType.Launch);
   }

   // 조각마다 trigger/condition 확인 후 능력 발동
   private void Fire(BallEventType evt)
   {
      foreach (var f in _fragments)
         if (f.TryActivate(evt, _ballContext))
            Debug.Log($"[Fragment] {f.displayName} 발동 ({evt}) → damage {_ballContext.damage}");
   }

   private void Update()
   {
      CheckKeyCasts();
      Move(speed * Time.deltaTime);
      transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime); // 이동은 position만 쓰니 회전해도 궤적엔 영향 없음
   }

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
         
         // 남은 튕김 횟수가 없으면 벽에 닿은 위치에서 소멸
         if (_ballContext.leftBounceCnt <= 0)
         {
            transform.position = pos;
            Die();
            return;
         }
         // 튕기는 순간 발동하는 조각(감전 등)이 ctx.ball 위치를 읽으니, 이벤트 전에 실제 튕긴 자리로 옮겨 둠
         transform.position = pos;
         Bounce(hit.normal);
         
         _ballContext.target = hit.transform.GetComponent<EnemyHealth>(); // 적이 아니면 null
         if (_ballContext.target != null)
         {
            _ballContext.enemyBounceCnt += 1;
            Fire(BallEventType.HitEnemy);
            _ballContext.target.TakeDamage(_ballContext.damage);
         }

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
      int count = Physics2D.CircleCast(origin, radius, dir, filter, _hits, maxDistance);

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
      return best.collider != null;
   }

   private void Bounce(Vector2 wallNormal)
   {
      
      AudioManager.Inst.PlaySFX("Bounce");
      // 입사각 = 반사각
      dir = Vector2.Reflect(dir, wallNormal).normalized;
      _ballContext.curBounceCnt += 1;
      _ballContext.leftBounceCnt -= 1;
      Fire(BallEventType.Bounce);
   }

   // ───────────────────────── 키 입력 발동 ─────────────────────────

   private readonly System.Collections.Generic.List<KeyCode> _firedKeys = new();

   // 이 공이 가진 조각 중 "공에서 발동"(CastOrigin.Balls) 키 조건이 있으면, 그 키를 누른 프레임에 KeyPressed 이벤트
   // 플레이어 시전(CastOrigin.Player)은 InventoryManager가 처리
   private void CheckKeyCasts()
   {
      if (!Input.anyKeyDown || T_DebugConsole.IsOpen || _ballContext == null) return;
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
         clone.InitSplit(_ballContext.CloneForSplit(clone), dirs[i], _fragments, speed);
      }
      dir = dirs[keep];
   }

   // 분열로 생긴 공: 발사(Launch) 이벤트 없이 상태만 넘겨받음
   private void InitSplit(BallContext ctx, Vector2 newDir, FragmentData[] fragments, float launchSpeed)
   {
      _ballContext = ctx;
      dir = newDir.normalized;
      _fragments = fragments;
      speed = launchSpeed;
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
