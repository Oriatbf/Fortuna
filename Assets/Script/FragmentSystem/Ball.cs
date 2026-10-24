using System;
using UnityEngine;

public class Ball : MonoBehaviour
{
   [SerializeField] private float speed;
   [SerializeField] private float radius; //공의 반지름
   [SerializeField] private LayerMask wallMask;
   [SerializeField] private int maxBouncesPerFrame = 4;

   public float Radius => radius;
   public LayerMask WallMask => wallMask;

   public const float SkinWidth = 0.01f; //벽에 딱 안 붙게 함
   
   private BallContext _ballContext;

   private Vector2 dir;

   public void Init(BallContext ctx,Vector2 dir)
   {
      _ballContext = ctx;
      this.dir = dir.normalized;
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
         RaycastHit2D hit = Physics2D.CircleCast(pos, radius, dir, distance + SkinWidth, wallMask);

         if (!hit)
         {
            pos += dir * distance;
            break;
         }

         // 벽 직전까지 이동
         float travel = Mathf.Max(hit.distance - SkinWidth, 0f);
         pos += dir * travel;
         distance -= travel;
         
         if(hit.transform.TryGetComponent(out T_Enemy e))
            e.GetDamage(1);

         // 남은 튕김 횟수가 없으면 벽에 닿은 위치에서 소멸
         if (_ballContext.leftBounceCnt <= 0)
         {
            transform.position = pos;
            Die();
            return;
         }

         Bounce(hit.normal);
      }

      transform.position = pos;
   }

   private void Bounce(Vector2 wallNormal)
   {
      // 입사각 = 반사각
      dir = Vector2.Reflect(dir, wallNormal).normalized;
      _ballContext.curBounceCnt += 1;
      _ballContext.leftBounceCnt -= 1;
   }

   private void Die()
   {
      Destroy(gameObject);
   }

}
