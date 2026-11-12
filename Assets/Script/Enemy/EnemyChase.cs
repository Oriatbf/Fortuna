using System.Collections.Generic;
using UnityEngine;

// 적이 플레이어를 쫒아가는 스크립트. 벽에 부딪히면 벽 면을 따라 미끄러지면서 계속 쫓아간다.
[RequireComponent(typeof(Rigidbody2D))]
public class EnemyChase : MonoBehaviour
{
    [Header("이동")]
    [SerializeField] private float moveSpeed = 2.5f;     // 이동 속도
    [SerializeField] private float stopDistance = 0.1f;  // 이 거리 안으로 들어오면 멈춤 (떨림 방지)

    [Header("적끼리 뭉침 방지")]
    [SerializeField] private float separationRadius = 0.9f;    // 이 거리 안에 다른 적이 있으면 서로 밀어냄
    [SerializeField] private float separationStrength = 1.5f;  // 밀어내는 힘 (클수록 확실히 벌어짐, 0이면 끔)

    [Header("장애물 회피 (길찾기)")]
    [SerializeField] private LayerMask obstacleMask;           // 장애물(벽 등)이 속한 레이어
    [SerializeField] private float agentRadius = 0.45f;        // 적 몸 크기(반지름)보다 살짝 작게
    [SerializeField] private float cellSize = 0.5f;            // 길찾기 격자 한 칸의 크기
    [SerializeField] private float pathRefreshInterval = 0.3f; // 길을 다시 찾는 간격(초)
    [SerializeField] private int maxSearchNodes = 1000;        // 한 번에 탐색할 최대 칸 수

