using UnityEngine;

// 창자 보스(와 꼬리)가 나왔다 들어가는 벽 구멍. (3D: 바닥 X-Z 평면)
// - 프리팹 구성: 루트(이 스크립트) + 자식 'Back'(BossHole_Back) + 자식 'Front'(BossHole_Front)
// - 루트는 Director가 방의 벽 안쪽 가장자리에 놓고, 그림은 카메라를 향하도록(Tilt) 기울임
// - 3D 굴 모델(자식 'Model', BossBurrow.obj)이 있으면 바닥에 세우고 입구가 방 안쪽을 보게 돌림 (그림 Back/Front는 숨김)
public class BossHole : MonoBehaviour
{
    [SerializeField] private bool facingRight = true;       // 켜면 보스가 오른쪽으로 나옴 (왼쪽 벽 구멍)
    [SerializeField] private SpriteRenderer back;            // 구멍 안쪽 (보스 뒤에 그려짐). 비우면 자식 'Back'을 찾음
    [SerializeField] private SpriteRenderer front;           // 구멍 테두리 (보스 앞에 그려짐). 비우면 자식 'Front'를 찾음
    [SerializeField] private int backOrder = 5;              // 보스/꼬리는 그 사이(backOrder+1)에 그려짐
    [SerializeField] private int frontOrder = 7;
    [SerializeField] private float insideOffset = 0.35f;     // 구멍 중심에서 벽 안쪽으로 이만큼 들어간 곳이 몸이 시작되는 위치
    [SerializeField] private float tilt = 60f;               // 그림 기울기 (다른 적의 Visual Rotation X와 같게)

    [Header("3D 굴 모델 (자식 'Model'. 비우면 그림 구멍만 씀)")]
    [SerializeField] private Transform model;                // 비우면 자식 'Model'을 찾음
    [Tooltip("굴을 방 안쪽(+)/벽 쪽(-)으로 옮김. 굴 뒷면이 벽 속에 살짝 묻히게 하려면 음수")]
    [SerializeField] private float modelInset = -0.1f;
    [SerializeField] private bool hideSpritesWithModel = true;  // 굴이 있으면 Back/Front 그림을 숨김
    [Tooltip("굴에 콜라이더가 없으면 자동으로 상자 콜라이더를 붙임 (공이 굴에 튕김)")]
    [SerializeField] private bool addModelCollider = true;
    [SerializeField] private Vector3 colliderSize = new Vector3(3f, 3f, 1f);   // 굴 모델 기준 (가로, 높이, 튀어나온 깊이)

    public bool HasModel => model != null;
    // 구멍 위치에서 굴 입구(방 안쪽 끝)까지의 바닥 거리. 굴이 없으면 0
    public float MouthDistance { get; private set; }
    public float ModelHeight { get; private set; }            // 굴 모델 높이 (바닥에서 꼭대기까지)
    public float ModelFloorY => float.IsNaN(modelFloorY) ? transform.position.y : modelFloorY;
    private float modelFloorY = float.NaN;   // Director가 알려준 바닥 높이 (모르면 구멍 높이)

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
        PlaceModel(float.IsNaN(modelFloorY) ? transform.position.y : modelFloorY);   // 구멍이 기울어져도 굴은 바닥에 똑바로
    }

    // 몸이 시작되는 바닥 위치 (x, z)
    public Vector2 AnchorPosition => Gut3D.G(transform.position) - Direction * insideOffset * Mathf.Abs(transform.lossyScale.x);
    public int BodyOrder => Mathf.Max(backOrder, frontOrder) + 1;   // 보스/꼬리는 Back, Front 둘 다보다 앞에 그려짐

    // Director가 부름: 굴 모델을 바닥 높이에 세우고 입구가 방 안쪽을 보게 함
    public void PlaceModel(float floorY)
    {
        if (model == null) return;
        modelFloorY = floorY;
        Vector2 g = Gut3D.G(transform.position) + Direction * modelInset;
        model.SetPositionAndRotation(Gut3D.W(g, floorY), Quaternion.LookRotation(Gut3D.Dir3(Direction), Vector3.up));
        if (addModelCollider && model.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider box = model.gameObject.AddComponent<BoxCollider>();
            box.size = colliderSize;
            box.center = new Vector3(0f, colliderSize.y * 0.5f, colliderSize.z * 0.5f);
        }
        if (hideSpritesWithModel)
        {
            if (back != null) back.enabled = false;
            if (front != null) front.enabled = false;
        }
        // 굴 입구가 구멍에서 방 안쪽으로 얼마나 나와 있는지 (메시 모서리 8개를 지금 위치/크기로 옮겨서 계산)
        // (Renderer.bounds는 이번 프레임에 옮긴 위치를 아직 반영하지 않을 수 있어서 쓰지 않음)
        Vector3 d = Gut3D.Dir3(Direction);
        float best = 0f, top = floorY;
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 wc = m.MultiplyPoint3x4(corner);
                float along = Vector3.Dot(wc - transform.position, d);
                best = Mathf.Max(best, along);
                top = Mathf.Max(top, wc.y);
            }
        }
        MouthDistance = best;
        ModelHeight = top - floorY;
    }

    private void Awake()
    {
        if (model == null) { Transform t = transform.Find("Model"); if (t != null) model = t; }
        if (back == null) { Transform t = transform.Find("Back"); if (t != null) back = t.GetComponent<SpriteRenderer>(); }
        if (front == null) { Transform t = transform.Find("Front"); if (t != null) front = t.GetComponent<SpriteRenderer>(); }
        ApplyFlip();
        if (model != null && hideSpritesWithModel)
        {
            if (back != null) back.enabled = false;
            if (front != null) front.enabled = false;
        }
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
