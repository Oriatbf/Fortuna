using System.Collections.Generic;
using UnityEngine;

// 적이 플레이어를 쫒아가는 스크립트
// 2D 씬: Rigidbody2D로 XY 평면. 3D 씬(Y축이 위): Rigidbody로 바닥(XZ). 계산은 전부 바닥 2D 좌표 (3D면 (x, z))
// ponytail: 적이 전부 3D로 넘어가는 동안만 둘 다 지원 (PlayerMovement와 같은 방식)
public class EnemyChase : MonoBehaviour
{
    [Header("이동")]
    [SerializeField] private float moveSpeed = 2.5f;     // 이동 속도
    [SerializeField] private float stopDistance = 0.1f;  // 이 거리 안으로 들어오면 멈춤 (떨림 방지)

    [Header("적끼리 뭉침 방지")]
    [SerializeField] private float separationRadius = 0.9f;    // 이 거리 안에 다른 적이 있으면 서로 밀어냄
    [SerializeField] private float separationStrength = 1.5f;  // 밀어내는 힘 (클수록 확실히 벌어짐, 0이면 끔)
    [SerializeField] private float surroundRadius = 1.0f;      // 플레이어 주변 이 거리에 자기 자리를 잡고 멈춤 (공격 범위보다 작게, 0이면 끔)
    [SerializeField] private float slotSpread = 70f;           // 자리 각도를 접근 방향에서 최대 몇 도까지 벌릴지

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
    private Rigidbody rb3;      // 있으면 3D 씬
    private Transform target;   // 쫓아갈 대상 (플레이어)
    private StatusHolder status; // 둔화 등 상태이상의 이동속도 배율
    private readonly List<Vector2> path = new List<Vector2>();   // 따라갈 경유 지점들
    private int pathIndex;
    private float nextPathTime;
    private bool hasSlot;        // 플레이어 주변에 자기 자리를 정했는지
    private float slotAngle;     // 자리의 각도(라디안, 플레이어 기준)
    private float slotOffset;    // 이 적만의 고정된 각도 치우침(도)


    private void Awake()
    {
        rb3 = GetComponent<Rigidbody>();
        if (rb3 != null)
        {
            rb3.useGravity = false;
            rb3.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY; // 바닥(y)에 붙어서 넘어지지 않게
            rb3.interpolation = RigidbodyInterpolation.Interpolate;
            // 벽에 닿았을 때 마찰 때문에 달라붙지 않도록 마찰을 0으로
            if (TryGetComponent(out Collider col))
                col.sharedMaterial = new PhysicsMaterial { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
        }
        else
        {
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;       // 중력 제거
            rb.freezeRotation = true;   // 회전 방지
            // 벽에 닿았을 때 마찰 때문에 달라붙지 않도록 마찰을 0으로
            rb.sharedMaterial = new PhysicsMaterial2D { friction = 0f, bounciness = 0f };
        }

        slotOffset = Random.Range(-slotSpread, slotSpread);
    }

    private void OnEnable() { all.Add(this); hasSlot = false; }

    private void OnDisable()
    {
        all.Remove(this);
        if (rb != null || rb3 != null) SetVelocity(Vector2.zero);   // 꺼지는 순간(공격 중 등) 미끄러지지 않도록
    }

    // ── 2D/3D 차이는 여기만: 바닥 좌표로 읽고 쓰기, 벽 검사 ──
    private Vector2 Pos => rb3 != null ? Ground3D.ToGround(rb3.position) : rb.position;
    private Vector2 Ground(Vector3 world) => rb3 != null ? Ground3D.ToGround(world) : (Vector2)world;

    private void SetVelocity(Vector2 v)
    {
        if (rb3 != null) rb3.linearVelocity = new Vector3(v.x, 0f, v.y);
        else rb.linearVelocity = v;
    }

    // 3D: 바닥에 세운 적 크기의 기둥 (벽 높이 1.5 안쪽)
    private const float Bottom3D = 0.1f, Top3D = 1.2f;
    private Vector3 Low(Vector2 p) => Ground3D.ToWorld(p, Bottom3D + agentRadius);
    private Vector3 High(Vector2 p) => Ground3D.ToWorld(p, Mathf.Max(Bottom3D + agentRadius, Top3D - agentRadius));

    private void Start()
    {
        // PlayerMovement 스크립트가 붙은 오브젝트를 찾아서 목표로 삼음
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null) target = player.transform;
        TryGetComponent(out status); // EnemyHealth.Awake가 붙여 줄 수 있어서 Start에서 찾음
    }

