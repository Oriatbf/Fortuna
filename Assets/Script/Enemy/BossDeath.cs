using System.Collections;
using UnityEngine;

// 보스 사망 연출
// 사용: 보스 루트 오브젝트(EnemyHealth가 붙은 것)에 붙인다. EnemyHealth가 사망할 때 알아서 불러 준다.
[DisallowMultipleComponent]
public class BossDeath : MonoBehaviour
{
    [Header("시간 정지")]
    [SerializeField] private bool freezeTime = true;             // 마지막 공격을 맞으면 연출 동안 시간을 멈춤

    [Header("1차 파티클")]
    [SerializeField] private ParticleSystem firstParticles;      // 보스의 자식으로 둔 Particle System (평소엔 꺼 둠)
    [SerializeField] private string firstSound = "BossDeath_Pabak";   // AudioLoader 이름
    [SerializeField] private float firstDuration = 0.9f;         // 1차 파티클이 나오는 시간(초, 멈춘 시간과 무관한 실제 시간)

    [Header("잠시 대기")]
    [SerializeField] private float pauseBetween = 0.6f;          // 1차와 2차 사이에 가만히 있는 시간(초)

    [Header("2차 파티클")]
    [SerializeField] private ParticleSystem secondParticles;     // 1차와 같은 것을 써도 되고, 더 크게 만든 다른 것을 써도 됨
    [SerializeField] private string secondSound = "BossDeath_Pabak";  // AudioLoader 이름
    [SerializeField] private float secondDuration = 0.8f;

    [Header("잠시 대기 2")]
    [SerializeField] private float pauseBetween2 = 0.6f;         // 2차와 3차 사이에 가만히 있는 시간(초)

    [Header("3차 파티클 (보스가 죽는 순간. 더 크게 터지게 하면 좋음)")]
    [SerializeField] private ParticleSystem thirdParticles;      // 비워두면 3차는 없이 2차 뒤에 바로 죽음
    [SerializeField] private string thirdSound = "BossDeath_Shatter"; // AudioLoader 이름
    [SerializeField] private float thirdDuration = 1.0f;         // 3차 파티클과 반짝임이 이어지는 시간(초). 죽는 모션과 동시에 진행됨

    [Header("파티클이 나오는 동안의 반짝임")]
    [SerializeField] private float flashInterval = 0.15f;        // 이 간격마다 보스가 하얗게 반짝임 (0이면 파티클이 시작될 때 한 번만)

    [Header("죽는 모션")]
    [SerializeField] private Animator animator;                  // 비워두면 자식(Visual)에서 자동으로 찾음
    [SerializeField] private string dieTrigger = "Die";          // Animator의 Trigger 이름
    [SerializeField] private float deflateDuration = 0.85f;      // 죽음 애니메이션 길이 (10프레임 ÷ Samples 12)
    [SerializeField] private Color fallbackDeadColor = new Color(0.55f, 0.3f, 0.65f);   // Animator에 Die가 없을 때 코드로 입힐 색

    [Header("시체 정리")]
    [SerializeField] private float corpseHold = 2f;              // 쭈그러든 뒤 그대로 남아 있는 시간(초)
    [SerializeField] private float fadeDuration = 1f;            // 서서히 사라지는 시간(초)

    [Header("카메라")]
    [SerializeField] private bool focusCamera = true;            // 사망 연출 동안 카메라가 보스를 비추고, 끝나면 플레이어에게 돌아감 (CameraFollowing 필요)

    [Header("소리")]
    [SerializeField, Range(0f, 4f)] private float soundVolume = 1f;   // 1보다 크게 하면 같은 소리를 겹쳐 재생해서 더 크게 들리게 함 (Unity의 볼륨은 1이 최대라서)

    // 이 시간이 지나면 오브젝트를 지움 (EnemyHealth가 사용). 시간이 멈춘 구간은 포함하되, 더 길게 잡아 안전하게 둠
    public float TotalDuration =>
        firstDuration + pauseBetween + secondDuration + pauseBetween2 + deflateDuration + corpseHold + fadeDuration + 1f;

    private SpriteRenderer sprite;
    private Transform visual;
    private EnemyHitFlash hitFlash;
    private bool started;
    private bool hasDieTrigger;
    private bool timeFrozenByMe;

