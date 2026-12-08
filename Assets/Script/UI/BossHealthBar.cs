using UnityEngine;
using UnityEngine.UI;

// 보스 체력바를 보여주는 스크립트
// 보스가 아직 없으면 체력바를 숨기고, 보스가 나타나면 보여주고, 죽으면 숨긴다.
// 사용: Canvas 아래의 BossHealthBar 오브젝트(틀 그림이 있는 오브젝트)에 붙인다.
public class BossHealthBar : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private EnemyHealth boss;     // 비워두면 BossController가 붙은 보스를 자동으로 찾음
    [SerializeField] private Image fillImage;      // 빨간 채움 이미지
    [SerializeField] private GameObject root;      // 켜고 끌 대상 (비워두면 이 오브젝트 전체)

    [Header("창자 보스용 그림 (비워두면 기본 그림 그대로)")]
    [SerializeField] private Image frameImage;        // 틀 그림 Image (비워두면 이 오브젝트의 Image)
    [SerializeField] private Sprite gutFrameSprite;   // 창자 보스 틀 (BossHealthBar_Frame_Gut)
    [SerializeField] private Sprite gutFillSprite;    // 창자 보스 채움 (BossHealthBar_Fill_Magma)

    [Header("2페이즈 진입 연출 (체력이 절반이 되면 채움이 깜빡임)")]
    [SerializeField] private float blinkDuration = 3f;       // 깜빡이는 시간(초)
    [SerializeField] private float blinkInterval = 0.15f;    // 켜졌다 꺼지는 간격(초). 작을수록 빠르게 깜빡임

    [Header("움직임")]
    [SerializeField] private float fillSpeed = 1.5f;       // 채움이 줄어드는 속도
    [SerializeField] private float hideDelayAfterDeath = 1.5f;   // 보스가 죽은 뒤 체력바가 사라지기까지의 시간
    [SerializeField] private float searchInterval = 0.5f;  // 보스를 아직 못 찾았을 때 다시 찾는 간격(초)

    [Header("이번에 입은 피해 (빨간 채움 뒤에 흰색으로 남았다가 닳음)")]
    [SerializeField] private float hitDropSpeed = 4f;   // 맞았을 때 빨간 채움이 줄어드는 속도 (빨라야 흰 부분이 드러남)
    [SerializeField] private float trailDelay = 0.4f;   // 마지막으로 맞은 뒤 흰 부분이 줄기 시작하기까지(초). 연달아 맞으면 계속 쌓임
    [SerializeField] private float trailSpeed = 0.5f;   // 흰 부분이 줄어드는 속도 (1이면 1초에 체력바 전체)
    [SerializeField] private Color trailColor = new Color(1f, 0.96f, 0.92f, 0.95f);

    private float shown = 1f;        // 지금 화면에 보이는 채움 비율
    private Image trailImage;        // 빨간 채움 뒤의 흰 바 (이번에 입은 피해)
    private float trailShown = 1f;   // 흰 바 비율
    private float lastTarget = 1f;   // 지난 프레임 체력 비율 (줄었으면 새로 맞은 것)
    private float trailWaitUntil;    // 이 시각까지 흰 바는 그대로
    private float nextSearchTime;
    private float hideTime = -1f;
    private BossController bossController;
    private Coroutine blinkRoutine;
    private bool bossWasFound;       // 보스를 한 번이라도 찾았는지 (삭제된 뒤에도 기억하기 위해)
    private Sprite defaultFrameSprite;   // 처음에 들어 있던 틀 그림 (심장/슬라임 보스용)
    private Sprite defaultFillSprite;    // 처음에 들어 있던 채움 그림

    private void Awake()
    {
        if (root == null) root = gameObject;
        if (frameImage == null) frameImage = GetComponent<Image>();
        if (frameImage != null) defaultFrameSprite = frameImage.sprite;
        if (fillImage != null) defaultFillSprite = fillImage.sprite;

        // 채움 이미지를 가로로 줄어드는 방식으로 자동 설정
        if (fillImage != null)
        {
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;

            // 같은 자리, 같은 모양의 흰 바를 빨간 채움 바로 뒤에 깜 (빨간 채움이 줄면 그만큼 흰색이 드러남)
            trailImage = Instantiate(fillImage, fillImage.transform.parent);
            trailImage.name = "DamageTrail";
            trailImage.transform.SetSiblingIndex(fillImage.transform.GetSiblingIndex());
            Sprite white = EnemyHitFlash.GetWhiteSprite(fillImage.sprite);
            if (white != null) trailImage.sprite = white;
            trailImage.color = trailColor;
        }
    }

    private void Start()
    {
        SetVisible(false);   // 보스를 찾을 때까지 숨김
    }

    private void Update()
    {
        float target;
        bool dead;

        if (boss != null)
        {
            target = boss.HealthRatio;
            dead = boss.IsDead;
        }
        else if (bossWasFound)
        {
            // 보스 오브젝트가 이미 삭제됨 (사망 직후 바로 지워지는 경우) -> 죽은 것으로 보고 0까지 줄임
            target = 0f;
            dead = true;
        }
        else
        {
            // 보스를 아직 못 찾았으면 일정 간격으로 찾음
            if (Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + searchInterval;
                BossController found = FindAnyObjectByType<BossController>();

                // 보스가 잠든 동안(EnemySleep)에는 체력바를 안 보여주고, 깨어나면 보여줌
                EnemySleep sleep = found != null ? found.GetComponent<EnemySleep>() : null;
                bool asleep = sleep != null && sleep.IsAsleep;

                if (found != null && found.enabled && !asleep)
                {
                    boss = found.GetComponent<EnemyHealth>();
                    bossController = found;
                    bossController.OnPhase2Started += OnBossPhase2;   // 2페이즈 진입 신호 받기
                    bossWasFound = true;
                    shown = trailShown = lastTarget = 1f;
                    hideTime = -1f;
                    ApplySkin(false);
                    SetVisible(true);
                }
                else if (found == null)
                {
                    // 하트 보스가 없으면 슬라임 보스를 찾음 (분신 말고 원본의 체력을 보여줌)
                    foreach (SlimeBossController sl in FindObjectsByType<SlimeBossController>(FindObjectsSortMode.None))
                    {
                        if (sl.IsClone) continue;
                        EnemySleep ss = sl.GetComponent<EnemySleep>();
                        if (ss != null && ss.IsAsleep) continue;
                        boss = sl.GetComponent<EnemyHealth>();
                        bossWasFound = true;
                        shown = trailShown = lastTarget = 1f;
                        hideTime = -1f;
                        ApplySkin(false);
                        SetVisible(true);
                        break;
                    }
                    // 창자 보스(2챕터)는 3페이즈(머리 체력)부터 보여 줌
                    if (!bossWasFound)
                        foreach (IntestineBossDirector gut in FindObjectsByType<IntestineBossDirector>(FindObjectsSortMode.None))
                        {
                            if (!gut.InPhase3 || gut.IsDying) continue;
                            boss = gut.GetComponent<EnemyHealth>();
                            bossWasFound = true;
                            shown = trailShown = lastTarget = 1f;
                            hideTime = -1f;
                            ApplySkin(true);
                            SetVisible(true);
                            break;
                        }
                }
            }
            return;
        }

        // 체력 비율로 채움을 맞춤: 줄 때는 빨리 (흰 바가 드러나게), 회복할 때는 부드럽게
        if (target < lastTarget - 0.0001f) trailWaitUntil = Time.time + trailDelay; // 새로 맞음: 흰 바는 잠시 그대로
        lastTarget = target;
        float speed = target < shown ? Mathf.Max(fillSpeed, hitDropSpeed) : fillSpeed;
        shown = Mathf.MoveTowards(shown, target, speed * Time.deltaTime);
        if (fillImage != null) fillImage.fillAmount = shown;

        // 흰 바: 빨간 채움보다 위에 있는 동안 기다렸다가 따라 내려감. 회복하면 흰 부분 없이 같이 올라감
        if (trailShown <= shown) trailShown = shown;
        else if (Time.time >= trailWaitUntil) trailShown = Mathf.MoveTowards(trailShown, shown, trailSpeed * Time.deltaTime);
        if (trailImage != null) trailImage.fillAmount = trailShown;

        // 보스가 죽으면 채움이 0까지 줄어든 뒤, 잠시 있다가 체력바를 숨김
        if (dead)
        {
            if (shown <= 0f && hideTime < 0f) hideTime = Time.time + hideDelayAfterDeath;
            if (hideTime >= 0f && Time.time >= hideTime)
            {
                SetVisible(false);

                // 다음 보스가 나타나면 다시 보여줄 수 있도록 초기화
                if (bossController != null) bossController.OnPhase2Started -= OnBossPhase2;
                boss = null;
                bossController = null;
                bossWasFound = false;
                hideTime = -1f;
            }
        }
    }

    private void OnDestroy()
    {
        if (bossController != null) bossController.OnPhase2Started -= OnBossPhase2;
    }

    // 보스가 2페이즈에 들어가면 남은 체력을 잠시 깜빡이게 함
    private void OnBossPhase2()
    {
        if (fillImage == null) return;
        if (blinkRoutine != null) StopCoroutine(blinkRoutine);
        blinkRoutine = StartCoroutine(BlinkRoutine());
    }

    //private System.Collections.IEnumerator BlinkRoutine()
    //{

    //    float elapsed = 0f;
    //    while (elapsed < blinkDuration)
    //    {
    //        fillImage.enabled = !fillImage.enabled;   // 껐다 켰다를 번갈아 함
    //        yield return new WaitForSeconds(blinkInterval);
    //        elapsed += blinkInterval;
    //    }

    //    fillImage.enabled = true;   // 끝나면 반드시 켜진 상태로
    //    blinkRoutine = null;
    //}

    private System.Collections.IEnumerator BlinkRoutine()
    {
        Sprite normal = fillImage.sprite;
        Sprite white = EnemyHitFlash.GetWhiteSprite(normal);   // 같은 모양의 흰색 그림
        if (white == null) white = normal;

        float elapsed = 0f;
        bool showWhite = true;
        while (elapsed < blinkDuration)
        {
            fillImage.sprite = showWhite ? white : normal;   // 흰색 <-> 원래 빨간색을 번갈아 보여줌
            showWhite = !showWhite;
            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        fillImage.sprite = normal;   // 끝나면 반드시 원래 색으로
        blinkRoutine = null;
    }

    // 보스 종류에 맞춰 틀과 채움 그림을 바꿈 (gut = 창자 보스)
    private void ApplySkin(bool gut)
    {
        // 깜빡이는 중이었다면 멈춤 (깜빡임이 예전 그림으로 되돌려 놓지 않도록)
        if (blinkRoutine != null) { StopCoroutine(blinkRoutine); blinkRoutine = null; }

        Sprite frame = gut && gutFrameSprite != null ? gutFrameSprite : defaultFrameSprite;
        Sprite fill = gut && gutFillSprite != null ? gutFillSprite : defaultFillSprite;

        if (frameImage != null && frame != null) frameImage.sprite = frame;
        if (fillImage != null && fill != null)
        {
            fillImage.sprite = fill;
            fillImage.fillAmount = 1f;
        }
        // 흰 바도 새 채움 모양에 맞춘 흰 그림으로 바꿈
        if (trailImage != null && fill != null)
        {
            Sprite white = EnemyHitFlash.GetWhiteSprite(fill);
            trailImage.sprite = white != null ? white : fill;
            trailImage.color = trailColor;
            trailImage.fillAmount = 1f;
        }
    }

    private void SetVisible(bool visible)
    {
        if (root == gameObject)
        {
            // 이 스크립트가 붙은 오브젝트를 끄면 Update도 멈추므로, 자식들만 켜고 끔
            foreach (Transform child in transform) child.gameObject.SetActive(visible);
            Image self = GetComponent<Image>();
            if (self != null) self.enabled = visible;
        }
        else
        {
            root.SetActive(visible);
        }
    }
}