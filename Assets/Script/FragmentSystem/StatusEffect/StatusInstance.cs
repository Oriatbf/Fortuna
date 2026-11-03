/// <summary>적 하나에 걸린 상태이상 하나의 실행 중 값</summary>
public class StatusInstance
{
    public readonly StatusEffect def;
    public float remaining; // 남은 지속시간
    public float tickTimer; // 다음 틱까지 누적된 시간
    public int stacks;
    public int peakStacks;  // 지금까지 가장 많이 쌓인 스택 (무한 스택일 때 UI 게이지 기준)

    public StatusInstance(StatusEffect def) => this.def = def;
}
