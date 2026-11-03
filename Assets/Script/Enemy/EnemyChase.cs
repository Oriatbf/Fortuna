using System.Collections.Generic;
using UnityEngine;

// 적이 플레이어를 쫒아가는 스크립트. 벽에 부딪히면 벽 면을 따라 미끄러지면서 계속 쫓아간다.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyChase : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 2.5f;     // 이동 속도
    [SerializeField] private float stopDistance = 0.1f;  // 이 거리 안으로 들어오면 멈춤 (떨림 방지)

    private Rigidbody2D rb;
    private Transform target;   // 쫓아갈 대상 (플레이어)

    private readonly List<Vector2> wallNormals = new List<Vector2>();  // 지금 닿아 있는 벽들의 방향(법선)
    private Vector2 slideDir;   // 벽에 정면으로 막혔을 때 미끄러져 가기로 정한 방향

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;       // 중력 제거
        rb.freezeRotation = true;   // 회전 방지
        // 벽에 닿았을 때 마찰 때문에 달라붙지 않도록 마찰을 0으로
        rb.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };
    }

    private void Start()
    {
        // PlayerMovement 스크립트가 붙은 오브젝트를 찾아서 목표로 삼음
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) target = player.transform;
    }

    private void FixedUpdate()
    {
        // 플레이어가 없으면 멈춤
        if (target == null)
        {
            Stop();
            return;
        }

        Vector2 toTarget = (Vector2)target.position - rb.position;
        if (toTarget.magnitude <= stopDistance)
        {
            Stop();
            return;
        }

        Vector2 dir = toTarget.normalized;   // 플레이어를 향한 방향
        Vector2 moveDir = dir;

        if (wallNormals.Count == 0)
        {
            slideDir = Vector2.zero;   // 벽에서 떨어졌으니 미끄러지려던 방향을 지움
        }
        else
        {
            // 벽 쪽으로 향하는 성분만 제거 -> 벽 면을 따라 가는 방향만 남음
            foreach (Vector2 n in wallNormals)
            {
                float into = Vector2.Dot(moveDir, n);
                if (into < 0f) moveDir -= n * into;
            }

            if (moveDir.magnitude < 0.2f)
            {
                // 벽에 거의 정면으로 막혀서 남는 방향이 없을 때: 벽을 따라 한쪽으로 돌아감
                moveDir = GetSlideDirection(wallNormals[0], dir);
            }
            else
            {
                moveDir.Normalize();   // 길이를 1로 맞춰서 속도가 줄지 않게 함
            }
        }

        rb.linearVelocity = moveDir * moveSpeed;
        wallNormals.Clear();   // 다음 물리 계산에서 새로 모으기 위해 비움
    }

    private void Stop()
    {
        rb.linearVelocity = Vector2.zero;
        wallNormals.Clear();
    }

    // 벽 표면을 따라가는 두 방향(좌/우) 중 하나를 고름
    private Vector2 GetSlideDirection(Vector2 normal, Vector2 dir)
    {
        Vector2 tangent = new Vector2(-normal.y, normal.x);   // 벽 면과 나란한 방향
        float side;

        if (slideDir != Vector2.zero)
        {
            side = Vector2.Dot(tangent, slideDir);   // 이미 가던 방향이 있으면 계속 그쪽으로 (왔다갔다 X)
        }
        else
        {
            side = Vector2.Dot(tangent, dir);        // 처음에는 플레이어 쪽에 가까운 방향
            if (Mathf.Abs(side) < 0.05f)             // 정확히 정면이라 구분이 안 되면 랜덤
                side = Random.value < 0.5f ? 1f : -1f;
        }

        slideDir = tangent * Mathf.Sign(side);
        return slideDir;
    }

    private void OnCollisionEnter2D(Collision2D collision) => CollectWallContacts(collision);
    private void OnCollisionStay2D(Collision2D collision) => CollectWallContacts(collision);

    // 닿아 있는 벽의 방향을 모음
    private void CollectWallContacts(Collision2D collision)
    {
        Collider2D other = collision.collider;

        // 플레이어, 다른 적, 투사체는 벽이 아니므로 무시
        if (other.GetComponentInParent<PlayerHealth>() != null) return;
        if (other.GetComponentInParent<EnemyHealth>() != null) return;
        if (other.GetComponentInParent<Projectile>() != null) return;
        //if (other.GetComponentInParent<EnemyProjectile>() != null) return;
        // EnemyProjectile 있는데 왜 안되는지 모르겠음. 일단 주석 처리

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint2D contact = collision.GetContact(i);
            Vector2 n = contact.normal;

            // 법선이 항상 '벽에서 나를 향하는 방향'이 되도록 맞춤
            if (Vector2.Dot(n, rb.position - contact.point) < 0f) n = -n;
            wallNormals.Add(n);
        }
    }
}