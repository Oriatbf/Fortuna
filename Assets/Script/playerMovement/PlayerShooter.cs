using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerShooter : MonoBehaviour
{
    [SerializeField] private Projectile projectilePrefab;
    [SerializeField] private float spawnOffset = 0.6f;     // 플레이어 중심에서 얼마나 떨어진 곳에서 발사할지

    [Header("차징 설정")]
    [SerializeField] private float maxChargeTime = 2f;     // 최대 차징 시간(초)
    [SerializeField] private float minSpeed = 10f;          // 클릭만 했을 때(차징 0초) 속도
    [SerializeField] private float maxSpeed = 80f;         // 3초 이상 눌렀을 때 속도

    [Header("데미지 설정")]
    [SerializeField] private int minDamage = 1;
    [SerializeField] private int maxDamage = 5;

    private Camera cam;
    private bool isCharging;
    private float chargeStartTime;

    // 현재 차징 정도 (0 ~ 1). 나중에 게이지 UI를 만들 때 쓸 수 있음
    public float ChargeRatio =>
        isCharging ? Mathf.Clamp01((Time.time - chargeStartTime) / maxChargeTime) : 0f;

    private void Awake()
    {
        cam = Camera.main;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || cam == null) return;

        // 버튼을 누르면 차징 시작
        if (mouse.leftButton.wasPressedThisFrame)
        {
            isCharging = true;
            chargeStartTime = Time.time;
        }

        // 버튼을 떼면 누른 시간에 비례한 속도와 데미지로 발사
        if (mouse.leftButton.wasReleasedThisFrame && isCharging)
        {
            float speed = Mathf.Lerp(minSpeed, maxSpeed, ChargeRatio);
            int damage = Mathf.RoundToInt(Mathf.Lerp(minDamage, maxDamage, ChargeRatio));
            Shoot(mouse.position.ReadValue(), speed, damage);
            isCharging = false;
        }
    }

    private void Shoot(Vector2 screenPos, float speed, int damage)
    {
        // 마우스 화면 좌표 -> 월드 좌표
        Vector3 mouseWorld = cam.ScreenToWorldPoint(screenPos);
        mouseWorld.z = 0f;

        // 플레이어에서 마우스 방향
        Vector2 dir = ((Vector2)mouseWorld - (Vector2)transform.position).normalized;
        if (dir == Vector2.zero) return;

        Vector2 spawnPos = (Vector2)transform.position + dir * spawnOffset;
        Projectile p = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
        p.Launch(dir, speed, damage);
    }
}