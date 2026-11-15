using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Condition/Key Binding")]
// 키를 눌렀을 때 발동 + 쿨타임. 조각의 trigger를 KeyPressed로 두고 이 조건을 넣으면 됨
// origin으로 날아가는 공들에서 발동할지, 플레이어 위치에서 시전할지 고름
public class KeyBindingCondition : Condition {
    [Tooltip("같은 키를 쓰는 조각은 격자판에 하나만 설치 가능 (InventoryManager)")]
    public KeyCode key = KeyCode.LeftShift;

    public string KeyName => key == KeyCode.LeftShift ? "좌 Shift" : key.ToString();
    [Tooltip("다시 쓸 수 있을 때까지 초")]
    public float cooldown = 5f;
    public CastOrigin origin = CastOrigin.Balls;

    // 조각(필드에서 생긴 복제본)마다 마지막 사용 시점. SO는 모든 조각이 공유해서 조각별로 따로 저장
    private static readonly Dictionary<FragmentData, (float time, int frame)> lastUsed = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => lastUsed.Clear(); // Domain Reload가 꺼져 있어도 플레이마다 초기화

    // NextShot: 키 입력이 아니라 "이 공이 이 조각으로 장전돼서 쏜 공인지"를 봄 (쿨타임은 장전할 때 이미 시작)
    public override bool Check(BallContext ctx) => origin == CastOrigin.NextShot
        ? ctx.armed != null && ctx.armed.Contains(ctx.fragment)
        : ctx.pressedKey == key && ctx.castOrigin == origin && IsReady(ctx.fragment);

    public override void OnActivated(BallContext ctx)
    {
        if (ctx.fragment == null || origin == CastOrigin.NextShot) return;
        // 같은 프레임에 이미 기록됐으면 그대로 (공 여러 개가 같은 키 입력으로 같이 발동하는 중)
        if (lastUsed.TryGetValue(ctx.fragment, out var used) && used.frame == Time.frameCount) return;
        lastUsed[ctx.fragment] = (Time.time, Time.frameCount);
    }

    // 쿨타임 시작 (NextShot 장전할 때)
    public void MarkUsed(FragmentData fragment) => lastUsed[fragment] = (Time.time, Time.frameCount);

    // 쿨타임이 끝났거나, 이번 프레임에 막 발동한 경우(같은 입력으로 다른 공도 발동) 사용 가능
    public bool IsReady(FragmentData fragment)
    {
        if (fragment == null || !lastUsed.TryGetValue(fragment, out var used)) return true;
        return used.frame == Time.frameCount || Time.time - used.time >= cooldown;
    }

    // 남은 쿨타임 (초). UI에 표시할 때 사용
    public float RemainingCooldown(FragmentData fragment)
    {
        if (fragment == null || !lastUsed.TryGetValue(fragment, out var used)) return 0f;
        return Mathf.Max(0f, cooldown - (Time.time - used.time));
    }
}
