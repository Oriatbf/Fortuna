using UnityEngine;

// 상태이상 설정값 (화상/독/얼음마다 에셋 하나).
// 남은 시간/스택 같은 실행 중 값은 여기 두지 말고 StatusInstance에 둔다 (SO는 모든 적이 공유).
public abstract class StatusEffect : ScriptableObject
{
    public string displayName;          // 로그/디버프 UI 표시용
    public Sprite icon;                 // 적 아래 디버프 UI 아이콘 (비우면 이름 첫 글자로 표시)
    public Color color = Color.white;   // 틱 데미지 숫자 색 (아이콘 없을 때 글자 색)
    [Tooltip("걸린 적 몸에 보이는 효과 (불꽃/거품/얼음). None이면 아이콘만")]
    public StatusVisual visual;
    public float duration = 3f;
    public float tickInterval = 1f;   // 0이면 틱 없음 (얼음처럼)
    public int maxStacks = 5;
    [Tooltip("켜면 maxStacks 무시하고 스택이 끝없이 쌓임")]
    public bool unlimitedStacks;

    public int StackCap => unlimitedStacks ? int.MaxValue : maxStacks;
    [Tooltip("끄면 duration초 동안 유지 (화상). 켜면 duration 무시하고 틱마다 스택이 절반(내림)으로 줄다가 0이 되면 끝남 (독)")]
    public bool stackIsDuration;

    // 걸려 있는 동안 적 이동속도 배율 (StatusHolder.SpeedMultiplier에서 곱해짐)
    // SO는 모든 적이 공유하니까 값을 저장하지 말고, 그 적의 스택(s)으로 매번 계산해서 돌려줌
    public virtual float GetSpeedMultiplier(StatusInstance s) => 1f;

    public virtual void OnApply(EnemyHealth target, StatusInstance s) { }
    public virtual void OnTick(EnemyHealth target, StatusInstance s) { }        //tickInterval 마다
    public virtual void OnExpire(EnemyHealth target, StatusInstance s) { }      //끝 날 때 
}
