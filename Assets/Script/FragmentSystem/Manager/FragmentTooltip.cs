using UnityEngine;

/// <summary>
/// 조각 설명 툴팁 (화면에 하나만). 마우스 옆에 이름/발동 조건/설명을 띄운다.
/// 처음 Show할 때 자동으로 만들어지니 씬에 따로 둘 필요 없음.
/// 사용: FragmentTooltip.Show(this, data) / FragmentTooltip.Hide(this)
/// </summary>
public class FragmentTooltip : MonoBehaviour
{
    private static FragmentTooltip inst;

    private static readonly Vector3 MouseOffset = new(0.3f, -0.3f, 0f); // 마우스 오른쪽 아래
    private const float TextSize = 0.045f; // TextMesh.characterSize (월드 단위 글자 크기)
    private const float Padding = 0.15f;
    private static readonly Color BackColor = new(1f, 1f, 1f, 0.96f); // 패널 그림에 곱함

    private TextMesh text;
    private SpriteRenderer back;
    private Object owner; // 지금 툴팁을 띄운 대상 (다른 조각이 Hide해도 안 꺼지게)

    private static Sprite _square;
    public static Sprite Square => _square != null ? _square
        : _square = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);

    public static void Show(Object owner, FragmentData data) => Show(owner, Describe(data));

    /// <summary>조각이 아닌 설명 (예: 인벤토리 무게 제한). 리치 텍스트 사용 가능</summary>
    public static void Show(Object owner, string description)
    {
        if (inst == null) inst = new GameObject("FragmentTooltip").AddComponent<FragmentTooltip>();
        if (inst.owner == owner && inst.gameObject.activeSelf) return; // 이미 띄우는 중
        inst.owner = owner;
        inst.text.text = description;
        inst.gameObject.SetActive(true);
    }

    public static void Hide(Object owner)
    {
        if (inst == null || inst.owner != owner) return;
        inst.owner = null;
        inst.gameObject.SetActive(false);
    }

    // <b>이름</b> / 회색 발동 조건 / 설명
    private static string Describe(FragmentData data)
    {
        string s = $"<b>{data.displayName}</b>\n<color=#BBBBBB>발동: {TriggerText(data)} · 무게 {data.weight:0.#}</color>";
        if (!string.IsNullOrWhiteSpace(data.description)) s += "\n" + data.description;
        return s;
    }

    // 키 입력 조각은 어떤 키인지/쿨타임/어디서 발동하는지까지 보여줌 (예: E 키 · 쿨타임 5초 · 날아가는 공에서)
    private static string TriggerText(FragmentData data)
    {
        if (data.conditions != null)
            foreach (var c in data.conditions)
                if (c is KeyBindingCondition { origin: CastOrigin.NextShot } n)
                    return $"{n.KeyName} 키 · 쿨타임 {n.cooldown:0.#}초 · 다음 발사 시 ({TriggerName(data.trigger)})";
        if (data.trigger == BallEventType.KeyPressed && data.conditions != null)
            foreach (var c in data.conditions)
                if (c is KeyBindingCondition k)
                    return $"{k.KeyName} 키 ·쿨타임 {k.cooldown:0.#}초 · {(k.origin == CastOrigin.Balls ? "날아가는 공에서" : "플레이어에게서")}";
        return TriggerName(data.trigger);
    }

    private static string TriggerName(BallEventType t) => t switch
    {
        BallEventType.HitEnemy => "적을 맞혔을 때",
        BallEventType.KillEnemy => "적을 처치했을 때",
        BallEventType.PlayerDamaged => "플레이어가 피격당했을 때",
        BallEventType.Bounce => "공이 튕길 때",
        BallEventType.Launch => "공을 발사할 때",
        BallEventType.BallDestroyed => "공이 사라질 때",
        BallEventType.BallSplit => "공이 분할될 때",
        BallEventType.HitSpecialObject => "특수 오브젝트에 튕길 때",
        BallEventType.RoomEnter => "새로운 방에 들어갈 때",
        BallEventType.TravelTick => "일정 거리를 이동할 때",
        BallEventType.KeyPressed => "키를 눌렀을 때",
        _ => t.ToString(),
    };

    private void Awake()
    {
        back = new GameObject("Back").AddComponent<SpriteRenderer>();
        UITheme.MakePanel(back, BackColor);
        back.sortingOrder = 200; // 이름표(100)보다 위
        back.transform.SetParent(transform, false);

        text = EnemyHealth.CreateText("Text", transform.position, UITheme.Text);
        text.anchor = TextAnchor.UpperLeft;  // 마우스 기준 왼쪽 위에서 시작
        text.alignment = TextAlignment.Left;
        text.characterSize = TextSize;
        text.GetComponent<MeshRenderer>().sortingOrder = 201;
        text.transform.SetParent(transform, false);
        text.transform.localPosition = new Vector3(Padding, -Padding, 0f);

        gameObject.SetActive(false);
    }

    // 마우스를 따라다니고, 배경을 글자 크기에 맞춤. 계산은 툴팁 기준 좌표(카메라를 마주 봄)라 카메라가 기울어도 같음
    private void LateUpdate()
    {
        if (owner == null) { gameObject.SetActive(false); return; } // 띄운 조각이 먹혀서 사라짐
        var cam = Camera.main;
        if (cam == null) return;
        // ponytail: 원근 카메라면 2D MainScene의 orthographicSize(8)일 때와 같은 화면 크기로 맞춤
        float scale = cam.orthographic ? 1f : View25D.UiHalfHeight(cam) / 8f;
        transform.SetPositionAndRotation(View25D.UiPoint(cam, Input.mousePosition), cam.transform.rotation);
        transform.localScale = Vector3.one * scale;
        transform.position += transform.TransformVector(MouseOffset);

        var textRenderer = text.GetComponent<MeshRenderer>();
        Bounds b = textRenderer.localBounds; // 글자 기준 좌표 (글자는 회전/크기 없이 툴팁 자식)
        if (b.size.x <= 0f) { back.enabled = false; return; } // 글자 메시가 아직 안 잡힘
        b.center += text.transform.localPosition;

        // 화면 오른쪽/아래로 넘치면 마우스 반대쪽(왼쪽/위)으로 넘김
        Vector3 corner = cam.WorldToScreenPoint(transform.TransformPoint(new Vector3(b.max.x + Padding, b.min.y - Padding, 0f)));
        Vector3 shift = Vector3.zero;
        if (corner.x > cam.pixelRect.xMax) shift.x = -(b.size.x + Padding * 2f + MouseOffset.x * 2f);
        if (corner.y < cam.pixelRect.yMin) shift.y = b.size.y + Padding * 2f - MouseOffset.y * 2f;
        transform.position += transform.TransformVector(shift);
        back.enabled = true;
        back.transform.localPosition = new Vector3(b.center.x, b.center.y, 0f);
        back.size = new Vector2(b.size.x + Padding * 2f, b.size.y + Padding * 2f);
    }
}
