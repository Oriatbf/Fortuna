using System.Collections.Generic;
using UnityEngine;

// 보스가 뿜어내는 피 덩어리. 포물선을 그리며 날아가 목표 지점에 떨어지고, 그 자리에 피 장판을 만든다.
// 떨어질 자리에는 옅은 붉은 표시가 먼저 나타나서 플레이어가 피할 수 있다.
// 3D 버전: 위치는 월드 X-Z(바닥) + 월드 Y(포물선 높이). 그림은 카메라를 향하고 날아가는 방향으로 돌림.
public class BloodGlob : MonoBehaviour
{
    [SerializeField] private BloodPuddle puddlePrefab;       // 떨어진 자리에 만들 피 장판 프리팹
    [SerializeField] private float arcHeight = 1.5f;         // 날아갈 때 위로 솟는 높이 (포물선)
    [SerializeField] private float markerLift = 0.03f;       // 착지 표시/장판을 바닥보다 살짝 띄우는 높이 (바닥과 겹쳐 깜빡이지 않게)

    [Header("소리")]
    [SerializeField] private string launchSfx = "BloodSpit";           // 뿜어낼 때 나는 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 1f)] private float launchVolume = 0.7f;
    [SerializeField] private string landSfx = "BloodSplat";            // 바닥에 떨어질 때 나는 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 1f)] private float landVolume = 0.8f;
    [SerializeField] private float pitchVariation = 0.08f;             // 소리 높낮이를 조금씩 다르게 (여러 개를 연달아 뿜어도 단조롭지 않게)

    [SerializeField] private Color markerColor = new Color(1f, 0.1f, 0.1f, 0.35f);   // 착지 예정 표시의 색

    // 이 투사체를 던진 적 (포탑 등). 떨어져서 만든 장판에도 그대로 넘겨줌. 보스가 던진 것은 비어 있음
    public GameObject Owner { get; set; }

    // 크기 배율: 덩어리, 착지 표시, 장판(피해 범위)이 같이 커짐. Launch 전에 정함
    public float Scale { get; set; } = 1f;

    private static readonly List<BloodGlob> all = new List<BloodGlob>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); }

    private void Awake() => all.Add(this);

    // owner가 던져서 아직 날아가는 중인 투사체를 모두 지움 (떨어질 자리 표시도 함께 사라짐)
    public static void ClearOwnedBy(GameObject owner)
    {
        if (owner == null) return;
        foreach (BloodGlob g in new List<BloodGlob>(all))
            if (g != null && g.Owner == owner) Destroy(g.gameObject);
    }

    private Vector3 start;
    private Vector3 target;    // y = 바닥 높이
    private float flightTime;
    private float t;
    private bool launched;
    private SpriteRenderer marker;

    // 목표 지점(월드 좌표, y는 바닥 높이)과 날아가는 시간을 정해 발사
    public void Launch(Vector3 targetPos, float time)
    {
        start = transform.position;
        target = targetPos;
        flightTime = Mathf.Max(0.05f, time);
        launched = true;
        transform.localScale *= Scale;

        FaceFlightDirection();
        CreateMarker();
        PlaySound(launchSfx, launchVolume);   // 뿜어내는 소리
    }

    // 그림은 카메라를 정면으로 보게 하고, 화면에서 보이는 날아가는 방향으로 오른쪽이 향하게 돌림
    private void FaceFlightDirection()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 flat = target - start;
        flat.y = 0f;
        if (flat.sqrMagnitude < 1e-6f) { transform.rotation = cam.transform.rotation; return; }

        Vector3 a = cam.WorldToScreenPoint(start);
        Vector3 b = cam.WorldToScreenPoint(start + flat.normalized);
        Vector2 screenDir = new Vector2(b.x - a.x, b.y - a.y);
        float angle = screenDir.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(screenDir.y, screenDir.x) * Mathf.Rad2Deg;
        transform.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, angle);
    }

    private void CreateMarker()
    {
        if (puddlePrefab == null) return;

        SpriteRenderer puddleSr = puddlePrefab.GetComponentInChildren<SpriteRenderer>();
        if (puddleSr == null) return;

        GameObject go = new GameObject("BloodMarker");
        go.transform.position = target + Vector3.up * markerLift;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 바닥(XZ 평면)에 눕힘
        Vector3 s = puddleSr.transform.lossyScale;               // 장판 그림이 실제로 보이는 크기
        go.transform.localScale = new Vector3(s.x * Scale, s.y * Scale, 1f);

        marker = go.AddComponent<SpriteRenderer>();
        marker.sprite = puddleSr.sprite;
        marker.color = markerColor;
        marker.sortingLayerID = puddleSr.sortingLayerID;
        marker.sortingOrder = puddleSr.sortingOrder;
    }

    private void Update()
    {
        if (!launched) return;

        t += Time.deltaTime / flightTime;
        float p = Mathf.Clamp01(t);

        // 바닥 위의 위치(X-Z) + 포물선 높이(월드 Y)
        Vector3 pos = Vector3.Lerp(start, target, p);
        pos.y = Mathf.Lerp(start.y, target.y, p) + Mathf.Sin(p * Mathf.PI) * arcHeight;
        transform.position = pos;

        // 착지 표시가 점점 짙어짐: 곧 떨어진다는 신호
        if (marker != null)
        {
            Color c = markerColor;
            c.a = Mathf.Lerp(markerColor.a * 0.6f, markerColor.a * 1.6f, p);
            marker.color = c;
        }

        if (t >= 1f) Land();
    }

    private void Land()
    {
        PlaySound(landSfx, landVolume);   // 떨어지는 소리

        // 장판 프리팹에 저장된 회전(바닥에 눕힌 모양)을 그대로 씀
        if (puddlePrefab != null)
        {
            BloodPuddle puddle = Instantiate(puddlePrefab, target + Vector3.up * markerLift, puddlePrefab.transform.rotation);
            puddle.Owner = Owner;   // 던진 적이 죽으면 이 장판도 사라지게
            puddle.MultiplyScale(Scale);
        }

        if (marker != null) Destroy(marker.gameObject);
        Destroy(gameObject);
    }

    // AudioManager가 자기 쪽에서 재생하니 이 오브젝트가 곧 사라져도 소리는 끝까지 남
    private void PlaySound(string sfx, float volume)
    {
        if (string.IsNullOrEmpty(sfx) || volume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, 1f + Random.Range(-pitchVariation, pitchVariation), volume);
    }

    private void OnDestroy()
    {
        all.Remove(this);
        if (marker != null) Destroy(marker.gameObject);   // 도중에 지워져도 표시가 남지 않게
    }
}
