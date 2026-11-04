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
      Move(speed * Time.deltaTime);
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
         Bounce(hit.normal);
         
         _ballContext.target = hit.transform.GetComponent<EnemyHealth>(); // 적이 아니면 null
         if (_ballContext.target != null)
         {
            _ballContext.enemyBounceCnt += 1;
            Fire(BallEventType.HitEnemy);
            _ballContext.target.TakeDamage(_ballContext.damage);
         }

       

      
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
      // 입사각 = 반사각
      dir = Vector2.Reflect(dir, wallNormal).normalized;
      _ballContext.curBounceCnt += 1;
      _ballContext.leftBounceCnt -= 1;
      Fire(BallEventType.Bounce);
   }

   private void Die()
   {
      Fire(BallEventType.BallDestroyed);
      Destroy(gameObject);
   }

}
