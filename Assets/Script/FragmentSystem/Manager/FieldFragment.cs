using UnityEngine;

/// <summary>
/// 필드에 떨어진 조각. 플레이어가 트리거에 닿으면 인벤토리에 들어가고 사라진다.
/// 조각 아래에 이름표(어두운 반투명 배경 + 하얀 글자)를 띄운다.
/// FragmentSpawnManager.SpawnFragment가 콜라이더와 함께 붙여 줌.
/// 2D 씬: CircleCollider2D 트리거 (플레이어의 Rigidbody2D 덕분에 발생)
/// 3D 씬(Y축이 위): 바닥에 눕힌 조각 + SphereCollider 트리거 (플레이어의 Rigidbody 덕분에 발생). 이름표도 바닥에 눕힘
/// </summary>
public class FieldFragment : MonoBehaviour
{
    public FragmentData data;
    private bool picked; // 플레이어 콜라이더가 여러 개여도 한 번만 먹게

    // 이름표 (월드 단위)
    private const float LabelOffset = 0.7f;    // 조각 중심에서 아래로
    private const float LabelPadding = 0.1f;   // 글자와 배경 테두리 사이 여백
    private const float LabelTextSize = 0.04f; // TextMesh.characterSize
    private static readonly Color LabelBackColor = UITheme.LabelBack;

    private MeshRenderer labelText;
    private Transform labelBack;
    private bool labelFitted;

    // 바닥 피벗 대신 가운데 피벗 1x1 흰 네모 (색만 바꿔서 배경으로 씀)
    private static Sprite _square;
    private static Sprite Square => _square != null ? _square
        : _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

    private CircleCollider2D hoverArea; // 먹기 트리거 범위를 마우스 오버 판정에도 같이 씀
    private SphereCollider hoverArea3D; // 3D 씬이면 이쪽

    private void Start()
    {
        CreateLabel();
        hoverArea = GetComponent<CircleCollider2D>();
        hoverArea3D = GetComponent<SphereCollider>();
    }

    // Ignore Raycast 레이어라 OnMouseEnter가 안 와서 직접 확인.
    // OverlapPoint는 꺼진 콜라이더(날아가는 중, 상점 진열 조각)에선 항상 false라 반지름으로 직접 잼
    private void Update()
    {
        var cam = Camera.main;
        if (cam == null || (hoverArea == null && hoverArea3D == null)) return;
        Vector2 mouse, center;
        float r;
        if (hoverArea3D != null)
        {
            // 마우스가 가리키는 조각 높이 평면 위의 점 (바닥 좌표)
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            if (ray.direction.y >= -1e-4f) return;
            Vector3 p = ray.GetPoint((transform.position.y - ray.origin.y) / ray.direction.y);
            mouse = Ground3D.ToGround(p);
            center = Ground3D.ToGround(transform.position);
            r = hoverArea3D.radius * transform.lossyScale.x;
        }
        else
        {
            mouse = View25D.GroundPoint(cam, Input.mousePosition);
            center = transform.TransformPoint(hoverArea.offset);
            r = hoverArea.radius * transform.lossyScale.x;
        }
        if ((mouse - center).sqrMagnitude <= r * r) FragmentTooltip.Show(this, data);
        else FragmentTooltip.Hide(this);
    }

    private void OnDestroy() => FragmentTooltip.Hide(this);

    private void CreateLabel()
    {
        var back = new GameObject("LabelBack").AddComponent<SpriteRenderer>();
        back.sprite = Square;
        back.color = LabelBackColor;
        back.sortingOrder = 100;
        back.enabled = false; // 글자 크기에 맞출 때까지 숨김
        PlaceLabel(back.transform); // 조각이 먹히면 같이 사라지게 자식으로
        labelBack = back.transform;

        var text = EnemyHealth.CreateText("LabelText", transform.position, UITheme.Text);
        text.text = data != null ? data.displayName : "";
        text.characterSize = LabelTextSize;
        labelText = text.GetComponent<MeshRenderer>();
        labelText.sortingOrder = 101; // 배경 위
        PlaceLabel(text.transform);
    }

    // 조각의 자식으로, 조각 평면에서 아래쪽(LabelOffset)에. 2D는 화면 아래, 3D는 바닥에 눕힌 조각의 남쪽 바닥 위
    private void PlaceLabel(Transform t)
    {
        t.SetParent(transform, true); // 월드 크기 유지 (조각 스케일 0.3 등에 안 줄어듦)
        t.localRotation = Quaternion.identity;
        t.localPosition = Vector3.down * (LabelOffset / transform.lossyScale.y);
    }

    // 글자 메시는 생성 직후엔 크기가 0이라, 크기가 잡힌 뒤 한 번만 배경을 글자에 맞춤
    private void LateUpdate()
    {
        if (labelFitted || labelText == null) return;
        Vector3 size = labelText.bounds.size;
        if (size.x <= 0f) return;

        float height = Mathf.Max(size.y, size.z); // 3D면 글자가 바닥에 누워서 세로가 z
        Vector3 world = new(size.x + LabelPadding * 2f, height + LabelPadding, 1f);
        Vector3 parent = transform.lossyScale; // 조각 스케일(0.3 등)을 빼서 월드 크기로
        labelBack.localScale = new Vector3(world.x / parent.x, world.y / parent.y, 1f);
        labelBack.position = labelText.bounds.center; // 글자 가운데에 배경 맞춤
        labelBack.GetComponent<SpriteRenderer>().enabled = true;
        labelFitted = true;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryPick(other.GetComponentInParent<PlayerMovement>());
    private void OnTriggerEnter(Collider other) => TryPick(other.GetComponentInParent<PlayerMovement>()); // 3D 씬

    private void TryPick(PlayerMovement player)
    {
        if (picked || player == null) return; // 플레이어만 먹을 수 있음
        picked = true;
        InventoryManager.Inst.Add(data);
        AudioManager.Inst.PlaySFX("FragmentPickup", Random.Range(0.94f, 1.04f)); // 매번 음높이 살짝 다르게
        FragmentPickupFx.Spawn(player.transform.position + Vector3.up * 0.8f, data.color); // 몸 가운데쯤에서 빛이 터짐
        CameraFollowing.Shake(0.12f);
        Destroy(gameObject);
    }
}
