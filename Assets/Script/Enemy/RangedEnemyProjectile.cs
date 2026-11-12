using UnityEngine;

// 원거리 적이 쏘는 투사체. 직진하다가 플레이어에게 맞으면 피해를 주고 사라짐.
[RequireComponent(typeof(Rigidbody2D))]
public class RangedEnemyProjectile : MonoBehaviour
{
    [SerializeField] private bool passThroughWalls = false; // true면 벽을 통과함
    [SerializeField] private float lifetime = 5f;   // 이 시간이 지나면 자동 삭제

    private Rigidbody2D rb;
    private int damage;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;               // 중력X
        rb.freezeRotation = true;           // 회전X

        // 트리거로 만들어서 다른 물체를 밀어내지 않고, 닿았을 때만 신호를 받음
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.isTrigger = true;
    }

    public void Launch(Vector2 direction, float speed, int launchDamage)
    {
        damage = launchDamage;
        rb.linearVelocity = direction.normalized * speed;
        transform.right = direction;   // 방향이 있는 그림의 오른쪽(앞쪽)이 날아가는 방향을 보게 함
        Destroy(gameObject, lifetime);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 플레이어에게 맞았다면 데미지를 주고 사라짐
        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player != null)
        {
            player.TakeDamage(damage);
            Destroy(gameObject);
            return;
        }

        // 다른 트리거, 적, 투사체는 통과함
        if (other.isTrigger) return;
        if (other.GetComponentInParent<EnemyHealth>() != null) return;
        if (other.GetComponentInParent<Projectile>() != null) return;
        if (other.GetComponentInParent<RangedEnemyProjectile>() != null) return;

        // 벽 통과 옵션이 켜져 있으면 벽에 닿아도 사라지지 않고 계속 날라감
        if (passThroughWalls) return;

        // 나머지(벽 등)에 닿으면 사라짐
        Destroy(gameObject);
    }
}