    // 길찾기에 쓰는 칸 정보
    private class Node
    {
        public Vector2Int cell;
        public Node parent;
        public float g;   // 출발점에서 여기까지 온 거리
        public float h;   // 여기서 목표까지 남은 거리(추정)
        public float F => g + h;
    }

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
    };

    // 살아 있는 모든 추적 적 목록 (서로의 위치를 알기 위해)
    private static readonly List<EnemyChase> all = new List<EnemyChase>();

    private Rigidbody2D rb;
    private Transform target;   // 쫓아갈 대상 (플레이어)
    private readonly List<Vector2> path = new List<Vector2>();   // 따라갈 경유 지점들
    private int pathIndex;
    private float nextPathTime;


    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.gravityScale = 0f;       // 중력 제거
        rb.freezeRotation = true;   // 회전 방지
        // 벽에 닿았을 때 마찰 때문에 달라붙지 않도록 마찰을 0으로
        rb.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };
    }

    private void OnEnable() { all.Add(this); }

    private void OnDisable()
    {
        all.Remove(this);
        if (rb != null) rb.linearVelocity = Vector2.zero;   // 꺼지는 순간(공격 중 등) 미끄러지지 않도록
    }

    private void Start()
    {
        // PlayerMovement 스크립트가 붙은 오브젝트를 찾아서 목표로 삼음
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) target = player.transform;
    }

    private void FixedUpdate()
    {
        // 플레이어가 없으면 멈춤
        if (target == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 pos = rb.position;
        Vector2 targetPos = target.position;
        float distance = Vector2.Distance(pos, targetPos);
        bool clear = IsClear(pos, targetPos);

        // 충분히 가깝고 사이에 장애물도 없다면 멈춤
        if (distance <= stopDistance && clear)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 moveTarget;

        if (clear)
        {
            // 장애물이 없으면 직진
            path.Clear();
            moveTarget = targetPos;
        }
        else
        {
            // 장애물이 가로막으면 돌아가는 길 찾기 (nextPathTime 간격으로)
            if (path.Count == 0 || Time.time >= nextPathTime)
            {
                FindPath(pos, targetPos);
                nextPathTime = Time.time + pathRefreshInterval;
            }

            // 가까워진 경유지점은 건너뛰고, 다음 지점이 바로 보이면 그쪽 지름길로 감
            while (pathIndex < path.Count - 1 &&
                Vector2.Distance(pos, path[pathIndex]) < cellSize * 0.4f || IsClear(pos, path[pathIndex + 1]))
            {
                pathIndex++;
            }
            moveTarget = path[pathIndex];
        }
        Vector2 dir = moveTarget - pos;
        Vector2 velocity = dir.sqrMagnitude < 0.0001f ? Vector2.zero : dir.normalized * moveSpeed;

        // 가까이 있는 다른 적에게서 멀어지는 방향의 힘을 더함
        velocity += GetSeparation(pos) * separationStrength;
        rb.linearVelocity = Vector2.ClampMagnitude(velocity, moveSpeed * 1.3f);
    }

    // 주변 적들이 나를 밀어내는 방향 (가까울수록 강함)
    private Vector2 GetSeparation(Vector2 pos)
    {
        if (separationStrength <= 0f) return Vector2.zero;

        Vector2 push = Vector2.zero;
        foreach (EnemyChase other in all)
        {
            if (other == this) continue;

            Vector2 away = pos - other.rb.position;
            float d = away.magnitude;
            if (d >= separationRadius) continue;

            if (d < 0.001f) away = Random.insideUnitCircle;   // 완전히 겹쳤으면 아무 방향으로
            push += away.normalized * (1f - d / separationRadius);
        }
        return push;
    }

    // from에서 to까지 적 크기의 원이 장애물에 안 걸리고 갈 수 있는지 검사
    private bool IsClear(Vector2 from, Vector2 to)
    {
        Vector2 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.01f) return true;
        return Physics2D.CircleCast(from, agentRadius, d / dist, dist, obstacleMask).collider == null;
    }


    // A* 길찾기
    private void FindPath(Vector2 startPos, Vector2 goalPos)
    {
        path.Clear();
        pathIndex = 0;

        Vector2Int start = WorldToCell(startPos);
        Vector2Int goal = WorldToCell(goalPos);

        List<Node> open = new List<Node>();                       // 앞으로 살펴볼 칸
        HashSet<Vector2Int> closed = new HashSet<Vector2Int>();   // 이미 살펴본 칸
        Dictionary<Vector2Int, Node> nodes = new Dictionary<Vector2Int, Node>();
        Dictionary<Vector2Int, bool> walkCache = new Dictionary<Vector2Int, bool>();

        Node startNode = new Node { cell = start, h = Heuristic(start, goal) };
        open.Add(startNode);
        nodes[start] = startNode;

        Node best = startNode;   // 목표에 가장 가까워진 칸 (길이 없을 때 대비)
        Node found = null;
        int searched = 0;

        while (open.Count > 0 && searched < maxSearchNodes)
        {
            // F 값이 가장 작은(가장 유망한) 칸을 고름
            int bi = 0;
            for (int i = 1; i < open.Count; i++)
                if (open[i].F < open[bi].F) bi = i;
            Node cur = open[bi];
            open[bi] = open[open.Count - 1];
            open.RemoveAt(open.Count - 1);

            if (cur.cell == goal)
            {
                found = cur;
                break;
            }

            closed.Add(cur.cell);
            searched++;
            if (cur.h < best.h) best = cur;

            foreach (Vector2Int dir in Directions)
            {
                Vector2Int next = cur.cell + dir;
                if (closed.Contains(next)) continue;
                if (!IsWalkable(next, start, goal, walkCache)) continue;

                bool diagonal = dir.x != 0 && dir.y != 0;
                // 대각선 이동은 양옆 두 칸도 지나갈 수 있어야 함 (벽 모서리 끼임 방지)
                if (diagonal &&
                    (!IsWalkable(cur.cell + new Vector2Int(dir.x, 0), start, goal, walkCache) ||
                     !IsWalkable(cur.cell + new Vector2Int(0, dir.y), start, goal, walkCache)))
                    continue;

                float newG = cur.g + (diagonal ? 1.414f : 1f);

                if (nodes.TryGetValue(next, out Node existing))
                {
                    // 이미 알던 칸이면 더 짧은 길로 왔을 때만 갱신
                    if (newG < existing.g)
                    {
                        existing.g = newG;
                        existing.parent = cur;
                    }
                    continue;
                }

                Node n = new Node { cell = next, parent = cur, g = newG, h = Heuristic(next, goal) };
                nodes[next] = n;
                open.Add(n);
            }
        }

        // 목표에 도착했으면 그 길을, 못 찾았으면 목표에 가장 가까웠던 칸까지의 길을 사용
        Node end = found ?? best;
        for (Node n = end; n != null; n = n.parent)
            path.Add(CellToWorld(n.cell));
        path.Reverse();

        // 목표에 도착한 경우 마지막 지점은 칸 중심이 아니라 플레이어의 실제 위치로
        if (found != null) path[path.Count - 1] = goalPos;
    }

    // 이 칸을 지나갈 수 있는지 (장애물이 없는지) 검사. 시작/목표 칸은 항상 지나갈 수 있다고 봄
    private bool IsWalkable(Vector2Int cell, Vector2Int start, Vector2Int goal, Dictionary<Vector2Int, bool> cache)
    {
        if (cell == start || cell == goal) return true;
        if (cache.TryGetValue(cell, out bool walkable)) return walkable;

        walkable = Physics2D.OverlapCircle(CellToWorld(cell), agentRadius, obstacleMask) == null;
        cache[cell] = walkable;
        return walkable;
    }

    // 목표까지 남은 거리 추정 (8방향 이동 기준)
    private static float Heuristic(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x);
        int dy = Mathf.Abs(a.y - b.y);
        return (dx + dy) + (1.414f - 2f) * Mathf.Min(dx, dy);
    }

    private Vector2Int WorldToCell(Vector2 p)
    {
        return new Vector2Int(Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.y / cellSize));
    }

    private Vector2 CellToWorld(Vector2Int c)
    {
        return new Vector2((c.x + 0.5f) * cellSize, (c.y + 0.5f) * cellSize);
    }

    // Scene 창에서 적을 선택하면 찾은 길을 하늘색 선으로 보여줌
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i < path.Count - 1; i++)
            Gizmos.DrawLine(path[i], path[i + 1]);
    }
}