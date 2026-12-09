using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// 보스가 깨어날 때 컷씬 (보스 루트, BossVeinSleep 옆에 붙임)
// 순서: 카메라가 보스로 이동 + 위아래 레터박스 등장 → (BossVeinSleep이 눈 뜨는 애니메이션) → 카메라가 뒤로 물러나며(돌리 아웃) 포효(소리 + 화면 흔들림)
//       → 레터박스가 빠지면서 동시에 보스가 깨어나 체력바가 나타남
// - Play Cutscene 체크를 끄거나 이 컴포넌트를 빼면 컷씬 없이 예전처럼 깨어남
//   (보스가 자는 동안 EnemySleep이 컴포넌트를 잠시 꺼 두기 때문에, 켜고 끄는 것은 체크 칸으로 함)
// - 컷씬 동안 플레이어 이동(PlayerMovement)을 막음. 공 발사 등 다른 것도 막으려면 Disable During Cutscene에 넣기
public class BossWakeCutscene : MonoBehaviour
{
    [Tooltip("끄면 컷씬 없이 깨어남")]
    [SerializeField] private bool playCutscene = true;
    public bool PlayCutscene => playCutscene;

    [Header("카메라")]
    [Tooltip("카메라가 비출 지점 (비우면 보스 위치)")]
    [SerializeField] private Transform focusPoint;
    [Tooltip("카메라가 비추는 위치를 화면 기준으로 옮김 (칸 단위). Y: + 면 화면 위쪽(보스가 아래로 내려가 보임), - 면 화면 아래쪽. X: + 면 오른쪽")]
    [SerializeField] private Vector2 focusOffset = Vector2.zero;
    [Tooltip("카메라가 보스로 이동하고 레터박스가 다 들어올 때까지 시간(초)")]
    [SerializeField] private float introTime = 1.0f;
    [Tooltip("확대 정도. 원근 카메라는 시야각(FOV)을 이만큼 줄임, 직교 카메라는 이 값의 10%만큼 Size를 줄임. 0이면 확대 없음")]
    [SerializeField] private float zoomAmount = 5f;

    [Header("레터박스 (위아래 검은 띠)")]
    [Tooltip("띠 하나의 높이 (화면 높이 대비 비율). 0.12 = 화면의 12%")]
    [SerializeField, Range(0f, 0.3f)] private float barHeight = 0.12f;
    [SerializeField] private Color barColor = Color.black;
    [Tooltip("띠가 빠지는 시간(초)")]
    [SerializeField] private float outroTime = 0.5f;

    [Header("돌리 아웃 (포효할 때 카메라가 뒤로 물러남)")]
    [Tooltip("카메라가 뒤로 물러나는 거리(칸). 0이면 돌리 아웃 없음")]
    [SerializeField] private float dollyOutDistance = 3f;
    [Tooltip("뒤로 물러나는 데 걸리는 시간(초). 짧을수록 '훅' 빠지는 느낌")]
    [SerializeField] private float dollyOutTime = 0.45f;
    [Tooltip("돌리 아웃이 시작되고 몇 초 뒤에 포효(소리 + 흔들림)를 시작할지")]
    [SerializeField] private float roarDelay = 0.25f;
    public float RoarDelay => Mathf.Max(0f, roarDelay);   // Roar() 시작부터 포효 소리까지 (창자 보스가 빔 모션 타이밍을 맞추는 데 씀)

