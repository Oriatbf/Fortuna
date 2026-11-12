using System;
using UnityEngine;

public class GoldManager : Singleton<GoldManager>
{
    [Header("초기 자금")]
    [SerializeField] private int startingGold = 0;

    public int CurrentGold { get; private set; }

    public event Action<int> OnGoldChanged;

    private void Start()
    {
        CurrentGold = startingGold;
        OnGoldChanged?.Invoke(CurrentGold); 
    }

  
    /// 사용법: GoldManager.Inst.AddGold(100);
    
    public void AddGold(int amount)
    {
        if (amount <= 0) return;
        
        CurrentGold += amount;
        OnGoldChanged?.Invoke(CurrentGold); 
    }

    
    /// 반환값: 구매 성공 시 true, 돈이 부족하면 false
    /// 사용법: if (GoldManager.Inst.UseGold(50)) { 구매 로직 }
    
    public bool UseGold(int amount)
    {
        if (amount <= 0 || CurrentGold < amount) 
        {
            Debug.Log("골드가 부족합니다!");
            return false; 
        }
        
        CurrentGold -= amount;
        OnGoldChanged?.Invoke(CurrentGold); 
        return true;
    }

    /// 구매 전 단순히 돈이 충분한지 확인할 때 사용
  
    public bool HasEnoughGold(int amount)
    {
        return CurrentGold >= amount;
    }
}