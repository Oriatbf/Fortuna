using UnityEngine;

// 탱커형 적: 공의 콤보가 낮으면 공격을 막아냄 (적 루트에 EnemyHealth와 함께 붙임)
// - 콤보를 충분히 쌓은 공만 피해를 줌 → 다른 곳에서 콤보를 쌓은 뒤 마지막에 때려야 함
// - 판정은 Ball.cs의 StrikeTarget에서 함 (공이 직접 때리는 타격, 부메랑으로 돌아오며 때리는 타격 포함)
// - 판정에 쓰는 콤보 = 이번 타격 '직전'의 콤보 (데미지 계산과 같은 기준)
[RequireComponent(typeof(EnemyHealth))]
public class ComboArmor : MonoBehaviour
{
    [Header("막는 조건")]
    [Tooltip("공의 콤보가 이 값 이하면 막음 (5면 콤보 0~5의 공격을 막고, 6부터 피해를 받음)")]
    [SerializeField, Min(0)] private int blockUpToCombo = 5;
    [Tooltip("막았을 때 공의 콤보가 오르는 양. 0이면 안 오름 (탱커만 맞혀서는 콤보를 쌓을 수 없음 → 다른 곳에서 쌓아 와야 함). 1이면 벽과 같음")]
    [SerializeField, Min(0)] private int comboGainOnBlock = 0;

    [Header("막았을 때 연출")]
    [Tooltip("막을 때 재생할 Animator 상태 이름 (방패로 막는 애니메이션). 이 상태에서 Move로 돌아가는 전환(Has Exit Time)을 만들어 둘 것. 비우거나 상태가 없으면 피격 모션(Hit)을 대신 재생")]
    [SerializeField] private string blockStateName = "KnightBlock";
    [SerializeField] private float blockAnimCooldown = 0.35f;   // 막는 모션을 너무 자주 처음부터 다시 틀지 않게(초)
    [SerializeField] private string blockText = "막음!";
    [SerializeField] private Color blockTextColor = new Color(0.75f, 0.85f, 1f);
    [SerializeField] private float textHeight = 1.5f;              // 머리 위 높이
    [SerializeField] private string blockSfx = "";                 // 막는 소리 (AudioLoader 이름, 비우면 없음)
    [SerializeField, Range(0f, 4f)] private float blockVolume = 1f;
    [SerializeField] private float popupCooldown = 0.2f;           // 글자가 너무 자주 뜨지 않게(초)

    private EnemyHealth health;
    private EnemyAnimation anim;
    private Animator animator;
    private float nextBlockAnimTime;
    private float nextPopupTime;

    public int BlockUpToCombo => blockUpToCombo;
    public int ComboGainOnBlock => comboGainOnBlock;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        anim = GetComponent<EnemyAnimation>();
        animator = GetComponentInChildren<Animator>();
    }

    private void PlayBlockAnim()
    {
        if (Time.time < nextBlockAnimTime) return;
        nextBlockAnimTime = Time.time + blockAnimCooldown;
        if (animator != null && !string.IsNullOrEmpty(blockStateName) &&
            animator.HasState(0, Animator.StringToHash(blockStateName)))
            animator.Play(blockStateName, 0, 0f);
        else if (anim != null)
            anim.PlayHit();
    }

    // Ball이 때리기 직전에 물어봄: 이 콤보의 공격을 막는지
    public bool Blocks(int combo)
    {
        if (!enabled || health == null || health.IsDead) return false;
        return combo <= blockUpToCombo;
    }

    // 막았을 때 Ball이 부름
    public void OnBlocked(int combo)
    {
        PlayBlockAnim();
        if (Time.time < nextPopupTime) return;
        nextPopupTime = Time.time + popupCooldown;

        if (!string.IsNullOrEmpty(blockText))
            EnemyHealth.Popup(blockText, transform.position + Vector3.up * textHeight, blockTextColor);
        if (!string.IsNullOrEmpty(blockSfx) && blockVolume > 0f)
            AudioManager.Inst.PlaySFX(blockSfx, 1f, blockVolume);
    }
}
