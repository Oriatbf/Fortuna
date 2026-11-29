using UnityEngine;

// 플레이어 머리 위에 차징 게이지를 표시하는 스크립트.
// 그림은 프리팹(Prefabs/ChargeGauge): 다크판타지 틀(Frame) 안에 막대(Fill)가 차오르고 끝에 불씨(Tip)가 빛남. 가득 차면 은은히 맥동
// 프리팹의 Fill은 가득 찬 모습으로 두면 됨 (그 길이·위치를 기준으로 비율만큼 줄여서 그림)
// 3D 씬(Y축이 위): 몸 그림(Stand3D)과 똑같이 세우고 세로로 늘려서 화면에선 2D 때와 같은 모양으로 머리 위에 보임
[RequireComponent(typeof(PlayerShooter))]
[DefaultExecutionOrder(1001)] // Stand3D(1000)가 이번 프레임 늘린 배율을 쓰도록 그 뒤에
public class ChargeGauge : MonoBehaviour
{
    [SerializeField] private GameObject gaugePrefab;   // 게이지 그림 (자식: Frame, Fill, Tip)

    [Header("위치")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 0.9f);   // 플레이어 중심에서 게이지까지의 거리
    [Tooltip("3D 씬: 발끝에서 게이지까지 (몸 그림을 늘리기 전 길이, 플레이어 크기 기준)")]
    [SerializeField] private Vector2 offset3D = new Vector2(0f, 1.3f);

    [Header("색상")]
    [SerializeField] private Color lowColor = new Color(1f, 0.83f, 0.42f);   // 차징이 적을 때 색
    [SerializeField] private Color fullColor = new Color(0.86f, 0.17f, 0.27f);     // 가득 찼을 때 색
    [SerializeField] private Color blockedColor = new Color(0.5f, 0.5f, 0.5f); // 공이 아직 날아가서 못 쏠 때 색

    private PlayerShooter shooter;
    private GameObject root;
    private Transform fillTransform; // 게이지 크기와 위치를 바꾸는 변수
    private SpriteRenderer fillRenderer; // 게이지 색을 바꾸는 변수
    private SpriteRenderer tipRenderer;  // 막대 끝 불씨
    private Vector3 fullScale;   // 가득 찼을 때 막대 크기 (프리팹에 둔 값)
    private float fillLeft;      // 막대 왼쪽 끝 x (막대 그림의 기준점이 왼쪽)
    private float fullWidth;     // 가득 찼을 때 막대 길이
    private float tipScale;
    private Transform stand;  // 3D 씬이면 세워서 늘리는 몸 그림 (Stand3D). 2D 씬은 null

    private void Awake()
    {
        shooter = GetComponent<PlayerShooter>();
        if (GetComponent<Rigidbody>() != null)
        {
            Stand3D s = GetComponentInChildren<Stand3D>();
            if (s != null) stand = s.transform;
        }

        // 플레이어의 자식으로 만들어서 자동으로 따라다니게 함
        root = Instantiate(gaugePrefab, transform);
        root.name = "ChargeGauge";
        root.transform.localPosition = stand != null ? (Vector3)offset3D : (Vector3)offset; // 부모를 기준으로 offset 만큼 떨어지게 함

        fillTransform = root.transform.Find("Fill");
        fillRenderer = fillTransform.GetComponent<SpriteRenderer>();
        tipRenderer = root.transform.Find("Tip").GetComponent<SpriteRenderer>();
        fullScale = fillTransform.localScale;
        fillLeft = fillTransform.localPosition.x;
        fullWidth = fillRenderer.sprite.bounds.size.x * fullScale.x;
        tipScale = tipRenderer.transform.localScale.x;

        root.SetActive(false); // 숨기기
    }

    private void Update()
    {
        float ratio = shooter.ChargeRatio;
        bool show = ratio > 0f;

        // 차징 중일 때만 보이게 함
        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;

        // 차징 정도에 따라 막대 길이와 색을 바꿈 (기준점이 왼쪽이라 왼쪽 -> 오른쪽으로 차오름)
        fillTransform.localScale = new Vector3(fullScale.x * ratio, fullScale.y, fullScale.z);
        Color c = shooter.CanFire
            ? Color.Lerp(lowColor, fullColor, ratio) // lowColor에서 fullColor로 자연스럽게 변하게 함
            : blockedColor;                          // 공이 아직 날아가는 중: 모으기만 되고 쏠 수는 없음

        // 가득 차서 쏠 수 있으면 은은하게 맥동
        float pulse = ratio >= 1f && shooter.CanFire ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
        fillRenderer.color = Color.Lerp(c, Color.white, pulse * 0.25f);

        // 불씨: 막대 끝에, 막대 색보다 밝게
        Vector3 tp = tipRenderer.transform.localPosition;
        tipRenderer.transform.localPosition = new Vector3(fillLeft + fullWidth * ratio, tp.y, tp.z);
        tipRenderer.transform.localScale = Vector3.one * (tipScale * (1f + 0.3f * pulse));
        Color tip = Color.Lerp(c, Color.white, 0.55f);
        tip.a = shooter.CanFire ? 0.9f : 0.3f;
        tipRenderer.color = tip;
    }

    // 3D: 몸 그림이 늘어난 만큼 게이지 높이와 세로 길이도 늘림 (몸의 좌우 뒤집기는 따라가지 않아서 항상 왼쪽 → 오른쪽으로 참)
    private void LateUpdate()
    {
        if (stand == null || !root.activeSelf) return;
        float k = stand.localScale.y;
        root.transform.localPosition = new Vector3(offset3D.x, offset3D.y * k, 0f);
        root.transform.localScale = new Vector3(1f, k, 1f);
    }
}