    [Header("포효")]
    [Tooltip("포효 소리 (AudioLoader 이름, 비우면 없음)")]
    [SerializeField] private string roarSfx = "BossRoar";
    [SerializeField, Range(0f, 4f)] private float roarVolume = 1f;
    [Tooltip("Animator에 이 이름의 Trigger가 있으면 포효 애니메이션을 재생 (없으면 건너뜀)")]
    [SerializeField] private string roarTrigger = "Roar";
    [Tooltip("포효하는 시간(초). 이 동안 화면이 흔들림")]
    [SerializeField] private float roarTime = 1.2f;
    public float RoarTime => roarTime;
    [Tooltip("화면 흔들림 세기 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float roarShake = 0.6f;

    [Tooltip("켜면 포효 소리를 낼 때 Console에 과정을 적음 (소리가 안 날 때 원인 찾기용. 다 되면 끄기)")]
    [SerializeField] private bool logSound = true;

    [Header("집중선 (포효할 때 화면 가장자리에서 보스를 향하는 효과선)")]
    [SerializeField] private bool showFocusLines = true;
    [Tooltip("선 색. 어두운 방에서는 밝은 색(흰색 계열)이 잘 보임")]
    [SerializeField] private Color focusLineTint = new Color(1f, 0.95f, 0.9f, 0.75f);
    [Tooltip("선이 닿지 않는 가운데 빈 원의 크기 (화면 높이 대비). 보스가 가려지지 않을 만큼")]
    [SerializeField, Range(0.05f, 0.8f)] private float focusLineInnerRadius = 0.32f;
    [Tooltip("선 개수 (많을수록 빽빽함)")]
    [SerializeField, Range(20, 300)] private int focusLineCount = 110;
    [Tooltip("선이 바뀌어 깜빡이는 간격(초)")]
    [SerializeField] private float focusLineFlicker = 0.05f;
    [Tooltip("집중선 중심의 높이 (보스 발밑에서 위로 몇 칸). 보스 몸 가운데쯤")]
    [SerializeField] private float focusLineCenterHeight = 1.5f;
    [Tooltip("집중선 중심을 화면에서 더 옮김 (화면 높이 대비 비율). Y: + 위로 / - 아래로, X: + 오른쪽 / - 왼쪽. 예: Y 0.05 = 화면 높이의 5%만큼 위로")]
    [SerializeField] private Vector2 focusLineScreenOffset = Vector2.zero;

    [Header("컷씬 동안 막을 것")]
    [SerializeField] private bool lockPlayerMovement = true;
    [Tooltip("컷씬 동안 꺼 둘 컴포넌트 (공 발사 스크립트 등). 끝나면 원래대로 켜짐")]
    [SerializeField] private Behaviour[] disableDuringCutscene;
    [Tooltip("컷씬 동안 조각판 UI(InventoryCanvas)를 숨김. 카메라에 붙은 UI라 돌리 아웃 때 화면 속에 떠서 보스와 겹침")]
    [SerializeField] private bool hideFragmentUI = true;

    private Canvas canvas;
    private Canvas fragmentCanvas;   // 숨겨 둔 조각판 UI (끝나면 다시 켬)
    private RectTransform topBar, bottomBar;
    private Camera cam;
    private float baseFov, baseSize;
    private Behaviour playerMove;
    private bool[] wasEnabled;
    private bool playerWasEnabled;

    // ① 카메라 이동 + 레터박스 등장 (BossVeinSleep이 눈 뜨기 전에 기다림)
    public IEnumerator Intro()
    {
        if (logSound) Debug.Log("[BossWakeCutscene] ① 컷씬 시작 (카메라 이동 + 레터박스)", this);
        LockControls(true);
        running = true;
        cam = Camera.main;
        CameraFollowing.FocusOn(FocusPosition());

        if (cam != null) { baseFov = cam.fieldOfView; baseSize = cam.orthographicSize; }
        BuildBars();

        for (float t = 0f; t < introTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / introTime);
            SetBars(k);
            SetZoom(k);
            yield return null;
        }
        SetBars(1f);
        SetZoom(1f);
    }

    // 다른 스크립트가 카메라 중심을 직접 정함 (창자 보스: 머리가 나오는 구멍 → 나온 머리). 컷씬 중이면 카메라도 바로 그쪽으로
    private Vector3? focusOverride;
    private bool running;
    public void SetFocus(Vector3 worldPos)
    {
        focusOverride = worldPos;
        if (running) CameraFollowing.FocusOn(FocusPosition());
    }
    private Vector3 FocusBase => focusOverride ?? (focusPoint != null ? focusPoint.position : transform.position);

    // 카메라가 비출 바닥 위치 = 보스(또는 Focus Point) + 화면 기준 오프셋 (바닥 평면 XZ 위에서 화면의 오른쪽/위쪽 방향으로)
    private Vector3 FocusPosition()
    {
        Vector3 p = FocusBase;
        if (focusOffset == Vector2.zero) return p;
        Camera c = cam != null ? cam : Camera.main;
        Vector3 right = Vector3.right, up = Vector3.forward;   // 카메라가 없으면 월드 X / Z
        if (c != null)
        {
            right = Vector3.ProjectOnPlane(c.transform.right, Vector3.up);
            up = Vector3.ProjectOnPlane(c.transform.up, Vector3.up);
            if (right.sqrMagnitude < 1e-4f) right = Vector3.right;
            if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
            right.Normalize(); up.Normalize();
        }
        return p + right * focusOffset.x + up * focusOffset.y;
    }

    // Scene 창에서 보스를 선택하면 카메라가 비출 지점을 노란 십자로 보여줌
    private void OnDrawGizmosSelected()
    {
        Vector3 f = FocusPosition();
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(f - Vector3.right * 0.5f, f + Vector3.right * 0.5f);
        Gizmos.DrawLine(f - Vector3.forward * 0.5f, f + Vector3.forward * 0.5f);
        Gizmos.DrawWireSphere(f, 0.15f);
    }

    // ② 포효 (BossVeinSleep이 눈 뜨는 애니메이션 뒤에 기다림)
    public IEnumerator Roar(Animator animator)
    {
        // 카메라가 뒤로 '훅' 물러나고(돌리 아웃), 조금 뒤 포효
        HookDolly(true);
        float delay = Mathf.Max(0f, roarDelay);
        float total = Mathf.Max(delay + roarTime, dollyOutTime);
        bool roared = false;
        float roarStart = 0f;
        if (logSound) Debug.Log($"[BossWakeCutscene] ② 포효 단계 시작 (집중선 {(showFocusLines ? "켜짐" : "꺼짐")})", this);
        if (showFocusLines) BuildFocusLines();
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            float d = dollyOutTime > 0f ? Mathf.Clamp01(t / dollyOutTime) : 1f;
            SetDolly(1f - (1f - d) * (1f - d) * (1f - d));   // 처음에 빠르게, 끝에서 부드럽게 멈춤

            if (!roared && t >= delay)
            {
                roared = true;
                if (animator != null && !string.IsNullOrEmpty(roarTrigger) && HasTrigger(animator, roarTrigger))
                    animator.SetTrigger(roarTrigger);
                PlayRoarSound();
                CameraFollowing.Shake(roarShake);
                roarStart = t;
            }
            if (roared) UpdateFocusLines(t - roarStart);
            // 포효하는 동안 흔들림이 이어지게 조금씩 더해 줌 (뒤로 갈수록 약하게)
            if (roared && t - delay < roarTime * 0.7f) CameraFollowing.Shake(roarShake * 1.5f * Time.unscaledDeltaTime);
            yield return null;
        }
        SetDolly(1f);
        if (!roared) { PlayRoarSound(); CameraFollowing.Shake(roarShake); }
        HideFocusLines();
    }

