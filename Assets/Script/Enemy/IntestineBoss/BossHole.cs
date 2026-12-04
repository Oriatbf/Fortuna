using UnityEngine;

// 창자 보스(와 꼬리)가 나왔다 들어가는 벽 구멍. (3D: 바닥 X-Z 평면)
// - 프리팹 구성: 루트(이 스크립트) + 자식 'Back'(BossHole_Back) + 자식 'Front'(BossHole_Front)
// - 루트는 Director가 방의 벽 안쪽 가장자리에 놓고, 그림은 카메라를 향하도록(Tilt) 기울임
public class BossHole : MonoBehaviour
{
    [SerializeField] private bool facingRight = true;       // 켜면 보스가 오른쪽으로 나옴 (왼쪽 벽 구멍)
    [SerializeField] private SpriteRenderer back;            // 구멍 안쪽 (보스 뒤에 그려짐). 비우면 자식 'Back'을 찾음
    [SerializeField] private SpriteRenderer front;           // 구멍 테두리 (보스 앞에 그려짐). 비우면 자식 'Front'를 찾음
    [SerializeField] private int backOrder = 5;              // 보스/꼬리는 그 사이(backOrder+1)에 그려짐
    [SerializeField] private int frontOrder = 7;
    [SerializeField] private float insideOffset = 0.35f;     // 구멍 중심에서 벽 안쪽으로 이만큼 들어간 곳이 몸이 시작되는 위치
    [SerializeField] private float tilt = 60f;               // 그림 기울기 (다른 적의 Visual Rotation X와 같게)

    private Vector2 inward = Vector2.right;    // 구멍에서 방 안쪽으로 나오는 방향 (바닥 좌표: x, z)
    private float bodyRotation;                // 위/아래 벽 구멍이면 그림을 그림 면 안에서 이만큼 돌림 (도)
    private bool configured;

    public bool FacingRight => facingRight;
    public float BodyRotation => bodyRotation;
    public float Tilt => tilt;
    public int SortingLayerId => front != null ? front.sortingLayerID : (back != null ? back.sortingLayerID : 0);
    public Vector2 Direction => configured ? inward : (facingRight ? Vector2.right : Vector2.left);

    public void Configure(bool right) { Configure(right ? Vector2.right : Vector2.left); }

    // inwardDir: 구멍에서 방 안쪽으로 향하는 바닥 방향 (왼쪽 벽 = right, 오른쪽 벽 = left, 안쪽(위) 벽 = down(-z), 카메라 쪽(아래) 벽 = up(+z))
    public void Configure(Vector2 inwardDir)
    {
        inward = inwardDir.normalized;
        configured = true;
        if (Mathf.Abs(inward.x) >= Mathf.Abs(inward.y))
        {
            facingRight = inward.x > 0f;     // 좌우 벽: 그림을 뒤집어서 처리
            bodyRotation = 0f;
        }
        else
        {
            facingRight = true;              // 위/아래 벽: 그림은 그대로 두고 그림 면 안에서 90도 돌려서 처리
            bodyRotation = Mathf.Atan2(inward.y, inward.x) * Mathf.Rad2Deg;
        }
        transform.rotation = Quaternion.Euler(tilt, 0f, 0f) * Quaternion.Euler(0f, 0f, bodyRotation);
        ApplyFlip();
    }

    // 몸이 시작되는 바닥 위치 (x, z)
    public Vector2 AnchorPosition => Gut3D.G(transform.position) - Direction * insideOffset * Mathf.Abs(transform.lossyScale.x);
    public int BodyOrder => Mathf.Max(backOrder, frontOrder) + 1;   // 보스/꼬리는 Back, Front 둘 다보다 앞에 그려짐

    private void Awake()
    {
        if (back == null) { Transform t = transform.Find("Back"); if (t != null) back = t.GetComponent<SpriteRenderer>(); }
        if (front == null) { Transform t = transform.Find("Front"); if (t != null) front = t.GetComponent<SpriteRenderer>(); }
        ApplyFlip();
    }

    private void ApplyFlip()
    {
        if (back == null) { Transform t = transform.Find("Back"); if (t != null) back = t.GetComponent<SpriteRenderer>(); }
        if (front == null) { Transform t = transform.Find("Front"); if (t != null) front = t.GetComponent<SpriteRenderer>(); }
        if (back != null) { back.sortingOrder = backOrder; back.flipX = !facingRight; }
        if (front != null) { front.sortingOrder = frontOrder; front.flipX = !facingRight; }
    }

    private void OnDrawGizmos()
    {
        // 씬 화면에서 나오는 방향(초록 화살표)과 몸 시작 위치(노란 점)를 보여줌
        Gizmos.color = Color.green;
        Vector3 p = transform.position;
        Vector3 d = Gut3D.Dir3(Direction);
        Vector3 side = new Vector3(-d.z, 0f, d.x);
        Gizmos.DrawLine(p, p + d * 1.5f);
        Gizmos.DrawLine(p + d * 1.5f, p + d * 1.2f + side * 0.2f);
        Gizmos.DrawLine(p + d * 1.5f, p + d * 1.2f - side * 0.2f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Gut3D.W(AnchorPosition, p.y), 0.12f);
    }
}
