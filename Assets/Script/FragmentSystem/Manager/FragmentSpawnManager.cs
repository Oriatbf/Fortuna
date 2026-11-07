using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조각 생성 매니저 (FragmentSpawnManager.Inst로 접근).
/// Space를 누르면 필드에 조각이 나오고, 플레이어가 닿으면 InventoryManager로 들어간다.
/// </summary>
public class FragmentSpawnManager : Singleton<FragmentSpawnManager>
{
    [Header("조각 생성 (Space)")]
    [SerializeField] private FragmentData fragmentTemplate;      // Ability/Test 같은 SO. trigger/condition/effect를 가져옴
    [SerializeField] private int fragmentCellCount = 4;          // GetCell에 넘길 칸 수 (1~9)
    [SerializeField] private Vector2 fragmentSpawnPos = Vector2.zero;
    [SerializeField] private float fragmentSpawnSpread = 3f;     // 생성 위치 랜덤 반경
    [SerializeField] private float fragmentScale = 0.3f;         // 필드 조각 크기 (격자판 칸 크기와 같게)
    [SerializeField] private float cellAppearDelay = 0.08f;      // 칸이 하나씩 나오는 간격

    [Header("먹기")]
    [SerializeField] private Transform player;                   // 비우면 씬에서 T_Player를 찾음
    [SerializeField] private float pickupRadius = 0.5f;          // 이 거리 안에 들어가면 먹음

    private readonly List<(GameObject view, FragmentData data)> _fieldFragments = new();

    void Start()
    {
        if (player == null)
        {
            var p = FindAnyObjectByType<PlayerHealth>();
            if (p != null) player = p.transform;
        }
    }

    void Update()
    {
        // 인벤토리/디버그 콘솔이 열려 있으면 생성/먹기 안 함 (플레이어도 멈춰 있음)
        if (InventoryManager.Inst.IsOpen || T_DebugConsole.IsOpen) return;

        PickupFragments();
        if (Input.GetKeyDown(KeyCode.Space)) SpawnFragment();
    }

    /// <summary>필드에 조각 생성. template를 비우면 Inspector의 fragmentTemplate 사용</summary>
    public void SpawnFragment(FragmentData template = null)
    {
        var data = FragmentData.CreateFrom(template != null ? template : fragmentTemplate, fragmentCellCount);

        var view = new GameObject(data.displayName);
        view.transform.position = fragmentSpawnPos + Random.insideUnitCircle * fragmentSpawnSpread;
        view.transform.localScale = Vector3.one * fragmentScale;
        _fieldFragments.Add((view, data));
        StartCoroutine(BuildFragment(view, data));
    }

    IEnumerator BuildFragment(GameObject view, FragmentData data)
    {
        const float step = 1.05f; // 칸 사이 간격
        foreach (var c in data.cells) // GetCell이 지나간 순서대로 나옴
        {
            if (view == null) yield break; // 다 나오기 전에 먹힘
            var cell = Instantiate(InventoryManager.Inst.CellPrefab, view.transform);
            // 3x3의 가운데 칸이 조각 중심, y는 CircleGrid처럼 아래로 증가
            cell.transform.localPosition = new Vector3(c.x - 1, -(c.y - 1), 0f) * step;
            cell.color = data.color;
            yield return new WaitForSeconds(cellAppearDelay);
        }
    }

    void PickupFragments()
    {
        if (player == null) return;
        for (int i = _fieldFragments.Count - 1; i >= 0; i--)
        {
            var (view, data) = _fieldFragments[i];
            if (Vector2.Distance(player.position, view.transform.position) > pickupRadius) continue;
            InventoryManager.Inst.Add(data);
            Destroy(view);
            _fieldFragments.RemoveAt(i);
        }
    }
}