    // ---------------- 집중선 ----------------
    // 레터박스와 같은 UI Image로 그림: 뾰족한 쐐기 그림 한 장을 선마다 돌려서 배치
    private RectTransform lineRoot;
    private RectTransform[] lineRects;
    private Image[] lineImages;
    private static Sprite wedgeSprite;
    private int lineSeed = -1;
    private bool loggedLines;

    private void BuildFocusLines()
    {
        BuildBars();
        if (lineRoot != null) return;
        var go = new GameObject("FocusLines", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        go.transform.SetSiblingIndex(0);   // 레터박스 띠보다 아래(뒤)에 그림
        lineRoot = (RectTransform)go.transform;
        lineRoot.anchorMin = lineRoot.anchorMax = Vector2.zero;   // 화면 왼쪽 아래 기준 (픽셀 좌표)
        lineRoot.pivot = new Vector2(0.5f, 0.5f);
        lineRoot.sizeDelta = Vector2.zero;

        Sprite wedge = GetWedgeSprite();
        int n = Mathf.Max(1, focusLineCount);
        lineRects = new RectTransform[n];
        lineImages = new Image[n];
        for (int i = 0; i < n; i++)
        {
            var lg = new GameObject("Line", typeof(RectTransform));
            lg.transform.SetParent(lineRoot, false);
            var img = lg.AddComponent<Image>();
            img.sprite = wedge;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);   // 뾰족한 쪽(안쪽 끝)이 기준점
            lineRects[i] = rt;
            lineImages[i] = img;
        }
        lineSeed = -1;
        SetLineAlpha(0f);
    }

