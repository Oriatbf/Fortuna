using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

// 플레이어의 체력을 하트 아이콘으로 화면 왼쪽 위에 보여주는 스크립트 (Prefabs/HeartCanvas)
// 체력 2 = 꽉 찬 하트 1개, 체력 1 = 반쪽 하트
// 위치/크기/간격은 프리팹에서 고침: 위치는 이 오브젝트, 간격은 HorizontalLayoutGroup, 하트 크기/모양은 Heart Template
public class HeartHealthUI : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerHealth playerHealth;   // 비워두면 자동으로 찾음
    [Tooltip("하트 한 칸 (안에 Image). 최대 체력만큼 복제돼서 나란히 놓임. 이건 에디터 미리보기용이라 실행하면 꺼짐")]
    [SerializeField] private RectTransform heartTemplate;

    [Header("하트 이미지")]
    [SerializeField] private Sprite fullHeart;    // 꽉 찬 하트
    [SerializeField] private Sprite halfHeart;    // 반쪽 하트
    [SerializeField] private Sprite emptyHeart;   // 빈 하트

    [Header("피격 효과")]
    [SerializeField] private float shakeDuration = 0.3f;    // 흔들리는 시간(초)
    [SerializeField] private float shakeStrength = 6f;      // 흔들리는 세기

    private const int HealthPerHeart = 2;   // 하트 한 개 = 체력 2
    private readonly List<Image> hearts = new List<Image>();
    private readonly List<int> lastStates = new List<int>();              // 하트의 이전 상태
    private bool initialized;                                             // 처음 그리는 중에는 흔들지 않기 위한 표시

    private void Start()
    {
        heartTemplate.gameObject.SetActive(false);
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (playerHealth == null) return;

        BuildHearts();
        playerHealth.OnHealthChanged += Refresh;   // 체력이 바뀔 때마다 Refresh가 실행되도록 연결
        Refresh();                                 // 시작할 때 한 번 그림
    }

    private void OnDestroy()
    {
        // 연결 해제 (플레이어가 이미 사라졌으면 건너뜀)
        if (playerHealth != null) playerHealth.OnHealthChanged -= Refresh;
    }

    // 최대 체력에 맞는 개수만큼 하트를 복제 (배치는 HorizontalLayoutGroup)
    private void BuildHearts()
    {
        int heartCount = Mathf.CeilToInt(playerHealth.MaxHealth / (float)HealthPerHeart);
        for (int i = 0; i < heartCount; i++)
        {
            RectTransform heart = Instantiate(heartTemplate, transform);
            heart.name = $"Heart_{i}";
            heart.gameObject.SetActive(true);
            hearts.Add(heart.GetComponentInChildren<Image>());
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

            // 체력이 줄었다면 흔들기 (칸 안의 Image만 흔들어서 레이아웃과 안 싸움)
            if (initialized && state < lastStates[i])
            {
                RectTransform icon = hearts[i].rectTransform;
                icon.DOKill(true);
                icon.DOShakeAnchorPos(shakeDuration, shakeStrength).SetUpdate(true).SetLink(icon.gameObject);
            }

            lastStates[i] = state;
        }

        initialized = true;
    }
}
