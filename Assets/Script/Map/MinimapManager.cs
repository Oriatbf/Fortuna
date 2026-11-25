using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapManager : MonoBehaviour
{
    public static MinimapManager Inst;

    [Header("UI Settings")]
    public RectTransform mapContent;
    public GameObject roomIconPrefab;
    public float iconSpacing = 40f;

    [Header("Player Tracking")]
    public RectTransform playerIcon;

    private Dictionary<Vector2Int, Image> icons = new Dictionary<Vector2Int, Image>();
    private Vector2Int currentPos;

    // ★ 추가: 미니맵 아이콘 재활용 바구니 (오브젝트 풀링)
    private Queue<Image> iconPool = new Queue<Image>();

    private void Awake() { Inst = this; }

    public void ClearMap()
    {
        foreach (var img in icons.Values)
        {
            if (img != null)
            {
                img.gameObject.SetActive(false); // 화면에서 숨김
                iconPool.Enqueue(img);           // 풀에 반납
            }
        }
        icons.Clear();
    }

    public void AddRoom(Vector2Int gridPos)
    {
        if (icons.ContainsKey(gridPos)) return;

        Image img;
        GameObject iconObj;

        // 최적화: 바구니에 남은 아이콘이 있으면 꺼내 쓰고, 없으면 새로 만듦
        if (iconPool.Count > 0)
        {
            img = iconPool.Dequeue();
            iconObj = img.gameObject;
            iconObj.SetActive(true); // 다시 화면에 띄움
        }
        else
        {
            // 바구니가 비어있을 때만 새로 생성 (Instantiate 최소화!)
            iconObj = Instantiate(roomIconPrefab, mapContent);
            img = iconObj.GetComponent<Image>();
        }

        // 아이콘 위치 및 색상 세팅
        RectTransform rect = iconObj.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
        img.color = new Color(0.3f, 0.24f, 0.32f, 1f); // 안 가 본 방 
        
        icons.Add(gridPos, img);
        
        // 새로 배치된 아이콘이 플레이어 마커 밑에 깔리도록 순서 조정
        iconObj.transform.SetAsFirstSibling(); 
    }

    public void EnterRoom(Vector2Int gridPos)
    {
        if (icons.ContainsKey(currentPos)) 
            icons[currentPos].color = new Color(0.75f, 0.68f, 0.72f); // 가 본 방

        if (icons.ContainsKey(gridPos)) 
        {
            icons[gridPos].color = UITheme.Crimson; // 지금 방
            currentPos = gridPos;
            
            Vector2 targetPos = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
            if (playerIcon != null)
            {
                playerIcon.anchoredPosition = targetPos;
                playerIcon.SetAsLastSibling(); 
            }

            if (mapContent != null)
            {
                mapContent.anchoredPosition = -targetPos;
            }
        }
    }
}