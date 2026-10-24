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

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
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
        float moveX = Input.GetAxis("Horizontal");
        float moveY = Input.GetAxis("Vertical");
        Vector2 moveDir = new Vector2(moveX, moveY).normalized;
        
        transform.Translate(moveDir.x * speed * Time.deltaTime,  moveDir.y * speed * Time.deltaTime,0);

        DrawAimLine();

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

    void Shoot()
    {
        var ball = Instantiate(ballPrefab, transform.position, Quaternion.identity);
        ball.Init(new BallContext(5), AimDir());

    }
}
