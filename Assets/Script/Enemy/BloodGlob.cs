using UnityEngine;

// 보스가 뿜어내는 피 덩어리. 포물선을 그리며 날아가 목표 지점에 떨어지고, 그 자리에 피 장판을 만든다.
// 떨어질 자리에는 옅은 붉은 표시가 먼저 나타나서 플레이어가 피할 수 있다.
public class BloodGlob : MonoBehaviour
{
    [SerializeField] private BloodPuddle puddlePrefab;       // 떨어진 자리에 만들 피 장판 프리팹
    [SerializeField] private float arcHeight = 1.5f;         // 날아갈 때 위로 솟는 높이 (포물선)

    [Header("소리")]
    [SerializeField] private string launchSfx = "BloodSpit";           // 뿜어낼 때 나는 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 1f)] private float launchVolume = 0.7f;
    [SerializeField] private string landSfx = "BloodSplat";            // 바닥에 떨어질 때 나는 소리 (AudioLoader 이름)
    [SerializeField, Range(0f, 1f)] private float landVolume = 0.8f;
    [SerializeField] private float pitchVariation = 0.08f;             // 소리 높낮이를 조금씩 다르게 (여러 개를 연달아 뿜어도 단조롭지 않게)

    [SerializeField] private Color markerColor = new Color(1f, 0.1f, 0.1f, 0.35f);   // 착지 예정 표시의 색

    private Vector2 start;
    private Vector2 target;
    private float flightTime;
    private float t;
    private bool launched;
    private SpriteRenderer marker;

    // 목표 지점과 날아가는 시간을 정해 발사
    public void Launch(Vector2 targetPos, float time)
    {
        start = transform.position;
        target = targetPos;
        flightTime = Mathf.Max(0.05f, time);
        launched = true;

        CreateMarker();
        PlaySound(launchSfx, launchVolume);   // 뿜어내는 소리
    }

    private void CreateMarker()
    {
        if (puddlePrefab == null) return;

        SpriteRenderer puddleSr = puddlePrefab.GetComponentInChildren<SpriteRenderer>();
        if (puddleSr == null) return;

        GameObject go = new GameObject("BloodMarker");
        go.transform.position = target;
        go.transform.localScale = puddlePrefab.transform.localScale;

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

        // 바닥 위의 위치 + 포물선 높이
        Vector2 ground = Vector2.Lerp(start, target, p);
        float height = Mathf.Sin(p * Mathf.PI) * arcHeight;
        transform.position = new Vector3(ground.x, ground.y + height, 0f);

        // 날아가는 방향으로 머리를 돌림 (그림은 오른쪽을 향한 모양)
        Vector2 dir = target - start;
        if (dir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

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

        if (puddlePrefab != null)
            Instantiate(puddlePrefab, new Vector3(target.x, target.y, 0f), Quaternion.identity);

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
        if (marker != null) Destroy(marker.gameObject);   // 도중에 지워져도 표시가 남지 않게
    }
}