using System;
using System.Collections.Generic;
using _Project.Pooling;
using DG.Tweening;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 튜토리얼 씬 진행 (TutorialScene의 Tutorial에 붙음).
/// 실제 게임의 방, 플레이어, 적, 상자, 인벤토리를 그대로 쓰고, 안내한 행동을 직접 하면 다음 단계로 넘어감.
/// 튜토리얼 적은 잠든 채로 고정이라 공격하지 않음. 건너뛰기 버튼은 언제든 nextScene(타이틀)으로 보냄.
/// 마지막 단계에 닿으면 returnDelay초 뒤 저절로 nextScene으로 돌아감.
/// 3D(플레이어 프리팹이 Rigidbody): 배치 좌표 (x, y)는 바닥 (x, z)
/// </summary>
public class TutorialController : MonoBehaviour
{
    [Header("구성")]
    [SerializeField] private GameObject roomPrefab;
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject enemyPrefab;
    [Tooltip("튜토리얼 상자에서 나오는 조각 (발사할 때 콤보 +1)")]
    [SerializeField] private FragmentData chestFragment;
    [SerializeField] private string nextScene = "TitleScnee";   // 끝나거나 건너뛰면 돌아갈 씬 (타이틀)
    [SerializeField] private float returnDelay = 3f;             // 마지막 단계에서 저절로 돌아가기까지(초)

    [Header("배치 (방 중심 기준. 3D면 바닥 좌표 x, z)")]
    [SerializeField] private Vector2 firstEnemy = new(6f, 0f);
    [Tooltip("상자에서 조각이 반경 3 안으로 튀어나오니, 주변이 트인 자리에 둘 것")]
    [SerializeField] private Vector2 chestSpot = new(-6.5f, 0f);
    [SerializeField] private Vector2[] finalEnemies = { new(6f, 4f), new(6f, -4f) };

    [Header("목표")]
    [SerializeField] private float moveGoal = 5f;
    [SerializeField] private int comboGoal = 3;
    [Tooltip("튜토리얼 적의 체력")]
    [SerializeField] private int dummyHealth = 5;

    [Header("UI")]
    [SerializeField] private RectTransform panel;
    [SerializeField] private Text stepText, titleText, bodyText;
    [SerializeField] private Button skipButton;
    [SerializeField] private Text skipText;

    private class Step
    {
        public string title, body;
        public Func<bool> done;
        public Action enter;
    }

    private readonly List<Step> steps = new();
    private readonly List<EnemyHealth> dummies = new();
    private int index = -1;
    private Transform player;
    private InventoryManager inventory;
    private Vector3 lastPos;
    private bool is3D;
    private float moved;

    // 다른 스크립트의 Start가 플레이어를 찾을 수 있게 Awake에서 만듦
    private void Awake()
    {
        is3D = playerPrefab.GetComponent<Rigidbody>() != null;
        var room = FindAnyObjectByType<RoomController>(); // 씬에 직접 놓은 튜토리얼 방이 있으면 그걸 씀 (없으면 roomPrefab)
        if (room == null) room = Instantiate(roomPrefab, Vector3.zero, Quaternion.identity).GetComponent<RoomController>();
        room.isCombatRoom = false;
        if (is3D) CenterRoom(room.transform);
        //room.SetupDoors(false, false, false, false); // 이어진 방이 없으니 문 자리를 전부 막음
        player = Instantiate(playerPrefab, Vector3.zero, Quaternion.identity).transform;
        player.name = "Player";
        lastPos = player.position;
    }

    private void Start()
    {
        inventory = FindAnyObjectByType<InventoryManager>();
        skipButton.onClick.AddListener(Finish);
        BuildSteps();
        Enter(0);
    }

    private void Update()
    {
        if (index < steps.Count - 1 && steps[index].done()) Enter(index + 1);
    }

    private void Enter(int i)
    {
        index = i;
        Step step = steps[i];
        step.enter?.Invoke();
        stepText.text = $"{i + 1} / {steps.Count}";
        titleText.text = step.title;
        bodyText.text = step.body;
        if (i == steps.Count - 1)
        {
            skipText.text = "타이틀로";
            Invoke(nameof(Finish), returnDelay);
        }
        if (i == 0) return;
        AudioManager.Inst.PlaySFX("UIClick");
        panel.DOKill(true);
        panel.DOPunchScale(Vector3.one * 0.04f, 0.25f, 6, 0.5f).SetLink(panel.gameObject);
    }

