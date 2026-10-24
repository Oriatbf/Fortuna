using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class T_Player : MonoBehaviour
{
    [SerializeField] private float speed;
    [SerializeField] private Ball ballPrefab;

    [Header("조준 미리보기")]
    [SerializeField] private LineRenderer aimLine;          // 비워두면 자동 생성
    [SerializeField] private int aimSegments = 3;           // 표시할 직선 개수
    [SerializeField] private float lastSegmentScale = 0.1f; // 마지막 직선 길이 배율
    [SerializeField] private float aimMaxDistance = 50f;    // 벽이 없을 때 최대 길이

    private readonly Vector3[] _aimPoints = new Vector3[16];

    [Header("조각 생성 테스트 (Space)")]
    [SerializeField] private FragmentData fragmentTemplate;      // Ability/Test 같은 SO. trigger/condition/effect를 가져옴
    [SerializeField] private int fragmentCellCount = 4;          // GetCell에 넘길 칸 수 (1~9)
    [SerializeField] private Vector2 fragmentSpawnPos = Vector2.zero;
    [SerializeField] private float fragmentSpawnSpread = 3f;     // 생성 위치 랜덤 반경
    [SerializeField] private float fragmentScale = 0.3f;         // 필드 조각 크기 (격자판 칸 크기와 같게)
    [SerializeField] private float cellAppearDelay = 0.08f;      // 칸이 하나씩 나오는 간격
    [SerializeField] private float pickupRadius = 0.5f;          // 이 거리 안에 들어가면 먹음

    [SerializeField] private T_Inventory inventory;              // 비우면 자동 추가

    private readonly List<(GameObject view, FragmentData data)> _fieldFragments = new();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (inventory == null && !TryGetComponent(out inventory))
            inventory = gameObject.AddComponent<T_Inventory>();

        if (aimLine == null)
        {
            aimLine = gameObject.AddComponent<LineRenderer>();
            aimLine.widthMultiplier = 0.05f;
            aimLine.material = new Material(Shader.Find("Sprites/Default"));
            aimLine.sortingOrder = 100;
        }
    }

    // Update is called once per frame
    void Update()
    {
        // 인벤토리가 열려 있으면 이동/발사 막음 (클릭은 조각 설치에 씀)
        aimLine.enabled = !inventory.IsOpen;
        if (inventory.IsOpen) return;

        float moveX = Input.GetAxis("Horizontal");
        float moveY = Input.GetAxis("Vertical");
        Vector2 moveDir = new Vector2(moveX, moveY).normalized;
        
        transform.Translate(moveDir.x * speed * Time.deltaTime,  moveDir.y * speed * Time.deltaTime,0);

        DrawAimLine();
        PickupFragments();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            SpawnFragment();
        }

        if (Input.GetMouseButtonDown(0))
        {
            Shoot();
        }
        
    }

    Vector2 AimDir()
    {
        Vector2 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        return (mousePos - (Vector2)transform.position).normalized;
    }

    // Ball.Move와 같은 CircleCast + 반사 계산으로 튕김 경로를 그림
    void DrawAimLine()
    {
        Vector2 pos = transform.position;
        Vector2 dir = AimDir();
        int count = 0;
        _aimPoints[count++] = pos;

        for (int i = 0; i < aimSegments && count < _aimPoints.Length; i++)
        {
            RaycastHit2D hit = Physics2D.CircleCast(pos, ballPrefab.Radius, dir, aimMaxDistance, ballPrefab.WallMask);
            float len = hit ? Mathf.Max(hit.distance - Ball.SkinWidth, 0f) : aimMaxDistance;
            bool isLast = i == aimSegments - 1;
            if (isLast) len *= lastSegmentScale;

            pos += dir * len;
            _aimPoints[count++] = pos;

            if (!hit) break; // 벽이 없으면 더 튕기지 않음
            dir = Vector2.Reflect(dir, hit.normal).normalized;
        }

        aimLine.positionCount = count;
        for (int i = 0; i < count; i++) aimLine.SetPosition(i, _aimPoints[i]);
    }

    void SpawnFragment()
    {
        // SO 원본을 바꾸면 에셋이 수정되므로 복제해서 모양/색만 덮어씀
        var data = fragmentTemplate != null ? Instantiate(fragmentTemplate) : ScriptableObject.CreateInstance<FragmentData>();
        data.cells = Cell.GetCell(fragmentCellCount);
        if (data.color.a <= 0f) data.color = Random.ColorHSV(0f, 1f, 0.6f, 0.9f, 0.8f, 1f); // SO에 색이 없으면 랜덤
        if (string.IsNullOrEmpty(data.displayName)) data.displayName = $"Fragment_{data.cells.Length}";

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
            var cell = Instantiate(inventory.CellPrefab, view.transform);
            // 3x3의 가운데 칸이 조각 중심, y는 CircleGrid처럼 아래로 증가
            cell.transform.localPosition = new Vector3(c.x - 1, -(c.y - 1), 0f) * step;
            cell.color = data.color;
            yield return new WaitForSeconds(cellAppearDelay);
        }
    }

    void PickupFragments()
    {
        for (int i = _fieldFragments.Count - 1; i >= 0; i--)
        {
            var (view, data) = _fieldFragments[i];
            if (Vector2.Distance(transform.position, view.transform.position) > pickupRadius) continue;
            inventory.Add(data);
            Destroy(view);
            _fieldFragments.RemoveAt(i);
        }
    }

    void Shoot()
    {
        var ball = Instantiate(ballPrefab, transform.position, Quaternion.identity);
        ball.Init(new BallContext(5), AimDir(), inventory.PlacedFragments);

    }
}
