using System;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 8;   // 최대 체력

    public int MaxHealth => maxHealth;
    public int CurrentHealth { get; private set; }

    // 치트(F2): 켜져 있으면 피해를 받지 않음
    public static bool Invincible { get; set; }

    // 체력이 바뀐 것을 알려주는 신호
    public event Action OnHealthChanged;

    private void Awake()
    {
        CurrentHealth = maxHealth;
    }

    public void IncreaseHealth(int value)
    {
        CurrentHealth += value;
        if(CurrentHealth > maxHealth)
            CurrentHealth = maxHealth;
        OnHealthChanged?.Invoke();
    }

    public void TakeDamage(int damage)
    {
        if (CurrentHealth <= 0 || Invincible) return;   // 이미 죽었거나 무적이면 무시
        AudioManager.Inst.PlaySFX("Hurt");
        CurrentHealth = CurrentHealth - damage;
        CameraFollowing.Shake(0.5f); // 맞으면 크게 흔들림
        PostProcessingManager.Inst.FlashDamage(); // 화면 가장자리가 빨갛게 번쩍
        PlayerPortrait.Hit(); // HUD 초상화가 맞는 모션
        Debug.Log($"플레이어 체력: {CurrentHealth} / {maxHealth}");
        OnHealthChanged?.Invoke();

        if (CurrentHealth <= 0) Die();
    }

    private void Die()
    {
        Debug.Log("플레이어 사망");
        EndingComic.Defeat(); // 패배 만화 → 게임 오버 창
        Destroy(gameObject);
    }
}