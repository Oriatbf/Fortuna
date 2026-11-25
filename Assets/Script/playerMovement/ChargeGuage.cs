using UnityEngine;

// 플레이어 머리 위에 차징 게이지를 표시하는 스크립트.
[RequireComponent(typeof(PlayerShooter))]
public class ChargeGauge : MonoBehaviour
{
    [Header("위치/크기")]
    [SerializeField] private Vector2 offset = new Vector2(0f, 0.9f);   // 플레이어 중심에서 게이지까지의 거리
    [SerializeField] private Vector2 size = new Vector2(1.2f, 0.18f);  // 게이지 전체 크기(가로, 세로)
    [SerializeField] private float padding = 0.03f;                    // 테두리 두께

    [Header("색상")]
    [SerializeField] private Color backColor = new Color(0f, 0f, 0f, 0.7f);
    [SerializeField] private Color lowColor = new Color(1f, 0.83f, 0.42f);   // 차징이 적을 때 색
    [SerializeField] private Color fullColor = new Color(0.86f, 0.17f, 0.27f);     // 가득 찼을 때 색
    [SerializeField] private Color blockedColor = new Color(0.5f, 0.5f, 0.5f); // 공이 아직 날아가서 못 쏠 때 색

    private PlayerShooter shooter;
    private GameObject root;
    private Transform fillTransform; // 게이지 크기와 위치를 바꾸는 변수
    private SpriteRenderer fillRenderer; // 게이지 색을 바꾸는 변수
    private float innerWidth; // 게이지가 가득 찼을 때 가로 길이

    private void Awake()
    {
        shooter = GetComponent<PlayerShooter>();

        // 흰색 1x1 스프라이트를 코드로 만들고, 왼쪽 가운데를 기준점(pivot)으로 설정
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        Sprite sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);

        // 플레이어의 자식으로 만들어서 자동으로 따라다니게 함
        root = new GameObject("ChargeGauge");
        root.transform.SetParent(transform, false);
        root.transform.localPosition = offset; // 부모를 기준으로 offset 만큼 떨어지게 함

        // 배경 막대
        SpriteRenderer back = CreateBar("Background", sprite, backColor, 10);
        // 기준점이 왼쪽 끝이라서 게이지를 중앙에 놓으려면 왼쪽 끝을 가로길이의 절반만큼 왼쪽으로 보내야 함
        back.transform.localPosition = new Vector3(-size.x / 2f, 0f, 0f);
        back.transform.localScale = new Vector3(size.x, size.y, 1f); // 1칸짜리를 길게 늘림

        // 채워지는 막대
        innerWidth = size.x - padding * 2f;
        fillRenderer = CreateBar("Fill", sprite, lowColor, 11);
        fillTransform = fillRenderer.transform;
        fillTransform.localPosition = new Vector3(-size.x / 2f + padding, 0f, 0f);

        root.SetActive(false); // 숨기기
    }

    // 막대를 만드는 함수
    private SpriteRenderer CreateBar(string barName, Sprite sprite, Color color, int sortingOrder)
    {
        GameObject go = new GameObject(barName);
        go.transform.SetParent(root.transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = sortingOrder;   // 플레이어보다 위에 그려지도록, 숫자가 클 수록 위에 보임
        return sr;
    }

    private void Update()
    {
        float ratio = shooter.ChargeRatio;
        bool show = ratio > 0f;

        // 차징 중일 때만 보이게 함
        if (root.activeSelf != show) root.SetActive(show);
        if (!show) return;

        // 차징 정도에 따라 막대 길이와 색을 바꿈
        // 기준점이 왼쪽이라 크기가 늘어나면 왼쪽 -> 오른쪽으로 차오름
        fillTransform.localScale = new Vector3(innerWidth * ratio, size.y - padding * 2f, 1f);
        fillRenderer.color = shooter.CanFire
            ? Color.Lerp(lowColor, fullColor, ratio) // lowColor에서 fullColor로 자연스럽게 변하게 함
            : blockedColor;                          // 공이 아직 날아가는 중: 모으기만 되고 쏠 수는 없음
    }
}