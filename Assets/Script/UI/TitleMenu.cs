using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 타이틀 오른쪽 세로 메뉴 (Assets/Prefabs/TitleMenu.prefab). 처음 모양은 Tools > Fortuna > 타이틀 메뉴 만들기.
/// 마우스를 올린 줄이 분홍 막대 + 흰 글자 + 왼쪽 반짝이로 바뀜. 누를 수 없는(interactable 끔) 줄은 흐리게.
/// 각 줄의 동작은 Button의 On Click에서 연결 (게임 시작은 IntroComic, 튜토리얼은 TitleMenu.StartTutorial,
/// 세팅은 TitleMenu.OpenSettings, 종료는 TitleMenu.Quit).
/// </summary>
public class TitleMenu : MonoBehaviour
{
    [SerializeField] private Button[] rows;
    [SerializeField] private Sprite bar;
    [SerializeField] private Sprite barSelected;
    [SerializeField] private RectTransform sparkle;
    [SerializeField] private Color textSelected = Color.white;
    [SerializeField] private Color textNormal = new(0.8f, 0.74f, 0.78f, 0.86f);
    [SerializeField] private Color textDisabled = new(0.8f, 0.74f, 0.78f, 0.35f);
    [Tooltip("메뉴와 같은 명조 글꼴로 바꿀 제목 (씬의 Title)")]
    [SerializeField] private Text title;
    [SerializeField] private string tutorialScene = "TutorialScene";

    private Text[] texts;

    private void Awake()
    {
        // ponytail: Georgia는 프로젝트에 넣을 수 없는(배포 불가) OS 글꼴이라 실행 중에 OS에서 가져옴. 없으면 기본 글꼴 그대로
        Font serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Times New Roman" }, 34);
        if (title != null) title.font = serif;

        texts = new Text[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            texts[i] = rows[i].GetComponentInChildren<Text>();
            texts[i].font = serif;
            if (!rows[i].interactable) continue;
            int k = i;
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => Select(k));
            rows[i].gameObject.AddComponent<EventTrigger>().triggers.Add(entry);
        }
        Select(0);
        sparkle.DOScale(1.15f, 0.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(sparkle.gameObject);
    }

    private void Select(int k)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            ((Image)rows[i].targetGraphic).sprite = i == k ? barSelected : bar;
            texts[i].color = i == k ? textSelected : rows[i].interactable ? textNormal : textDisabled;
        }
        sparkle.SetParent(rows[k].transform, false); // 막대와 함께 움직이고 그 위에 그려짐
        sparkle.SetAsLastSibling();
    }

    public void StartTutorial() => SceneManager.LoadScene(tutorialScene);

    // 씬에 있는 설정 창(SettingUI, 게임 안 ESC 창과 같은 것)을 엶
    public void OpenSettings()
    {
        SettingUI setting = FindAnyObjectByType<SettingUI>(FindObjectsInactive.Include);
        if (setting != null) setting.Open();
        else Debug.LogWarning("[TitleMenu] 씬에 설정 창(SettingUI)이 없어요.", this);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
