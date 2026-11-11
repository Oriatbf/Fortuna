using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapManager : MonoBehaviour
{
    public static MinimapManager Inst;

    [Header("UI Settings")]
    public RectTransform mapContent;   // 새로 만든 도화지 (방 아이콘들의 부모)
    public GameObject roomIconPrefab;
    public float iconSpacing = 40f;

    [Header("Player Tracking")]
    public RectTransform playerIcon;   // 새로 만든 플레이어 마커

    private Dictionary<Vector2Int, Image> icons = new Dictionary<Vector2Int, Image>();
    private Vector2Int currentPos;

    private void Awake() { Inst = this; }

    public void ClearMap()
    {
        foreach (Transform child in mapContent) 
        {
            // 플레이어 마커는 지워지면 안 되므로 예외 처리
            if (child != playerIcon) Destroy(child.gameObject);
        }
        icons.Clear();
    }

    public void AddRoom(Vector2Int gridPos)
    {
        if (icons.ContainsKey(gridPos)) return;

        GameObject iconObj = Instantiate(roomIconPrefab, mapContent);
        RectTransform rect = iconObj.GetComponent<RectTransform>();
        
        rect.anchoredPosition = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
        
        Image img = iconObj.GetComponent<Image>();
        img.color = new Color(0.3f, 0.3f, 0.3f, 1f); // 안 가본 방 (어두운 색)
        
        icons.Add(gridPos, img);
        
        // 새로 생성된 방 아이콘을 무조건 플레이어 아이콘보다 뒤에 그려지도록 순서 변경
        iconObj.transform.SetAsFirstSibling(); 
    }

    public void EnterRoom(Vector2Int gridPos)
    {
        // 1. 이전 방 색상을 하얀색(방문 완료)으로 변경
        if (icons.ContainsKey(currentPos)) 
            icons[currentPos].color = Color.white;

        // 2. 현재 방 색상 변경
        if (icons.ContainsKey(gridPos)) 
        {
            icons[gridPos].color = new Color(0.8f, 1f, 0.8f); // 옅은 연두색 등 원하는 색으로!
            currentPos = gridPos;
            
            // 3. 플레이어 마커를 현재 방 UI 위치로 텔레포트
            Vector2 targetPos = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
            if (playerIcon != null)
            {
                playerIcon.anchoredPosition = targetPos;
                playerIcon.SetAsLastSibling(); // 마커가 무조건 맨 위에 보이게
            }

            // 4. (핵심) 맵 전체를 움직여서 현재 위치를 미니맵 정중앙에 고정!
            if (mapContent != null)
            {
                mapContent.anchoredPosition = -targetPos;
            }
        }
    }
}