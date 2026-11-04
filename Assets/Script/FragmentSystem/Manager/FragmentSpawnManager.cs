using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 조각 생성 매니저 (FragmentSpawnManager.Inst로 접근).
/// Space를 누르면 필드에 조각이 나오고, 플레이어가 닿으면 InventoryManager로 들어간다.
/// </summary>
public class FragmentSpawnManager : Singleton<FragmentSpawnManager>
{

    private readonly string FragmentDataPath = "Fragments";
    [SerializeField]private List<FragmentData> fragmentDatas = new List<FragmentData>();
    
    [Header("조각 생성 (Space)")]
    [SerializeField] private Vector2 fragmentSpawnPos = Vector2.zero;
    [SerializeField] private float fragmentSpawnSpread = 3f;     // 생성 위치 랜덤 반경
    [SerializeField] private float fragmentScale = 0.3f;         // 필드 조각 크기 (격자판 칸 크기와 같게)

    [Header("먹기")]
    [SerializeField] private float pickupRadius = 0.5f;          // 트리거 반지름 (월드 단위). 플레이어가 이 안에 닿으면 먹음

    void Start()
    {
        GetAllFragments();
    }

    void Update()
    {
      if(Input.GetKeyDown(KeyCode.Space))SpawnRandomFragment();
    }

    private void GetAllFragments()//모든 조각 가져오기 
    {
        fragmentDatas = Resources.LoadAll<FragmentData>(FragmentDataPath).ToList();
    }

    private void SpawnRandomFragment()  
    {
        var random = UnityEngine.Random.Range(0, fragmentDatas.Count);
        SpawnFragment(fragmentDatas[random]);
        
    }

    /// <summary>필드에 조각 생성. template를 비우면 Inspector의 fragmentTemplate 사용</summary>
    public void SpawnFragment(FragmentData fragData )
    {
        var data = FragmentData.CreateFrom(fragData );

        var fragmentObj = new GameObject(data.displayName);
        fragmentObj.transform.position = fragmentSpawnPos + Random.insideUnitCircle * fragmentSpawnSpread;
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
        foreach (var c in data.cells) // GetCell이 지나간 순서대로 나옴
        {
            var cell = Instantiate(InventoryManager.Inst.CellPrefab, fragmentObj.transform);
            // 3x3의 가운데 칸이 조각 중심, y는 CircleGrid처럼 아래로 증가
            cell.transform.localPosition = new Vector3(c.x - 1, -(c.y - 1), 0f) * step;
            cell.color = data.color;
          
        }
    }
}
