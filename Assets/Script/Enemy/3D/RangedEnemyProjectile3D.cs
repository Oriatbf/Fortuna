using UnityEngine;

// 원거리 적이 쏘는 투사체. 직진하다가 플레이어에게 맞으면 피해를 주고 사라짐. (2.5D / 3D 물리 버전)
// 바닥과 평행하게(같은 높이로) 날아가고, 그림은 카메라를 향하면서 날아가는 방향으로 돌려 놓음.
[RequireComponent(typeof(Rigidbody))]
public class RangedEnemyProjectile3D : MonoBehaviour
{
    [SerializeField] private bool passThroughWalls = false; // true면 벽을 통과함
    [SerializeField] private float lifetime = 5f;   // 이 시간이 지나면 자동 삭제
    [SerializeField] private bool faceDirection = true;     // 그림의 오른쪽(앞쪽)이 날아가는 방향을 보게 할지 (끄면 회전 없이 카메라만 정면으로 봄: 동그란 탄환용)
    [Tooltip("켜면 닿은 물체 이름을 Console에 출력함 (데미지가 안 들어올 때 원인 찾기용)")]
    [SerializeField] private bool debugLog = false;

    private Rigidbody rb;
    private int damage;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;   // 중력X
        // 회전X, 높이(Y) 고정: 발사 높이 그대로 수평으로 날아감
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;   // 빨라도 벽을 뚫지 않게

        // 트리거로 만들어서 다른 물체를 밀어내지 않고, 닿았을 때만 신호를 받음
        // (콜라이더가 자식 오브젝트에 있어도 모두 트리거로 바꿈)
        Collider[] cols = GetComponentsInChildren<Collider>();
        if (cols.Length == 0) Debug.LogWarning($"{name}: 3D 콜라이더가 없습니다. Sphere Collider를 붙여 주세요. (2D 콜라이더는 3D 플레이어와 부딪히지 않음)", this);
        foreach (Collider col in cols) col.isTrigger = true;
    }

    public void Launch(Vector3 direction, float speed, int launchDamage)
    {
        direction.y = 0f;
        direction.Normalize();
        damage = launchDamage;
        rb.linearVelocity = direction * speed;

        if (debugLog)
            Debug.Log($"{name} 발사됨: 위치={transform.position}, 방향={direction}, 레이어={LayerMask.LayerToName(gameObject.layer)}, 콜라이더 {GetComponentsInChildren<Collider>().Length}개", this);

        if (faceDirection) FaceScreenDirection(direction);
        else FaceCamera();
        Destroy(gameObject, lifetime);
    }

    // 돌리지 않고 카메라만 정면으로 봄 (기울어진 카메라에서 찌그러져 보이지 않게)
    private void FaceCamera()
    {
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;
    }

    // 그림은 카메라를 정면으로 보게 하고, 화면에서 보이는 이동 방향으로 오른쪽이 향하게 돌림
    private void FaceScreenDirection(Vector3 worldDir)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 a = cam.WorldToScreenPoint(transform.position);
        Vector3 b = cam.WorldToScreenPoint(transform.position + worldDir);
        Vector2 screenDir = new Vector2(b.x - a.x, b.y - a.y);
        if (screenDir.sqrMagnitude < 1e-6f) return;

        float angle = Mathf.Atan2(screenDir.y, screenDir.x) * Mathf.Rad2Deg;
        transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, angle);
    }

    // 트리거가 아닌 채로 부딪혔을 때도 알려 줌 (원인 찾기용)
    private void OnCollisionEnter(Collision collision)
    {
        if (debugLog) Debug.Log($"{name} 이(가) 트리거가 아닌 상태로 부딪힘: {collision.collider.name}", this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (debugLog) Debug.Log($"{name} 이(가) 닿음: {other.name} (트리거={other.isTrigger}, 레이어={LayerMask.LayerToName(other.gameObject.layer)})", other);

        // 플레이어에게 맞았다면 데미지를 주고 사라짐 (PlayerHealth가 콜라이더와 다른 오브젝트에 있어도 찾음)
        PlayerHealth player = other.GetComponentInParent<PlayerHealth>();
        if (player == null && other.attachedRigidbody != null)
            player = other.attachedRigidbody.GetComponentInChildren<PlayerHealth>();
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
        if (other.GetComponentInParent<RangedEnemyProjectile3D>() != null) return;

        // 벽 통과 옵션이 켜져 있으면 벽에 닿아도 사라지지 않고 계속 날라감
        if (passThroughWalls) return;

        // 나머지(벽 등)에 닿으면 사라짐
        Destroy(gameObject);
    }
}