    private void BuildSteps()
    {
        Add("이동", $"{K("W A S D")}로 움직여 보세요.", Moved);
        Add("발사", $"{K("왼쪽 버튼")}을 누르고 있으면 조준점이 차올라요. 가득 차면 손을 떼서 공을 쏘세요.", () => Ball.Alive > 0);
        Add("콤보", $"공은 튕길 때마다 콤보가 오르고, {K("콤보만큼 피해")}를 줘요. 콤보를 {K(comboGoal.ToString())}까지 올려 보세요.",
            () => Ball.BestCombo >= comboGoal, () => Ball.BestCombo = 0);
        Add("회수", $"공이 사라져야 다음 공을 쏠 수 있어요. 날아가는 공은 {K("우클릭")}으로 바로 회수해요. 공을 쏘고 회수해 보세요.",
            () => Ball.Alive > 0 && !InventoryManager.BlocksPlayerInput && Input.GetMouseButtonDown(1));
        Add("전투", $"오른쪽 적을 처치하세요. <color=#EDE3D9>흰 점선</color>: 바로 맞히면 {K("피해 1")}\n<color=#FFD36B>금빛 선</color>: 벽에 여러 번 튕겨서 맞히면 {K("콤보만큼 피해")}",
            DummiesDead, () =>
            {
                SpawnDummies(firstEnemy);
                ShowAimGuide();
            });
        Add("상자", $"왼쪽 상자에 다가가 {K("E")}를 눌러 여세요.",
            () => inventory.ItemCount > 0 || FindAnyObjectByType<FieldFragment>() != null,
            () => PoolManager.Inst.Spawn<Chest>("Chest", World(chestSpot), Quaternion.identity).fixedFragment = chestFragment);
        Add("조각", $"튀어나온 조각에 닿으면 주워요. 마우스를 올리면 {K("효과")}를 볼 수 있어요.", () => inventory.ItemCount > 0);
        Add("인벤토리", $"{K("I")}를 눌러 인벤토리를 여세요.", () => inventory.IsOpen);
        Add("조각 설치", $"조각을 {K("클릭")}해서 집고, 조각판의 테두리 칸에 놓으세요. {K("R")}: 회전  {K("우클릭")}: 취소",
            () => inventory.PlacedFragments.Length > 0);
        Add("공의 모양", $"붙인 모양이 곧 공의 모양이에요. {K("4x4")}를 넘으면 튕김이 줄어드니 조심하세요. {K("I")}로 닫으세요.",
            () => !inventory.IsOpen);
        Add("실전", "조각의 힘이 담긴 공으로 남은 적을 모두 처치하세요. <color=#EDE3D9>흰 점선</color>과 <color=#FFD36B>금빛 선</color>을 참고하세요.", DummiesDead, () =>
            {
                SpawnDummies(finalEnemies);
                ShowAimGuide();
            });
        Add("준비 완료", $"튜토리얼 끝! 잠시 후 {K("타이틀")}로 돌아가요.", () => false);
    }

    private void Finish() => SceneManager.LoadScene(nextScene);

    private void Add(string title, string body, Func<bool> done, Action enter = null) =>
        steps.Add(new Step { title = title, body = body, done = done, enter = enter });

    private static string K(string key) => $"<color=#FFD36B>{key}</color>";

    // 배치 좌표 → 월드 (3D면 바닥 위)
    private Vector3 World(Vector2 spot) => is3D ? new Vector3(spot.x, 0f, spot.y) : spot;

    // 방을 옮겨서 바닥 윗면이 y = 0 (공·캐릭터가 서는 높이), 바닥 가운데가 원점에 오게 함
    // → 방을 어디에 어떤 모양으로 만들어도 플레이어(원점)와 배치 좌표가 방 가운데 기준으로 맞음
    private static void CenterRoom(Transform room)
    {
        Transform floor = room.Find("Floor");
        Renderer[] tiles = (floor != null ? floor : room).GetComponentsInChildren<Renderer>();
        if (tiles.Length == 0) return;
        Bounds b = tiles[0].bounds;
        foreach (Renderer r in tiles) b.Encapsulate(r.bounds);
        room.position -= new Vector3(b.center.x, b.max.y, b.center.z);
    }

    private bool Moved()
    {
        moved += Vector3.Distance(player.position, lastPos);
        lastPos = player.position;
        return moved >= moveGoal;
    }

    private void SpawnDummies(params Vector2[] spots)
    {
        dummies.Clear();
        foreach (Vector2 spot in spots)
        {
            GameObject enemy = Instantiate(enemyPrefab, World(spot), Quaternion.identity);
            if (!enemy.TryGetComponent(out EnemySleep sleep)) sleep = enemy.AddComponent<EnemySleep>();
            sleep.Locked = true; // 맞아도 깨어나지 않음
            foreach (Animator anim in enemy.GetComponentsInChildren<Animator>()) anim.speed = 0f; // 애니메이션을 멈춤 (트리거는 그대로 받음)
            var hp = enemy.GetComponent<EnemyHealth>();
            hp.MultiplyMaxHealth((float)dummyHealth / hp.MaxHealth); // 프리팹 체력과 상관없이 dummyHealth로
            dummies.Add(hp);
        }
    }

    private bool DummiesDead() => dummies.TrueForAll(d => d == null || d.IsDead);

    // 바닥에 공이 나가는 두 방향(바로 맞히기 / 벽에 튕겨 맞히기)을 그려 줌. 가장 가까운 적부터, 다 잡으면 사라짐
    private void ShowAimGuide()
    {
        if (is3D) TutorialAimGuide.Show(player, dummies);
    }
}
