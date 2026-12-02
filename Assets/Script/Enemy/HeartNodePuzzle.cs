using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// HeartNode 순서 퍼즐 (보스 루트에 붙임, BossVeinSleep과 함께)
// 규칙
// - 맵에 있는 HeartNode(1번 ~ n번)를 번호 순서대로 전부 터뜨리면 성공 → 보스가 깨어남
// - 발사 횟수는 상관없음 (여러 번에 나눠서 터뜨려도 됨)
// - 순서가 아닌 HeartNode도 터뜨릴 수는 있음. 하지만 그러면 터져 있던 HeartNode가 전부 다시 살아나고 1번부터 다시
// - 모두 터지면 Solved 이벤트 → BossVeinSleep이 보스를 깨움
public class HeartNodePuzzle : MonoBehaviour
{
    [Header("HeartNode 찾기")]
    [Tooltip("비워두면 자동으로 찾음: 먼저 보스의 자식에서, 없으면 맵(씬) 전체에서 (Search Radius가 0보다 크면 보스 주변 그 거리 안에서만)")]
    [SerializeField] private List<HeartNode> nodes = new List<HeartNode>();
    [SerializeField] private float searchRadius = 0f;

    [Header("순서를 어겼을 때")]
    [Tooltip("순서를 어긴 HeartNode가 터지는 모습을 보여 준 뒤 이 시간(초) 후 전부 다시 살아남. 터지는 애니메이션 길이보다 길게")]
    [SerializeField] private float respawnDelay = 1.3f;
    [SerializeField] private float respawnStagger = 0.12f;  // 여러 개가 살아날 때 하나씩 시간차(초)

    [Header("소리 (AudioLoader 이름, 비우면 소리 없음)")]
    [SerializeField] private string failSfx = "";
    [SerializeField] private string successSfx = "";
    [SerializeField, Range(0f, 4f)] private float volume = 1f;

    [Header("디버그")]
    [SerializeField] private bool log = true;

    public event System.Action Solved;
    public bool IsSolved { get; private set; }
    public int Count => sorted.Count;

    private readonly List<HeartNode> sorted = new List<HeartNode>();
    private int next;            // 다음에 터뜨려야 할 순번(0부터)
    private bool collected;

    // HeartNode를 모아 번호순으로 정렬. 찾은 개수를 돌려줌 (BossVeinSleep이 Start에서 부름)
    public int Collect()
    {
        if (collected) return sorted.Count;
        collected = true;

        List<HeartNode> found = nodes.Where(n => n != null).ToList();
        if (found.Count == 0) found = GetComponentsInChildren<HeartNode>(true).ToList();
        if (found.Count == 0)
        {
            Vector3 c = Flat(transform.position);
            found = FindObjectsByType<HeartNode>(FindObjectsSortMode.None)
                .Where(n => searchRadius <= 0f || Vector3.Distance(Flat(n.transform.position), c) <= searchRadius).ToList();
        }

        sorted.Clear();
        sorted.AddRange(found.OrderBy(n => n.Order));
        for (int i = 1; i < sorted.Count; i++)
            if (sorted[i].Order == sorted[i - 1].Order)
                Debug.LogWarning($"[HeartNodePuzzle] 번호 {sorted[i].Order}가 겹쳐요: {sorted[i - 1].name}, {sorted[i].name}", this);

        foreach (HeartNode n in sorted) n.Puzzle = this;
        next = 0;
        RefreshNext();
        if (log) Debug.Log($"[HeartNodePuzzle] HeartNode {sorted.Count}개: " + string.Join(" → ", sorted.Select(n => $"{n.Order}({n.name})")), this);
        return sorted.Count;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void Start() => Collect();

    // HeartNode가 공에 맞았을 때 (HeartNode.OnBallHit에서 부름)
    public void OnNodeHit(HeartNode node)
    {
        Collect();
        if (IsSolved || node.IsBroken || node.IsRespawning || next >= sorted.Count) return;

        bool inOrder = node == sorted[next];
        node.Break();   // 순서가 맞든 틀리든 일단 터짐

        if (inOrder)
        {
            next++;
            if (log) Debug.Log($"[HeartNodePuzzle] {node.Order}번 터짐 ({next}/{sorted.Count})", this);
            if (next >= sorted.Count)
            {
                IsSolved = true;
                RefreshNext();
                PlaySfx(successSfx);
                if (log) Debug.Log("[HeartNodePuzzle] 모두 터짐! 보스가 깨어납니다.", this);
                Solved?.Invoke();
                return;
            }
            RefreshNext();
            return;
        }

        // 순서를 어김 → 터진 HeartNode 전부 다시 살아남
        if (log) Debug.Log($"[HeartNodePuzzle] 순서 어김: {node.Order}번을 터뜨림 (지금 차례: {sorted[next].Order}번). 전부 다시 살아납니다.", this);
        ReviveAll();
    }

    // 터져 있는 HeartNode를 모두 다시 살리고 1번부터 다시
    private void ReviveAll()
    {
        int k = 0;
        foreach (HeartNode n in sorted)
            if (n.IsBroken && !n.IsRespawning) n.Respawn(respawnDelay + (k++) * respawnStagger);
        next = 0;
        RefreshNext();
        PlaySfx(failSfx);
    }

    private void RefreshNext()
    {
        for (int i = 0; i < sorted.Count; i++)
            sorted[i].SetNext(!IsSolved && i == next);
    }

    private void PlaySfx(string sfx)
    {
        if (string.IsNullOrEmpty(sfx) || volume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, 1f, volume);
    }
}