    // 선 배치 다시 뽑기 (깜빡임). 선마다 방향, 시작 거리, 굵기가 무작위
    private void LayoutLines(int seed)
    {
        if (lineRects == null) return;
        lineSeed = seed;
        var rng = new System.Random(seed);
        float inner = Screen.height * focusLineInnerRadius;
        float outer = (Screen.width + Screen.height) * 1.5f;
        for (int i = 0; i < lineRects.Length; i++)
        {
            float ang = (float)(rng.NextDouble() * 360.0);
            float r0 = inner * (1f + (float)rng.NextDouble() * 0.5f);
            float w = Screen.height * Mathf.Lerp(0.006f, 0.024f, (float)rng.NextDouble());
            float a = ang * Mathf.Deg2Rad;
            var rt = lineRects[i];
            rt.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r0;
            rt.localRotation = Quaternion.Euler(0f, 0f, ang);
            rt.sizeDelta = new Vector2(outer - r0, w);
        }
    }

    // 포효 시작 후 시간 t: 빠르게 나타났다가 포효가 끝나갈 때 사라짐. 매 프레임 보스 위치를 따라감
    private void UpdateFocusLines(float t)
    {
        if (lineRoot == null) return;
        if (cam != null)
        {
            Vector3 world = FocusBase + Vector3.up * focusLineCenterHeight;
            Vector3 sp = cam.WorldToScreenPoint(world);
            lineRoot.anchoredPosition = new Vector2(sp.x, sp.y) + focusLineScreenOffset * Screen.height;
        }
        int seed = focusLineFlicker > 0f ? 1 + (int)(t / focusLineFlicker) % 4 : 1;   // 선 배치가 바뀌며 깜빡임
        if (seed != lineSeed) LayoutLines(seed);

        float fadeIn = Mathf.Clamp01(t / 0.08f);
        float fadeOut = 1f - Mathf.Clamp01((t - roarTime * 0.6f) / (roarTime * 0.35f));
        SetLineAlpha(fadeIn * fadeOut);
        if (logSound && !loggedLines && t > 0.1f)
        {
            loggedLines = true;
            Debug.Log($"[BossWakeCutscene] 집중선 표시 중: 화면 중심 {lineRoot.anchoredPosition} (화면 {Screen.width}x{Screen.height}), " +
                      $"선 {lineRects.Length}개, 색 {lineImages[0].color}", this);
        }
    }

    private void SetLineAlpha(float a)
    {
        if (lineImages == null) return;
        Color c = focusLineTint; c.a *= a;
        foreach (Image img in lineImages) if (img != null) img.color = c;
    }

    private void HideFocusLines()
    {
        if (lineRoot != null) Destroy(lineRoot.gameObject);
        lineRoot = null; lineRects = null; lineImages = null;
    }

