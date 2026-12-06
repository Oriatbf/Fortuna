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
    [SerializeField] private string tutorialScene = "TutorialScene";

    private Text[] texts;

    private void Awake()
    {
        // 글꼴은 실행 중에 바꾸지 않음: 각 Text에 지정한 글꼴(에셋) 그대로 → 에디터에서 보이는 모양 = 실행 화면
        texts = new Text[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            texts[i] = rows[i].GetComponentInChildren<Text>();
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
