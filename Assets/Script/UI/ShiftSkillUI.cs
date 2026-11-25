using UnityEngine;
using UnityEngine.UI;

// 왼쪽 아래: 격자판에 설치한 좌 Shift 스킬 칸 + 쿨타임 (Prefabs/HeartCanvas의 ShiftSkill)
// 쓰고 나면 칸 전체를 덮은 검은 덮개가 위에서부터 내려가며 걷힘 (디버프 아이콘처럼). 스킬이 없으면 숨김
public class ShiftSkillUI : MonoBehaviour
{
    [SerializeField] private KeyCode key = KeyCode.LeftShift;
    [SerializeField] private GameObject slot;     // 스킬 없으면 꺼짐 (이 스크립트가 붙은 오브젝트는 계속 켜져 있어야 Update가 돎)
    [SerializeField] private Image icon;          // 조각 색으로 칠함
    [Tooltip("Filled / Vertical / Bottom. 남은 쿨타임 비율만큼 덮음")]
    [SerializeField] private Image cooldownCover;
    [SerializeField] private Text timeText;       // 남은 초
    [SerializeField] private Text nameText;       // 조각 이름

    private InventoryManager inventory;

    private void Start()
    {
        inventory = FindAnyObjectByType<InventoryManager>(); // Inst는 없으면 매 프레임 에러를 찍어서 직접 찾음
        slot.SetActive(false);
    }

    private void Update()
    {
        KeyBindingCondition skill = null;
        FragmentData data = inventory != null ? inventory.PlacedKeySkill(key, out skill) : null;
        slot.SetActive(data != null);
        if (data == null) return;

        icon.color = data.color;
        bool armed = inventory.IsArmed(data); // 다음 공에 부여하는 스킬: 장전됨 표시
        nameText.text = armed ? $"{data.displayName}  다음 발사 시" : data.displayName;
        nameText.color = armed ? UITheme.Gold : UITheme.Text;
        float left = skill.RemainingCooldown(data);
        cooldownCover.fillAmount = skill.cooldown > 0f ? left / skill.cooldown : 0f;
        timeText.text = left <= 0f ? "" : left < 1f ? left.ToString("0.0") : Mathf.CeilToInt(left).ToString();
    }
}