    // EnemyHealth.Die()가 부름
    public void Begin()
    {
        if (started) return;
        started = true;

        sprite = EnemyHitFlash.FindBodySprite(gameObject);
        if (sprite != null) visual = sprite.transform;
        hitFlash = GetComponent<EnemyHitFlash>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.name == dieTrigger && p.type == AnimatorControllerParameterType.Trigger)
                    hasDieTrigger = true;
        }

        ClearHazards();
        StartCoroutine(Sequence());
    }

    // 보스가 만든 위험한 것들과 소환수를 전부 지움
    private void ClearHazards()
    {
        foreach (RangedEnemyProjectile p in FindObjectsByType<RangedEnemyProjectile>())
            if (p != null) Destroy(p.gameObject);

        foreach (RangedEnemyProjectile3D p in FindObjectsByType<RangedEnemyProjectile3D>())   // 3D 투사체
            if (p != null) Destroy(p.gameObject);

        foreach (BloodGlob g in FindObjectsByType<BloodGlob>())
            if (g != null) Destroy(g.gameObject);

        BloodPuddle.ClearAll();

        EnemyHealth self = GetComponent<EnemyHealth>();
        foreach (EnemyHealth e in FindObjectsByType<EnemyHealth>())
            if (e != null && e != self) Destroy(e.gameObject);
    }

    private bool cameraHeld;

    private void ReleaseCamera()
    {
        if (!cameraHeld) return;
        cameraHeld = false;
        CameraFollowing.ReleaseFocus();
    }

    private IEnumerator Sequence()
    {
        if (sprite == null) { yield return new WaitForSecondsRealtime(TotalDuration); yield break; }

        // ---- 카메라가 보스를 비춤 (몸 그림의 한가운데) ----
        if (focusCamera)
        {
            CameraFollowing.FocusOn(sprite.bounds.center);
            cameraHeld = true;
        }

        // ---- 0. 시간 정지 ----
        if (freezeTime) { Time.timeScale = 0f; timeFrozenByMe = true; }

        // ---- 1. 1차 파티클 ----
        yield return Stage(firstParticles, firstSound, firstDuration);

        // ---- 2. 잠시 대기 (시간이 멈춰 있으므로 실제 시간으로 기다림) ----
        yield return new WaitForSecondsRealtime(pauseBetween);

        // ---- 3. 2차 파티클 ----
        yield return Stage(secondParticles, secondSound, secondDuration);

        // ---- 3-2. 잠시 대기 후 3차 (있을 때만) ----
        bool hasThird = thirdParticles != null || !string.IsNullOrEmpty(thirdSound);
        if (hasThird) yield return new WaitForSecondsRealtime(pauseBetween2);

        // ---- 4. 시간이 다시 흐르고 죽는 모션 (3차 파티클과 동시에 시작) ----
        ResumeTime();
        sprite.color = Color.white;   // 2페이즈 색 등을 지우고 그림 본래 색(자주색 변화)이 보이게 함
        if (hasThird) StartCoroutine(Stage(thirdParticles, thirdSound, thirdDuration));

        if (animator != null && hasDieTrigger)
        {
            animator.speed = 1f;
            animator.SetTrigger(dieTrigger);
            yield return new WaitForSeconds(deflateDuration + corpseHold);
        }
        else
        {
            if (animator != null) animator.speed = 1f;
            yield return DeflateByCode();
            yield return new WaitForSeconds(corpseHold);
        }

        // ---- 5. 서서히 사라짐 ----
        float f = 0f;
        Color c = sprite.color;
        while (f < fadeDuration)
        {
            f += Time.deltaTime;
            c.a = 1f - Mathf.Clamp01(f / fadeDuration);
            sprite.color = c;
            yield return null;
        }

        // ---- 6. 연출 끝: 카메라가 플레이어에게 돌아감 ----
        ReleaseCamera();
    }

    // 파티클 한 번: 파티클과 효과음을 시작하고, 정해진 시간 동안 보스를 반짝이게 함 (실제 시간 기준)
    private IEnumerator Stage(ParticleSystem ps, string sound, float duration)
    {
        if (ps != null)
        {
            ps.gameObject.SetActive(true);
            ParticleSystem.MainModule main = ps.main;
            main.useUnscaledTime = true;   // 시간이 멈춰 있어도 파티클은 움직이게 함
            ps.Play();
        }
        PlaySound(sound);

        float elapsed = 0f;
        float nextFlash = 0f;
        bool flashedOnce = false;
        while (elapsed < duration)
        {
            bool timeToFlash = flashInterval > 0f ? elapsed >= nextFlash : !flashedOnce;
            if (timeToFlash)
            {
                if (hitFlash != null) hitFlash.Flash();
                nextFlash = elapsed + flashInterval;
                flashedOnce = true;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // 볼륨이 1을 넘으면 같은 소리를 여러 겹 겹쳐서 재생 (예: 2.5 -> 1, 1, 0.5)
    private void PlaySound(string sfx)
    {
        if (string.IsNullOrEmpty(sfx) || soundVolume <= 0f) return;
        AudioManager.Inst.PlaySFX(sfx, 1f, soundVolume);
    }

    private void ResumeTime()
    {
        if (timeFrozenByMe)
        {
            Time.timeScale = 1f;
            timeFrozenByMe = false;
        }
    }

    // 연출 도중 오브젝트가 사라지거나 장면이 바뀌어도 시간이 멈춘 채로 남지 않게 함
    private void OnDisable() { ResumeTime(); }
    private void OnDestroy() { ResumeTime(); ReleaseCamera(); }

    // Animator에 Die 트리거가 없을 때 대신 코드로 쭈그러뜨림 (몸을 납작하게 + 자주색)
    private IEnumerator DeflateByCode()
    {
        Vector3 baseScale = visual.localScale;
        Vector3 basePos = visual.localPosition;
        float bottom = sprite.sprite != null ? sprite.sprite.bounds.min.y * baseScale.y : 0f;   // 발바닥 위치(로컬)

        float t = 0f;
        while (t < deflateDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / deflateDuration);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);   // 처음엔 빠르게, 끝엔 천천히
            float sy = Mathf.Lerp(1f, 0.53f, e);
            float sx = Mathf.Lerp(1f, 1.2f, e);

            visual.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
            visual.localPosition = basePos + new Vector3(0f, (1f - sy) * bottom, 0f);   // 바닥은 그대로 두고 위만 내려옴
            sprite.color = Color.Lerp(Color.white, fallbackDeadColor, e);
            yield return null;
        }
    }
}