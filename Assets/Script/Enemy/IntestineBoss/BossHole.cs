using UnityEngine;

// 창자 보스(와 꼬리)가 나왔다 들어가는 벽 구멍.
// - 프리팹 구성: 루트(이 스크립트) + 자식 'Back'(BossHole_Back) + 자식 'Front'(BossHole_Front)
// - 구멍 프리팹의 중심은 '벽 안쪽 경계선'(방 바닥이 시작되는 선)에 맞추세요.
// - 왼쪽 벽 구멍은 Facing Right를 켜고, 오른쪽 벽 구멍은 끕니다.
public class BossHole : MonoBehaviour
{
    [SerializeField] private bool facingRight = true;       // 켜면 보스가 오른쪽으로 나옴 (왼쪽 벽 구멍)
    [SerializeField] private SpriteRenderer back;            // 구멍 안쪽 (보스 뒤에 그려짐). 비우면 자식 'Back'을 찾음
    [SerializeField] private SpriteRenderer front;           // 구멍 테두리 (보스 앞에 그려짐). 비우면 자식 'Front'를 찾음
    [SerializeField] private int backOrder = 5;              // 보스/꼬리는 그 사이(backOrder+1)에 그려짐
    [SerializeField] private int frontOrder = 7;
    [SerializeField] private float insideOffset = 0.35f;     // 구멍 중심에서 벽 안쪽으로 이만큼 들어간 곳이 몸이 시작되는 위치

    public bool FacingRight => facingRight;
    public void Configure(bool right) { facingRight = right; ApplyFlip(); }
    public Vector2 Direction => facingRight ? Vector2.right : Vector2.left;
    public Vector2 AnchorPosition => (Vector2)transform.position - Direction * insideOffset;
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
        // 씬 화면에서 방향(초록 화살표)과 몸 시작 위치(노란 점)를 보여줌
        Gizmos.color = Color.green;
        Vector3 p = transform.position;
        Vector3 d = (Vector3)Direction;
        Gizmos.DrawLine(p, p + d * 1.5f);
        Gizmos.DrawLine(p + d * 1.5f, p + d * 1.2f + Vector3.up * 0.2f);
        Gizmos.DrawLine(p + d * 1.5f, p + d * 1.2f + Vector3.down * 0.2f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(AnchorPosition, 0.12f);
    }
}