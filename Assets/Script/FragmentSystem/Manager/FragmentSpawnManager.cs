using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 조각 생성 매니저 (FragmentSpawnManager.Inst로 접근).
/// Space를 누르면 필드에 조각이 나오고, 플레이어가 닿으면 InventoryManager로 들어간다.
/// </summary>
public class FragmentSpawnManager : Singleton<FragmentSpawnManager>
{
    [Serializable]
    public struct RarityRatio
    {
        public Rarity rarity;
        public int ratio;
    }
    [Serializable]
    public struct FragmentValueRatio
    {
        public Rarity valueRarity;
        public int ratio;
    }
    
    
    
    private readonly string FragmentDataPath = "Fragments";
    private List<FragmentData> fragmentDatas = new List<FragmentData>();
    
    [SerializeField] private List<FragmentValueRatio> fragmentValueRatios = new List<FragmentValueRatio>();
    [SerializeField] private List<RarityRatio> rarityRatios = new List<RarityRatio>();
    
    [Header("조각 생성 (Space)")]
    [SerializeField] private float fragmentSpawnSpread = 3f;     // 생성 위치 랜덤 반경
    [SerializeField] private float fragmentScale = 0.3f;         // 필드 조각 크기 (격자판 칸 크기와 같게)

    [Header("먹기")]
    [SerializeField] private float pickupRadius = 0.5f;          // 트리거 반지름 (월드 단위). 플레이어가 이 안에 닿으면 먹음

    void Start()
    {
        if (fragmentValueRatios.Count == 0)
        {
            fragmentValueRatios.Add(new FragmentValueRatio() { valueRarity = Rarity.Common, ratio = 50});
            fragmentValueRatios.Add(new FragmentValueRatio() { valueRarity = Rarity.Rare, ratio = 30});
            fragmentValueRatios.Add(new FragmentValueRatio() { valueRarity = Rarity.Epic, ratio = 15});
            fragmentValueRatios.Add(new FragmentValueRatio() { valueRarity = Rarity.Legendary, ratio = 5});
        }

        if (rarityRatios.Count == 0)
        {
            rarityRatios.Add(new RarityRatio() { rarity = Rarity.Common, ratio = 50});
            rarityRatios.Add(new RarityRatio() { rarity = Rarity.Rare, ratio = 30});
            rarityRatios.Add(new RarityRatio() { rarity = Rarity.Epic, ratio = 15});
            rarityRatios.Add(new RarityRatio() { rarity = Rarity.Legendary, ratio = 5});
            
        }
        GetAllFragments();
        RelocationRatio();
    }

    private void RelocationRatio()  //확률 재배치
    {
        int sum = 0;
        
        for (int i = 0; i < fragmentValueRatios.Count; i++)
        {
            var r = fragmentValueRatios[i];
            sum += r.ratio;
            r.ratio = sum;
            fragmentValueRatios[i] = r;
        }
        
        if(sum != 100)Debug.LogError("확률이 이상함");

        sum = 0;
        for (int i = 0; i < rarityRatios.Count; i++)
        {
            var r = rarityRatios[i];
            sum += r.ratio;
            r.ratio = sum;
            rarityRatios[i] = r;
        }
        if(sum != 100)Debug.LogError("확률이 이상함");
    }



    private void GetAllFragments()//모든 조각 가져오기 
    {
        fragmentDatas = Resources.LoadAll<FragmentData>(FragmentDataPath).ToList();
    }

    public void SpawnRandomFragment(Vector2 targetPos)
    {
        // 두 등급을 각자 다른 난수로 뽑음 (같은 난수를 쓰면 가치 등급과 효과 등급이 항상 같은 단계로 묶여 나옴)
        Rarity fragmentValueRarity = Roll(fragmentValueRatios.Select(r => (r.valueRarity, r.ratio)));
        Rarity rarity = Roll(rarityRatios.Select(r => (r.rarity, r.ratio)));

        var targetList = fragmentDatas.FindAll(x => x.rarity == rarity && x.fragmentValueRarity == fragmentValueRarity);
        if (targetList.Count == 0) // 뽑힌 등급의 조각이 없으면 전체에서 뽑음 (빈 목록에서 꺼내면 에러)
        {
            Debug.LogWarning($"[FragmentSpawn] 가치 {fragmentValueRarity} / 등급 {rarity} 조각이 없어서 전체에서 뽑음");
            targetList = fragmentDatas;
        }
        if (targetList.Count == 0)
        {
            Debug.LogError($"[FragmentSpawn] Resources/{FragmentDataPath}에 조각이 하나도 없음");
            return;
        }

        SpawnFragment(targetList[Random.Range(0, targetList.Count)], targetPos);
    }

    // 누적 확률표(RelocationRatio로 누적된 값)에서 1~100 난수로 하나 뽑기
    private static Rarity Roll(IEnumerable<(Rarity rarity, int ratio)> cumulative)
    {
        int rand = Random.Range(1, 100 + 1);
        foreach (var (r, ratio) in cumulative)
            if (rand <= ratio) return r;
        return Rarity.Common; // 표가 비었거나 합이 100보다 작을 때
    }

    /// <summary>필드에 조각 생성. template를 비우면 Inspector의 fragmentTemplate 사용</summary>
    public void SpawnFragment(FragmentData fragData ,Vector2 targetPos,bool randomPop = false)
    {
        var data = FragmentData.CreateFrom(fragData );

        var fragmentObj = new GameObject(data.displayName);
        
        if(randomPop)fragmentObj.transform.position = targetPos + Random.insideUnitCircle * fragmentSpawnSpread;
        else fragmentObj.transform.position = targetPos;
        
        fragmentObj.transform.localScale = Vector3.one * fragmentScale;
        BuildFragment(fragmentObj, data);

        // 플레이어가 닿으면 FieldFragment가 알아서 인벤토리에 넣고 사라짐 (따로 목록 저장 X)
        // Ignore Raycast 레이어: 공(Ball)의 Default 적 판정에 걸려서 튕기지 않게
        fragmentObj.layer = LayerMask.NameToLayer("Ignore Raycast");
        var trigger = fragmentObj.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = pickupRadius / fragmentScale; // 오브젝트 스케일만큼 나눠서 월드 크기를 pickupRadius로
        fragmentObj.AddComponent<FieldFragment>().data = data;
    }

    void BuildFragment(GameObject fragmentObj, FragmentData data)
    {
        const float step = 1.05f; // 칸 사이 간격
        Vector2 center = data.CellCenter; // 3x3 가운데가 아니라 실제 모양의 가운데
        foreach (var c in data.cells) // GetCell이 지나간 순서대로 나옴
        {
            var cell = Instantiate(InventoryManager.Inst.CellPrefab, fragmentObj.transform);
            // 모양의 가운데가 조각 오브젝트 위치(=먹기 트리거 중심), y는 CircleGrid처럼 아래로 증가
            cell.transform.localPosition = new Vector3(c.x - center.x, -(c.y - center.y), 0f) * step;
            cell.color = data.color;
          
        }
    }
}
