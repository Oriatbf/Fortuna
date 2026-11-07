using System.Collections.Generic;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.UI;
using static UnityEditor.PlayerSettings;

// 플레이어의 체력을 하트 아이콘으로 화면 왼쪽 위에 보여주는 스크립트
// 체력 2 = 꽉 찬 하트 1개, 체력 1 = 반쪽 하트
public class HeartHealthUI : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerHealth playerHealth;   // 비워두면 자동으로 찾음

    [Header("하트 이미지")]
    [SerializeField] private Sprite fullHeart;    // 꽉 찬 하트
    [SerializeField] private Sprite halfHeart;    // 반쪽 하트
    [SerializeField] private Sprite emptyHeart;   // 빈 하트

    [Header("배치")]
    [SerializeField] private float heartSize = 64f;                    // 하트 한 개의 크기
    [SerializeField] private float spacing = 8f;                       // 하트 사이 간격
    [SerializeField] private Vector2 margin = new Vector2(24f, 24f);   // 화면 왼쪽 위 모서리에서 떨어진 거리

    [Header("피격 효과")]
    [SerializeField] private float shakeDuration = 0.3f;    // 흔들리는 시간(초)
    [SerializeField] private float shakeStrength = 6f;      // 흔들리는 세기

    private const int HealthPerHeart = 2;   // 하트 한 개 = 체력 2
    private readonly List<Image> hearts = new List<Image>();
    private readonly List<Vector2> basePositions = new List<Vector2>();   // 하트의 원래 위치
    private readonly List<float> shakeEndTimes = new List<float>();       // 흔들림이 끝나는 시각
    private readonly List<int> lastStates = new List<int>();              // 하트의 이전 상태
    private bool initialized;                                             // 처음 그리는 중에는 흔들지 않기 위한 표시

    private void Start()
    {
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth == null)
        {
            //Debug.LogWarning("HeartHealthUI: PlayerHealth를 찾지 못했습니다.");
            return;
        }

        BuildHearts();
        playerHealth.OnHealthChanged += Refresh;   // 체력이 바뀔 때마다 Refresh가 실행되도록 연결
        Refresh();                                 // 시작할 때 한 번 그림
    }

    private void OnDestroy()
    {
        // 연결 해제 (플레이어가 이미 사라졌으면 건너뜀)
        if (playerHealth != null) playerHealth.OnHealthChanged -= Refresh;
    }

    // 최대 체력에 맞는 개수만큼 하트 이미지를 만들어 나란히 배치
    private void BuildHearts()
    {
        int heartCount = Mathf.CeilToInt(playerHealth.MaxHealth / (float)HealthPerHeart);

        // 오브젝트를 화면 왼쪽 위에 고정
        RectTransform panel = (RectTransform)transform;
        panel.anchorMin = new Vector2(0f, 1f);
        panel.anchorMax = new Vector2(0f, 1f);
        panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = new Vector2(margin.x, -margin.y);
        panel.sizeDelta = new Vector2(heartCount * heartSize + (heartCount - 1) * spacing, heartSize);

        for (int i = 0; i < heartCount; i++)
        {
            GameObject go = new GameObject($"Heart_{i}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);

            Vector2 pos = new Vector2(i * (heartSize + spacing), 0f); 

            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(heartSize, heartSize);
            rt.anchoredPosition = new Vector2(i * (heartSize + spacing), 0f);

            Image img = go.GetComponent<Image>();
            img.preserveAspect = true;    // 그림 비율 유지
            img.raycastTarget = false;    // 마우스 클릭을 가로채지 않게 함 (발사 입력에 영향 없음)
            hearts.Add(img);

            basePositions.Add(pos);
            shakeEndTimes.Add(0f);
            lastStates.Add(0);
        }
    }

    // 현재 체력에 맞게 각 하트의 그림을 바꿈
    private void Refresh()
    {
        for (int i = 0; i < hearts.Count; i++)
        {
            // i번째 하트에 남은 체력: 전체 체력에서 앞쪽 하트들이 가져간 만큼을 뺀 값
            int state = playerHealth.CurrentHealth - i * HealthPerHeart;

            if (state >= HealthPerHeart) hearts[i].sprite = fullHeart;
            else if (state == 1) hearts[i].sprite = halfHeart;
            else hearts[i].sprite = emptyHeart;

            // 체력이 줄었다면 흔들기 시작
            if (initialized && state < lastStates[i])
                shakeEndTimes[i] = Time.unscaledTime + shakeDuration;

            lastStates[i] = state;
        }

        initialized = true;
    }

    // 흔들리는 중인 하트를 매 프레임 조금씩 움직임
    private void Update()
    {
        for (int i = 0; i < hearts.Count; i++)
        {
            if (shakeEndTimes[i] <= 0f) continue;   // 흔들리는 중이 아니면 건너뜀

            RectTransform rt = (RectTransform)hearts[i].transform;
            float timeLeft = shakeEndTimes[i] - Time.unscaledTime;

            if (timeLeft > 0f)
            {
                // 남은 시간이 줄수록 약하게 흔들림
                float strength = shakeStrength * (timeLeft / shakeDuration);
                rt.anchoredPosition = basePositions[i] + Random.insideUnitCircle * strength;
            }
            else
            {
                rt.anchoredPosition = basePositions[i];   // 끝나면 원래 자리로
                shakeEndTimes[i] = 0f;
            }
        }
    }
}