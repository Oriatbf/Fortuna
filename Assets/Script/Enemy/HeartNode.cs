using System.Collections;
using UnityEngine;

// 보스를 깨우기 위해 순서대로 터뜨려야 하는 심장 덩어리 (HeartNode 루트에 붙임)
// 구조:  HeartNode (루트, 회전 0)  ← Collider + HeartNode
//          └ Visual (Rotation X 60) ← SpriteRenderer + Animator
// - 공에 맞으면 HeartNodePuzzle에 알리고, 퍼즐이 "터짐 / 움찔 / 다시 재생"을 정해 줌
// - 애니메이션은 코드가 상태 이름으로 직접 재생하므로 Animator에 전환(화살표)을 만들 필요가 없음
public class HeartNode : MonoBehaviour, IBallHitReceiver
{
    [Header("순서 (1번부터)")]
    [SerializeField, Min(1)] private int order = 1;

    [Header("애니메이션 (Animator의 상태 이름과 똑같이)")]
    [SerializeField] private Animator animator;                    // 비워두면 자식에서 자동으로 찾음
    [SerializeField] private string idleState = "HeartNodeIdle";
    [SerializeField] private string hitState = "HeartNodeHit";         // 순서가 틀렸을 때 움찔
    [SerializeField] private string deathState = "HeartNodeDeath";     // 터짐 (Loop Time 끄기: 마지막 장면에서 멈춤)
    [SerializeField] private string respawnState = "HeartNodeRespawn"; // 다시 재생 (끝나면 코드가 Idle로 돌려놓음)

    [Header("충돌")]
    [Tooltip("켜면 터진 뒤(잔해 상태)와 다시 자라나는 중에도 공이 튕김. 끄면 그동안 공이 그냥 지나감")]
    [SerializeField] private bool solidWhenBroken = true;

    [Header("소리 (AudioLoader 이름, 비우면 소리 없음)")]
    [SerializeField] private string breakSfx = "BossVeinCut";
    [SerializeField] private string wrongSfx = "";
    [SerializeField] private string respawnSfx = "";
    [SerializeField, Range(0f, 4f)] private float volume = 1f;

    [Header("머리 위 번호 표시")]
    [SerializeField] private bool showNumber = true;
    [SerializeField] private Vector3 numberOffset = new Vector3(0f, 2.2f, 0f); // 루트 기준 월드 거리
    [SerializeField] private float numberTilt = 60f;                           // 카메라 기울기와 같게
    [SerializeField] private float numberSize = 0.08f;
    [SerializeField] private Color numberColor = Color.white;
    [SerializeField] private Color nextColor = new Color(1f, 0.85f, 0.2f);     // 다음에 때려야 할 번호 색

    public int Order => order;
    public bool IsBroken { get; private set; }
    public bool IsRespawning { get; private set; }
    public HeartNodePuzzle Puzzle { get; set; }

    private Collider[] colliders;
    private TextMesh label;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        colliders = GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
            Debug.LogWarning($"[HeartNode] {name}에 Collider가 없어요. 공이 맞지 않습니다.", this);

        if (showNumber)
        {
            label = EnemyHealth.CreateText($"HeartNodeNumber_{order}", transform.position + numberOffset, numberColor);
            label.text = order.ToString();
            label.characterSize = numberSize;
            label.transform.SetParent(transform, true);
            label.transform.rotation = Quaternion.Euler(numberTilt, 0f, 0f);
        }
    }

    // 공(Ball)이 이 HeartNode에 튕길 때 불림
    public void OnBallHit(Ball ball)
    {
        if (Puzzle != null) Puzzle.OnNodeHit(this);
        else Debug.LogWarning($"[HeartNode] {name}이 HeartNodePuzzle에 연결되지 않았어요.", this);
    }

    // 다음 차례인지 표시 (번호 색)
    public void SetNext(bool isNext)
    {
        if (label != null) label.color = isNext ? nextColor : numberColor;
    }

    // 올바른 순서로 맞음 → 터짐
    public void Break()
    {
        if (IsBroken) return;
        StopAllCoroutines();
        IsBroken = true;
        IsRespawning = false;
        if (!solidWhenBroken) SetColliders(false);   // 끄면 터진 동안 공이 그냥 지나감
        if (label != null) label.gameObject.SetActive(false);
        Play(deathState);
        PlaySfx(breakSfx);
    }

    // 순서가 틀림 → 움찔만 하고 그대로
    public void Flinch()
    {
        if (IsBroken || IsRespawning) return;
        StopAllCoroutines();
        StartCoroutine(PlayThenIdle(hitState, 0.6f));
        PlaySfx(wrongSfx);
    }

    // 터진 상태에서 원래 모습으로 다시 재생 (delay초 뒤 시작)
    public void Respawn(float delay)
    {
        if (!IsBroken) return;
        StopAllCoroutines();
        StartCoroutine(RespawnRoutine(delay));
    }

    private IEnumerator RespawnRoutine(float delay)
    {
        IsRespawning = true;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        PlaySfx(respawnSfx);
        yield return PlayThenIdle(respawnState, 1.2f);
        IsBroken = false;
        IsRespawning = false;
        SetColliders(true);
        if (label != null) label.gameObject.SetActive(true);
    }

    // 상태를 재생하고, 그 길이만큼 기다린 뒤 Idle로 돌아감
    private IEnumerator PlayThenIdle(string state, float fallbackSeconds)
    {
        bool played = Play(state);
        yield return null;            // 한 프레임 뒤에야 새 상태의 길이를 읽을 수 있음
        float wait = fallbackSeconds;
        if (played && animator != null)
        {
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName(state)) wait = info.length;
        }
        yield return new WaitForSeconds(Mathf.Max(0f, wait - Time.deltaTime));
        Play(idleState);
    }

    private bool Play(string state)
    {
        if (animator == null || string.IsNullOrEmpty(state)) return false;
        if (!animator.HasState(0, Animator.StringToHash(state)))
        {
            Debug.LogWarning($"[HeartNode] Animator에 '{state}' 상태가 없어요. (이름/대소문자 확인)", this);
            return false;
        }
        animator.Play(state, 0, 0f);
        return true;
    }

    private void SetColliders(bool on)
    {
        foreach (Collider c in colliders) if (c != null) c.enabled = on;
    }

    private void PlaySfx(string sfx)
    {
        if (string.IsNullOrEmpty(sfx) || volume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, 1f, volume);
    }
}
