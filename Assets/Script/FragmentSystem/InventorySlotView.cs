using UnityEngine;
using UnityEngine.UI;

/// <summary>인벤토리 목록 칸 하나 (InventoryCanvas 프리팹의 Slot Template)</summary>
public class InventorySlotView : MonoBehaviour
{
    public Image background;
    public Image ring;          // 조각 색 테두리 (들고 있으면 진하게)
    public RectTransform piece; // 조각 모양이 들어가는 자리
    public Text label;
    public Color normalColor = new(0.16f, 0.17f, 0.22f, 1f);
    public Color hoverColor = new(0.28f, 0.3f, 0.38f, 1f);

    public RectTransform Rect => (RectTransform)transform;
}
