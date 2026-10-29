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
    [Tooltip("켜면 풀 차징일 때만, 끄면 차징 중일 때 항상 경로 표시")]
    [SerializeField] private bool aimOnlyAtFullCharge = false;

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

    private BoxCollider2D _collider; // 벽 충돌 판정용 (Ball의 wallMask를 같이 씀)

    [Header("차징 (마우스 왼쪽 누르고 있다가 떼기)")]
    [SerializeField] private float chargeTime = 0.8f;                       // 가득 차는 데 걸리는 시간
    [SerializeField] private Vector2 chargeBarOffset = new(0f, 0.8f);       // 머리 위 위치
    [SerializeField] private Vector2 chargeBarSize = new(1f, 0.12f);

    // ponytail: 차징량은 아직 표시만. 튕김 횟수/세기에 쓰려면 Shoot에서 _charge 값을 넘기면 됨
    private bool _charging;
    private float _charge;            // 0 ~ 1
    private GameObject _chargeBar;
    private SpriteRenderer _chargeFill;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        _collider = GetComponent<BoxCollider2D>();

        if (inventory == null && !TryGetComponent(out inventory))
            inventory = gameObject.AddComponent<T_Inventory>();

        if (aimLine == null)
        {
            aimLine = gameObject.AddComponent<LineRenderer>();
            aimLine.widthMultiplier = 0.05f;
            aimLine.material = new Material(Shader.Find("Sprites/Default"));
            aimLine.sortingOrder = 100;
        }

        CreateChargeBar();
    }

    // Update is called once per frame
    void Update()
    {
        // 인벤토리가 열려 있으면 이동/발사 막음 (클릭은 조각 설치에 씀)
        if (inventory.IsOpen)
        {
            _charging = false; // 열려 있는 동안 버튼을 떼면 놓치니까 차징 취소
            _chargeBar.SetActive(false);
            aimLine.enabled = false;
            return;
        }

        float moveX = Input.GetAxis("Horizontal");
        float moveY = Input.GetAxis("Vertical");
        // normalized는 작은 입력도 길이 1로 키워서 키를 떼도 최고 속도로 미끄러짐 → 대각선만 1로 제한
        Vector2 moveDir = Vector2.ClampMagnitude(new Vector2(moveX, moveY), 1f);
        
        // 축별로 따로 움직여서 벽에 막혀도 벽을 따라 미끄러짐
        Vector2 delta = moveDir * (speed * Time.deltaTime);
        MoveBlocked(new Vector2(delta.x, 0f));
        MoveBlocked(new Vector2(0f, delta.y));

        PickupFragments();

        if (Input.GetKeyDown(KeyCode.Space))
        {
            SpawnFragment();
        }

        UpdateCharge();

        // 조준 경로는 차징 중에만 (옵션: 풀 차징일 때만)
        aimLine.enabled = _charging && (!aimOnlyAtFullCharge || _charge >= 1f);
        if (aimLine.enabled) DrawAimLine();
    }

    void UpdateCharge()
    {
        if (Input.GetMouseButtonDown(0))
        {
            _charging = true;
            _charge = 0f;
        }

        if (_charging && Input.GetMouseButton(0))
            _charge = Mathf.Min(_charge + Time.deltaTime / chargeTime, 1f);

        if (_charging && Input.GetMouseButtonUp(0))
        {
            Shoot(); // 차징량과 상관없이 떼면 발사
            _charging = false;
        }

        // 머리 위 게이지: 왼쪽부터 차오르고, 가득 차면 초록색
        _chargeBar.SetActive(_charging);
        if (!_charging) return;
        _chargeFill.transform.localScale = new Vector3(chargeBarSize.x * _charge, chargeBarSize.y, 1f);
        _chargeFill.transform.localPosition = new Vector3(-chargeBarSize.x * (1f - _charge) * 0.5f, 0f, 0f);
        _chargeFill.color = _charge >= 1f ? Color.green : Color.yellow;
    }

    // 칸 프리팹(사각형 스프라이트)을 늘려서 배경/채움 막대로 씀
    void CreateChargeBar()
    {
        _chargeBar = new GameObject("ChargeBar");
        _chargeBar.transform.SetParent(transform, false);
        _chargeBar.transform.localPosition = chargeBarOffset;

        var background = Instantiate(inventory.CellPrefab, _chargeBar.transform);
        background.transform.localScale = new Vector3(chargeBarSize.x, chargeBarSize.y, 1f);
        background.color = new Color(0f, 0f, 0f, 0.6f);
        background.sortingOrder = 100;

        _chargeFill = Instantiate(inventory.CellPrefab, _chargeBar.transform);
        _chargeFill.sortingOrder = 101;

        _chargeBar.SetActive(false);
    }

    // Ball.Move처럼 이동 방향으로 플레이어 박스를 미리 쏴서 벽 직전까지만 이동
    void MoveBlocked(Vector2 delta)
    {
        float dist = delta.magnitude;
        if (dist <= 0f) return;
        Vector2 dir = delta / dist;

        // bounds는 같은 프레임 이동이 반영 안 될 수 있어서 transform에서 직접 계산
        Vector2 center = (Vector2)transform.position + _collider.offset * (Vector2)transform.lossyScale;
        Vector2 size = _collider.size * (Vector2)transform.lossyScale;
        RaycastHit2D hit = Physics2D.BoxCast(center, size, 0f, dir, dist + Ball.SkinWidth, ballPrefab.WallMask);
        if (hit) dist = Mathf.Max(hit.distance - Ball.SkinWidth, 0f);

        transform.position += (Vector3)(dir * dist);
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