    private void FixedUpdate()
    {
        // 플레이어가 없으면 멈춤
        if (target == null)
        {
            SetVelocity(Vector2.zero);
            return;
        }

        float speed = moveSpeed * (status != null ? status.SpeedMultiplier : 1f);
        Vector2 pos = Pos;
        Vector2 targetPos = Ground(target.position);
        float distance = Vector2.Distance(pos, targetPos);
        bool clear = IsClear(pos, targetPos); // 플레이어까지 장애물 없이 직선으로 갈 수 있는가

        // 충분히 가깝고 사이에 장애물도 없다면 멈춤
        if (distance <= stopDistance && clear)
        {
            SetVelocity(Vector2.zero);
            return;
        }

        // 플레이어 근처에 오면 한 점에 몰리지 않고 자기 자리(플레이어 둘레의 한 점)로 간다
        bool useSlot = surroundRadius > 0f && clear && distance < surroundRadius * 2f;
        if (!useSlot && distance > surroundRadius * 2.5f) hasSlot = false;

        Vector2 moveTarget;

        if (useSlot)
        {
            if (!hasSlot)
            {
                // 들어온 방향을 기준으로 이 적만의 각도만큼 치우친 자리를 한 번만 정함
                Vector2 fromPlayer = pos - targetPos;
                float baseAngle = Mathf.Atan2(fromPlayer.y, fromPlayer.x);
                slotAngle = baseAngle + slotOffset * Mathf.Deg2Rad;
                hasSlot = true;
            }

            path.Clear();
            Vector2 slotPos = targetPos + new Vector2(Mathf.Cos(slotAngle), Mathf.Sin(slotAngle)) * surroundRadius;
            // 자리가 벽 속이면 플레이어 쪽으로 직진
            moveTarget = IsClear(pos, slotPos) ? slotPos : targetPos;

            // 자리에 거의 도착했으면 멈춤 (밀려나는 힘만 적용)
            if (Vector2.Distance(pos, moveTarget) < 0.15f)
            {
                SetVelocity(Vector2.ClampMagnitude(GetSeparation(pos) * separationStrength, speed));
                return;
            }
        }
        else if (clear)
        {
            // 장애물이 없으면 직진
            path.Clear();
            moveTarget = targetPos;
        }
        else
        {
            hasSlot = false;
            // 장애물이 가로막으면 돌아가는 길 찾기 (nextPathTime 간격으로)
            if (path.Count == 0 || Time.time >= nextPathTime)
            {
                FindPath(pos, targetPos);
                nextPathTime = Time.time + pathRefreshInterval;
            }

            // 가까워진 경유지점은 건너뛰고, 다음 지점이 바로 보이면 그쪽 지름길로 감
            // 괄호 필수: 없으면 && 가 먼저 묶여서 마지막 지점에서도 path[pathIndex + 1]을 읽어 범위를 벗어남
            while (pathIndex < path.Count - 1 &&
                (Vector2.Distance(pos, path[pathIndex]) < cellSize * 0.4f || IsClear(pos, path[pathIndex + 1])))
            {
                pathIndex++;
            }
            moveTarget = path[pathIndex];
        }
        Vector2 dir = moveTarget - pos;
        Vector2 velocity = dir.sqrMagnitude < 0.0001f ? Vector2.zero : dir.normalized * speed;

        // 가까이 있는 다른 적에게서 멀어지는 방향의 힘을 더함
        velocity += GetSeparation(pos) * separationStrength;
        SetVelocity(Vector2.ClampMagnitude(velocity, speed * 1.3f));
    }

    // 주변 적들이 나를 밀어내는 방향 (가까울수록 강함)
    private Vector2 GetSeparation(Vector2 pos)
    {
        if (separationStrength <= 0f) return Vector2.zero;

        Vector2 push = Vector2.zero;
        foreach (EnemyChase other in all)
        {
            if (other == this) continue;

            if ((other.rb3 != null) != (rb3 != null)) continue; // 2D 적과 3D 적은 서로 다른 평면
            Vector2 away = pos - other.Pos;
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
        if (rb3 != null)
            return !Physics.CapsuleCast(Low(from), High(from), agentRadius, Ground3D.ToWorld(d / dist, 0f), dist, obstacleMask, QueryTriggerInteraction.Ignore);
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

        Vector2 c = CellToWorld(cell);
        walkable = rb3 != null
            ? !Physics.CheckCapsule(Low(c), High(c), agentRadius, obstacleMask, QueryTriggerInteraction.Ignore)
            : Physics2D.OverlapCircle(c, agentRadius, obstacleMask) == null;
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
        bool is3D = GetComponent<Rigidbody>() != null;
        for (int i = 0; i < path.Count - 1; i++)
            Gizmos.DrawLine(is3D ? Ground3D.ToWorld(path[i], 0.05f) : (Vector3)path[i], is3D ? Ground3D.ToWorld(path[i + 1], 0.05f) : (Vector3)path[i + 1]);
    }
}