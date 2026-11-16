using UnityEngine;

/// <summary>
/// 필드에 떨어진 조각. 플레이어가 트리거에 닿으면 인벤토리에 들어가고 사라진다.
/// 조각 아래에 이름표(어두운 반투명 배경 + 하얀 글자)를 띄운다.
/// FragmentSpawnManager.SpawnFragment가 콜라이더와 함께 붙여 줌.
/// (트리거 이벤트는 플레이어의 Rigidbody2D 덕분에 발생)
/// </summary>
public class FieldFragment : MonoBehaviour
{
    public FragmentData data;
    private bool picked; // 플레이어 콜라이더가 여러 개여도 한 번만 먹게

    // 이름표 (월드 단위)
    private const float LabelOffset = 0.7f;    // 조각 중심에서 아래로
    private const float LabelPadding = 0.1f;   // 글자와 배경 테두리 사이 여백
    private const float LabelTextSize = 0.04f; // TextMesh.characterSize
    private static readonly Color LabelBackColor = new(0f, 0f, 0f, 0.6f);

    private MeshRenderer labelText;
    private Transform labelBack;
    private bool labelFitted;

    // 바닥 피벗 대신 가운데 피벗 1x1 흰 네모 (색만 바꿔서 배경으로 씀)
    private static Sprite _square;
    private static Sprite Square => _square != null ? _square
        : _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

    private CircleCollider2D hoverArea; // 먹기 트리거 범위를 마우스 오버 판정에도 같이 씀

    private void Start()
    {
        CreateLabel();
        hoverArea = GetComponent<CircleCollider2D>();
    }

    // Ignore Raycast 레이어라 OnMouseEnter가 안 와서 직접 확인.
    // OverlapPoint는 꺼진 콜라이더(날아가는 중, 상점 진열 조각)에선 항상 false라 반지름으로 직접 잼
    private void Update()
    {
        var cam = Camera.main;
        if (cam == null || hoverArea == null) return;
        Vector2 mouse = cam.ScreenToWorldPoint(Input.mousePosition);
        Vector2 center = transform.TransformPoint(hoverArea.offset);
        float r = hoverArea.radius * transform.lossyScale.x;
        if ((mouse - center).sqrMagnitude <= r * r) FragmentTooltip.Show(this, data);
        else FragmentTooltip.Hide(this);
    }

    private void OnDestroy() => FragmentTooltip.Hide(this);

    private void CreateLabel()
    {
        Vector3 pos = transform.position + Vector3.down * LabelOffset;

        var back = new GameObject("LabelBack").AddComponent<SpriteRenderer>();
        back.sprite = Square;
        back.color = LabelBackColor;
        back.sortingOrder = 100;
        back.enabled = false; // 글자 크기에 맞출 때까지 숨김
        back.transform.position = pos;
        back.transform.SetParent(transform, true); // 조각이 먹히면 같이 사라지게 자식으로
        labelBack = back.transform;

        var text = EnemyHealth.CreateText("LabelText", pos, Color.white);
        text.text = data != null ? data.displayName : "";
        text.characterSize = LabelTextSize;
        labelText = text.GetComponent<MeshRenderer>();
        labelText.sortingOrder = 101; // 배경 위
        text.transform.SetParent(transform, true);
    }

    // 글자 메시는 생성 직후엔 크기가 0이라, 크기가 잡힌 뒤 한 번만 배경을 글자에 맞춤
    private void LateUpdate()
    {
        if (labelFitted || labelText == null) return;
        Vector3 size = labelText.bounds.size;
        if (size.x <= 0f) return;

        Vector3 world = new(size.x + LabelPadding * 2f, size.y + LabelPadding, 1f);
        Vector3 parent = transform.lossyScale; // 조각 스케일(0.3 등)을 빼서 월드 크기로
        labelBack.localScale = new Vector3(world.x / parent.x, world.y / parent.y, 1f);
        labelBack.position = labelText.bounds.center; // 글자 가운데에 배경 맞춤
        labelBack.GetComponent<SpriteRenderer>().enabled = true;
        labelFitted = true;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (picked || other.GetComponentInParent<PlayerMovement>() == null) return; // 플레이어만 먹을 수 있음
        picked = true;
        InventoryManager.Inst.Add(data);
        Destroy(gameObject);
    }
}
