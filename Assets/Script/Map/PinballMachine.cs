using UnityEngine;

/// <summary>
/// 이벤트방 핀볼 기계. 앞에서 E를 누르면 핀볼 창(PinballUI)이 열리고, 게임은 그 창 안에서 진행됨.
/// 게임비/보상/판 모양은 창 프리팹(Resources/PinballCanvas)에서 고치면 됨. 보상 조각은 기계 앞에 떨어짐.
/// 이벤트방에 이 컴포넌트가 없으면 MapGenerator가 방 가운데에 하나 붙임.
/// </summary>
public class PinballMachine : MonoBehaviour
{
    [Tooltip("비우면 Resources/PinballCanvas")]
    [SerializeField] private PinballUI uiPrefab;
    [SerializeField] private float interactRange = 2.5f; // 기계 앞에서 이 거리 안이면 E
    [SerializeField] private Vector2 size = new(2.4f, 3.2f); // 기계 그림 크기

    private PlayerMovement player;
    private GameObject prompt;

    private Vector3 Front => transform.position + Vector3.down * (size.y * 0.5f + 0.8f); // E 안내, 보상 조각 위치

    private void Start()
    {
        if (uiPrefab == null) uiPrefab = Resources.Load<PinballUI>("PinballCanvas");
        Box("Body", size, new Color(0.45f, 0.35f, 0.7f), 2);
        Box("Screen", size - new Vector2(0.4f, 0.9f), new Color(0.08f, 0.06f, 0.12f), 3).transform.localPosition = Vector3.up * 0.2f;

        var title = EnemyHealth.CreateText("Title", transform.position + Vector3.up * 0.2f, Color.white);
        title.text = "핀볼";
        title.characterSize = 0.06f;
        title.transform.SetParent(transform, true);

        var price = EnemyHealth.CreateText("Cost", transform.position + Vector3.down * (size.y * 0.5f - 0.25f), Color.yellow);
        price.text = uiPrefab != null ? $"{uiPrefab.Cost}G" : "";
        price.characterSize = 0.04f;
        price.transform.SetParent(transform, true);

        prompt = Chest.CreatePrompt(transform, Front - transform.position, 0.45f);
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        bool near = !PinballUI.IsOpen && Time.frameCount != PinballUI.ToggledFrame && player != null
                    && Vector2.Distance(player.transform.position, Front) <= interactRange;
        prompt.SetActive(near);
        if (near && !SettingUI.IsOpen && Input.GetKeyDown(KeyCode.E)) PinballUI.Open(uiPrefab, Front);
    }

    private SpriteRenderer Box(string boxName, Vector2 boxSize, Color color, int order)
    {
        var sr = new GameObject(boxName).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.transform.localScale = new Vector3(boxSize.x, boxSize.y, 1f);
        sr.sprite = FragmentTooltip.Square;
        sr.color = color;
        sr.sortingOrder = order;
        return sr;
    }
}
