/// <summary>적 하나에 걸린 상태이상 하나의 실행 중 값</summary>
public class StatusInstance
{
    public readonly StatusEffect def;
    public float remaining; // 남은 지속시간
    public float tickTimer; // 다음 틱까지 누적된 시간
    public int stacks;

    public StatusInstance(StatusEffect def) => this.def = def;
}
