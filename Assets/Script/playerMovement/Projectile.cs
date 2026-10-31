using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class Projectile : MonoBehaviour
{
    [SerializeField] private float lifetime = 10f;   // 이 시간이 지나면 자동 삭제
    [SerializeField] private int maxBounces = 5;     // 최대 튕김 횟수

    private Rigidbody2D rb;
    private float speed;            // 발사 시 PlayerShooter가 정해준 속도
    private Vector2 lastVelocity;   // 충돌 직전 속도 (반사 계산용)
    private int bounceCount;
    private int damage;             // 데미지

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f; // 중력 X
        rb.freezeRotation = true; // 회전 X
        // 빠르게 움직여도 벽을 뚫고 지나가지 않도록
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        // 물리 엔진 간섭 X -> 마찰/탄성 0
        rb.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };
    }

    public void Launch(Vector2 direction, float launchSpeed, int launchDamage)
    {
        speed = launchSpeed;
        damage = launchDamage;
        rb.linearVelocity = direction.normalized * speed;
        lastVelocity = rb.linearVelocity;
        Destroy(gameObject, lifetime);
    }

    private void FixedUpdate()
    {
        // 물리 계산 직전의 속도를 저장해 둠
        lastVelocity = rb.linearVelocity;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        // 적에게 맞았다면 데미지를 준 다음 튕기지 않고 사라짐
        EnemyHealth enemy = collision.collider.GetComponent<EnemyHealth>();
        if (enemy != null)
        {
            enemy.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        // 이미 최대 횟수만큼 튕겼다면 사라짐
        if (bounceCount >= maxBounces)
        {
            Destroy(gameObject);
            return;
        }

        // 속도가 0일 때
        if (lastVelocity == Vector2.zero) return;

        // 벽의 법선(normal)을 기준으로 속도를 반사
        Vector2 normal = collision.GetContact(0).normal;
        Vector2 reflected = Vector2.Reflect(lastVelocity, normal);

        // 반사된 방향의 길이를 1로 만든 뒤 원래 속도를 곱해서 적용
        rb.linearVelocity = reflected.normalized * speed;

        bounceCount++;
    }
}