    // 왼쪽이 뾰족하고 오른쪽으로 갈수록 굵어지는 흰색 쐐기 그림 (한 번만 만들어 모든 선이 같이 씀)
    private static Sprite GetWedgeSprite()
    {
        if (wedgeSprite != null) return wedgeSprite;
        const int w = 128, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float half = (h * 0.5f) * (x / (float)(w - 1));          // 이 x에서의 쐐기 반폭
            float d = Mathf.Abs(y + 0.5f - h * 0.5f);
            float a = Mathf.Clamp01(half - d + 0.5f);                  // 가장자리 부드럽게
            px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px); tex.Apply();
        wedgeSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), 100f);
        return wedgeSprite;
    }

    // ---------------- 돌리 (카메라를 앞뒤로 옮김) ----------------
    // CameraFollowing이 매 프레임 카메라 위치를 정하므로, 화면을 그리기 직전에 뒤로 미는 만큼만 더해 줌
    private float dollyK;      // 0 = 원래 자리, 1 = 다 물러남
    private bool dollyHooked;

    private void HookDolly(bool on)
    {
        if (on == dollyHooked) return;
        dollyHooked = on;
        if (on)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
        }
        else
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
        }
    }

    private void SetDolly(float k)
    {
        dollyK = k;
        if (cam != null && cam.orthographic) SetZoom(1f);   // 직교 카메라는 Size로 대신 (SetZoom 안에서 함께 계산)
    }

    private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || cam == null || cam.orthographic || dollyK <= 0f) return;
        appliedDolly = -c.transform.forward * (dollyOutDistance * dollyK);
        c.transform.position += appliedDolly;
    }

    // 그린 뒤에는 원래 자리로 되돌려 둠 (CameraFollowing의 계산에 섞이지 않게)
    private void OnEndCameraRendering(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || appliedDolly == Vector3.zero) return;
        c.transform.position -= appliedDolly;
        appliedDolly = Vector3.zero;
    }
    private Vector3 appliedDolly;

    private void PlayRoarSound()
    {
        if (logSound) Debug.Log($"[BossWakeCutscene] 포효 → 소리 재생 시도: '{roarSfx}' (볼륨 {roarVolume})", this);
        if (string.IsNullOrEmpty(roarSfx)) { Debug.LogWarning("[BossWakeCutscene] Roar Sfx 이름 칸이 비어 있습니다.", this); return; }
        if (roarVolume <= 0f) { Debug.LogWarning("[BossWakeCutscene] Roar Volume이 0입니다.", this); return; }
        if (AudioManager.Inst == null) { Debug.LogWarning("[BossWakeCutscene] AudioManager를 찾지 못했습니다.", this); return; }
        var caster = AudioManager.Inst.GetAudioCaster();
        AudioClip clip = caster != null ? caster.GetClip(roarSfx) : null;
        if (clip == null) { Debug.LogWarning($"[BossWakeCutscene] AudioLoader 목록에 '{roarSfx}' 이름이 없거나 Clip 칸이 비어 있습니다.", this); return; }
        if (logSound) Debug.Log($"[BossWakeCutscene] '{roarSfx}' 재생 (파일: {clip.name}, 길이 {clip.length:0.00}초)", this);
        AudioManager.Inst.PlaySFX(roarSfx, 1f, roarVolume);
    }

    // ③ 레터박스가 빠지기 시작 + 카메라를 플레이어에게 돌려보냄. 바로 끝나서, 그 순간 보스가 깨어나 체력바가 나타남
    public void Outro(MonoBehaviour host)
    {
        CameraFollowing.ReleaseFocus();
        LockControls(false);
        running = false;
        if (host != null && host.isActiveAndEnabled) host.StartCoroutine(OutroRoutine());
        else { dollyK = 0f; SetZoom(0f); HookDolly(false); DestroyBars(); }
    }

    private IEnumerator OutroRoutine()
    {
        float startDolly = dollyK;
        for (float t = 0f; t < outroTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.SmoothStep(0f, 1f, t / outroTime);
            SetBars(k);
            dollyK = startDolly * k;   // 물러났던 카메라도 함께 제자리로
            SetZoom(k);
            yield return null;
        }
        dollyK = 0f;
        SetZoom(0f);
        HookDolly(false);
        DestroyBars();
    }

    // ---------------- 레터박스 ----------------
    private void BuildBars()
    {
        if (canvas != null) return;
        var go = new GameObject("BossWakeLetterbox");
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;   // 다른 UI보다 위
        topBar = MakeBar(go.transform, "Top");
        bottomBar = MakeBar(go.transform, "Bottom");
        SetBars(0f);
    }

    private RectTransform MakeBar(Transform parent, string barName)
    {
        var go = new GameObject(barName);
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.color = barColor;
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    // k: 0 = 띠가 없음, 1 = 다 들어옴
    private void SetBars(float k)
    {
        if (topBar == null) return;
        float h = barHeight * k;
        topBar.anchorMin = new Vector2(0f, 1f - h); topBar.anchorMax = new Vector2(1f, 1f);
        bottomBar.anchorMin = new Vector2(0f, 0f);  bottomBar.anchorMax = new Vector2(1f, h);
        topBar.offsetMin = topBar.offsetMax = bottomBar.offsetMin = bottomBar.offsetMax = Vector2.zero;
    }

    private void DestroyBars()
    {
        if (canvas != null) Destroy(canvas.gameObject);
        canvas = null; topBar = bottomBar = null; lineRoot = null; lineRects = null; lineImages = null;
    }

    // 컷씬 도중 보스가 죽어 이 컴포넌트가 꺼지면 (치트 스킵 등) 조작/카메라/레터박스를 바로 되돌림
    private void OnDisable()
    {
        if (!running) return;
        running = false;
        CameraFollowing.ReleaseFocus();
        LockControls(false);
        dollyK = 0f; SetZoom(0f); HookDolly(false); DestroyBars();
    }

    private void OnDestroy()
    {
        HookDolly(false);
        DestroyBars();
        if (fragmentCanvas != null) fragmentCanvas.enabled = true;   // 컷씬 도중 보스가 사라져도 조각판 UI는 돌아옴
        dollyK = 0f;
        if (cam != null) SetZoom(0f);
    }

    // ---------------- 확대 ----------------
    private void SetZoom(float k)
    {
        if (cam == null || (zoomAmount == 0f && (dollyK == 0f || !cam.orthographic))) return;
        if (cam.orthographic) cam.orthographicSize = baseSize - zoomAmount * 0.1f * k + dollyOutDistance * 0.3f * dollyK;
        else cam.fieldOfView = baseFov - zoomAmount * k;
    }

    // ---------------- 조작 잠금 ----------------
    private void LockControls(bool locked)
    {
        if (hideFragmentUI)
        {
            if (locked)
            {
                InventoryCanvas inv = FindAnyObjectByType<InventoryCanvas>();
                fragmentCanvas = inv != null && inv.canvas != null && inv.canvas.enabled ? inv.canvas : null;
                if (fragmentCanvas != null) fragmentCanvas.enabled = false;
            }
            else if (fragmentCanvas != null) { fragmentCanvas.enabled = true; fragmentCanvas = null; }
        }

        if (lockPlayerMovement)
        {
            if (playerMove == null) playerMove = FindAnyObjectByType<PlayerMovement>();
            if (playerMove != null)
            {
                if (locked)
                {
                    playerWasEnabled = playerMove.enabled;
                    playerMove.enabled = false;
                    if (playerMove.TryGetComponent(out Rigidbody rb) && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
                }
                else if (playerWasEnabled) playerMove.enabled = true;
            }
        }

        if (disableDuringCutscene == null) return;
        if (locked) wasEnabled = new bool[disableDuringCutscene.Length];
        for (int i = 0; i < disableDuringCutscene.Length; i++)
        {
            Behaviour b = disableDuringCutscene[i];
            if (b == null) continue;
            if (locked) { wasEnabled[i] = b.enabled; b.enabled = false; }
            else if (wasEnabled != null && wasEnabled[i]) b.enabled = true;
        }
    }

    private static bool HasTrigger(Animator a, string triggerName)
    {
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.name == triggerName && p.type == AnimatorControllerParameterType.Trigger) return true;
        return false;
    }
}
