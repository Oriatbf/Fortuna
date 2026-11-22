using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 조각판 + 인벤토리 창 UI 프리팹 (Resources/InventoryCanvas)의 루트.
/// 모양/색/글자/배치는 프리팹에서 고치고, 동작은 FragmentGrid(조각판)와 InventoryManager(창)가 함.
/// 프리팹이 없으면 에디터가 자동으로 만들고, Tools > Fortuna 메뉴로 다시 만들 수 있음 (InventoryCanvasBuilder).
/// 툴팁(월드 스프라이트, 정렬 200)이 위에 그려지도록 Screen Space - Camera.
/// </summary>
public class InventoryCanvas : MonoBehaviour
{
    [Header("조각판 크기 (캔버스 픽셀, 1920x1080 기준)")]
    public float cellSize = 20f;
    public float spacing = 3f;
    [Tooltip("닫혀 있을 때 칸 둘레 여백")]
    public float boardPad = 8f;

    [Header("조각판 액자 (Board의 그림 InventoryFrame, 그림 픽셀 기준)")]
    public Vector2 frameSize = new(686f, 722f);
    [Tooltip("액자에서 칸이 보이는 안쪽 영역 (x, y = 그림 왼쪽 위에서)")]
    public Rect frameInner = new(70f, 170f, 548f, 458f);
    [Tooltip("열었을 때 액자 너비 (캔버스 픽셀). 높이는 그림 비율대로")]
    public float openFrameWidth = 750f;
    [Tooltip("닫혀 있을 때 액자의 최소 배율 (조각이 적어도 너무 작아지지 않게)")]
    public float closedMinScale = 0.2f;

    [Header("확대/축소 (열었을 때 마우스 휠)")]
    public float minZoom = 0.3f;
    public float maxZoom = 2.5f;
    [Tooltip("휠 한 칸에 몇 배씩")]
    public float zoomStep = 1.15f;

    [Header("인벤토리 창")]
    [Tooltip("목록 칸 안의 조각 크기 (조각판 칸 대비)")]
    public float pieceScale = 0.55f;
    public Color weightColor = new(1f, 1f, 1f, 0.55f);
    [Tooltip("무게 초과로 느려졌을 때 무게 글자 색")]
    public Color heavyColor = new(1f, 0.45f, 0.4f);

    [Header("참조")]
    public Canvas canvas;
    public LayoutElement board;   // 크기는 FragmentGrid가 정함 (닫힘: 모양에 맞게, 열림: openFrameWidth)
    public RectTransform viewport; // 칸이 보이는 영역 (RectMask2D로 밖은 잘림)
    public RectTransform content;  // 칸들의 부모. 확대/이동
    public RectTransform ghost;    // 들고 있는 조각 (맨 위)
    public Text boardTitle, boardFooter;
    public GameObject tray;
    public Text trayTitle, trayWeight, trayEmpty;
    public GridLayoutGroup slots;
    public Image cellTemplate, hintTemplate;
    public InventorySlotView slotTemplate;

    // 마우스 판정용 카메라 (Overlay로 바꿔도 동작)
    public Camera EventCamera => canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
}
