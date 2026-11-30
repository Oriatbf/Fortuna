using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MinimapManager : MonoBehaviour
{
    public static MinimapManager Inst;

    [Header("UI Settings")]
    public RectTransform mapContent;
    public GameObject roomIconPrefab;

    [Tooltip("미니맵 방 아이콘 사이의 간격")]
    public float iconSpacing = 65f;

    [Tooltip("미니맵 테두리 안쪽으로 아이콘을 잘라낼 여백 (테두리 두께만큼 설정)")]
    public float clipPadding = 6f;

    [Header("방 상태별 색상")]
    public Color unvisitedBgColor = new Color(0.3f, 0.24f, 0.32f, 1f);
    public Color currentBgColor = new Color(0.85f, 0.15f, 0.25f, 1f);
    public Color clearedBgColor = Color.black;
    public Color clearedIconColor = new Color(0.45f, 0.45f, 0.48f, 1f);

    [Header("방 타입별 아이콘 (비워두면 해당 방은 아이콘 미표시)")]
    public Sprite startRoomIcon;
    public Sprite combatRoomIcon;
    public Sprite shopRoomIcon;
    public Sprite bossRoomIcon;

    [Tooltip("미니맵 방 칸 크기 대비 내부 아이콘 비율")]
    [Range(0.2f, 1f)]
    public float innerIconRatio = 0.7f;

    [Header("Player Tracking (미사용 시 비워두세요)")]
    public RectTransform playerIcon;

    private readonly Dictionary<Vector2Int, Image> icons = new Dictionary<Vector2Int, Image>();
    private readonly Dictionary<Image, Image> innerIcons = new Dictionary<Image, Image>();
    private readonly HashSet<Vector2Int> clearedRooms = new HashSet<Vector2Int>();
    private Vector2Int currentPos;

    private readonly Queue<Image> iconPool = new Queue<Image>();

    private void Awake()
    {
        Inst = this;

        if (playerIcon != null)
            playerIcon.gameObject.SetActive(false);

        SetupViewportMask();
    }

    private void SetupViewportMask()
    {
        if (mapContent == null || mapContent.parent == null) return;

        RectTransform viewport = mapContent.parent as RectTransform;
        if (viewport == null) return;

        RectMask2D mask = viewport.GetComponent<RectMask2D>();
        if (mask == null)
            mask = viewport.gameObject.AddComponent<RectMask2D>();

        mask.padding = new Vector4(clipPadding, clipPadding, clipPadding, clipPadding);

        foreach (Transform sibling in viewport)
        {
            if (sibling == mapContent) continue;
            string lower = sibling.name.ToLower();
            if (lower.Contains("frame") || lower.Contains("border") || lower.Contains("outline"))
            {
                sibling.SetAsLastSibling();
            }
        }
    }

    public void ClearMap()
    {
        foreach (var img in icons.Values)
        {
            if (img != null)
            {
                img.gameObject.SetActive(false);
                iconPool.Enqueue(img);
            }
        }
        icons.Clear();
        clearedRooms.Clear();
    }

    public void AddRoom(Vector2Int gridPos, RoomType roomType = RoomType.Combat)
    {
        if (icons.ContainsKey(gridPos)) return;

        Image img;
        GameObject iconObj;

        if (iconPool.Count > 0)
        {
            img = iconPool.Dequeue();
            iconObj = img.gameObject;
            iconObj.SetActive(true);
        }
        else
        {
            iconObj = Instantiate(roomIconPrefab, mapContent);
            img = iconObj.GetComponent<Image>();
        }

        RectTransform rect = iconObj.GetComponent<RectTransform>();
        rect.anchoredPosition = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
        img.color = unvisitedBgColor;

        ApplyRoomTypeIcon(img, iconObj, roomType);

        icons.Add(gridPos, img);
        iconObj.transform.SetAsFirstSibling();
    }

    private void ApplyRoomTypeIcon(Image bgImage, GameObject iconObj, RoomType roomType)
    {
        if (!innerIcons.TryGetValue(bgImage, out Image typeImg) || typeImg == null)
        {
            Transform existing = iconObj.transform.Find("TypeIcon");
            if (existing != null)
            {
                typeImg = existing.GetComponent<Image>();
            }
            else
            {
                GameObject typeObj = new GameObject("TypeIcon");
                typeObj.transform.SetParent(iconObj.transform, false);

                typeImg = typeObj.AddComponent<Image>();
                typeImg.raycastTarget = false;
                typeImg.preserveAspect = true;
            }

            innerIcons[bgImage] = typeImg;
        }

        float margin = (1f - innerIconRatio) * 0.5f;
        RectTransform typeRect = typeImg.rectTransform;
        typeRect.anchorMin = new Vector2(margin, margin);
        typeRect.anchorMax = new Vector2(1f - margin, 1f - margin);
        typeRect.offsetMin = Vector2.zero;
        typeRect.offsetMax = Vector2.zero;

        Sprite targetSprite = GetSpriteByRoomType(roomType);
        if (targetSprite != null)
        {
            typeImg.sprite = targetSprite;
            typeImg.color = Color.white;
            typeImg.gameObject.SetActive(true);
        }
        else
        {
            typeImg.gameObject.SetActive(false);
        }
    }

    private Sprite GetSpriteByRoomType(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Start => startRoomIcon,
            RoomType.Combat => combatRoomIcon,
            RoomType.Shop => shopRoomIcon,
            RoomType.End => bossRoomIcon,
            _ => null
        };
    }

    public void MarkRoomCleared(Vector2Int gridPos)
    {
        clearedRooms.Add(gridPos);
        ApplyClearedVisual(gridPos);
    }

    private void ApplyClearedVisual(Vector2Int gridPos)
    {
        if (!icons.TryGetValue(gridPos, out Image bgImg) || bgImg == null) return;

        bgImg.color = clearedBgColor;
        if (innerIcons.TryGetValue(bgImg, out Image typeImg) && typeImg != null)
        {
            typeImg.color = clearedIconColor;
        }
    }

    public void EnterRoom(Vector2Int gridPos)
    {
        if (currentPos != gridPos && icons.ContainsKey(currentPos))
        {
            clearedRooms.Add(currentPos);
            ApplyClearedVisual(currentPos);
        }

        if (icons.ContainsKey(gridPos))
        {
            currentPos = gridPos;

            if (clearedRooms.Contains(gridPos))
            {
                ApplyClearedVisual(gridPos);
            }
            else
            {
                icons[gridPos].color = currentBgColor;
                if (innerIcons.TryGetValue(icons[gridPos], out Image typeImg) && typeImg != null)
                    typeImg.color = Color.white;
            }

            Vector2 targetPos = new Vector2(gridPos.x * iconSpacing, gridPos.y * iconSpacing);
            if (mapContent != null)
            {
                mapContent.anchoredPosition = -targetPos;
            }
        }
    }
}