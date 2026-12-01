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
/// 튜토리얼 적은 잠든 채로 고정이라 공격하지 않음. 건너뛰기 버튼은 언제든 nextScene으로 보냄.
/// 3D(플레이어 프리팹이 Rigidbody): 배치 좌표 (x, y)는 바닥 (x, z)
/// </summary>
public class TutorialController : MonoBehaviour
{
    [Header("구성")]
    [SerializeField] private GameObject roomPrefab;
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private string nextScene = "MainScene";

    [Header("배치 (방 중심 기준. 3D면 바닥 좌표 x, z)")]
    [SerializeField] private Vector2 firstEnemy = new(6f, 0f);
    [Tooltip("상자에서 조각이 반경 3 안으로 튀어나오니, 주변이 트인 자리에 둘 것")]
    [SerializeField] private Vector2 chestSpot = new(-6.5f, 0f);
    [SerializeField] private Vector2[] finalEnemies = { new(6f, 4f), new(6f, -4f) };

    [Header("목표")]
    [SerializeField] private float moveGoal = 5f;
    [SerializeField] private int comboGoal = 3;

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
        var room = Instantiate(roomPrefab, Vector3.zero, Quaternion.identity).GetComponent<RoomController>();
        room.isCombatRoom = false;
        //room.SetupDoors(false, false, false, false); // 이어진 방이 없으니 문 자리를 전부 막음
        player = Instantiate(playerPrefab, Vector3.zero, Quaternion.identity).transform;
        player.name = "Player";
        lastPos = player.position;
    }

    private void Start()
    {
        inventory = FindAnyObjectByType<InventoryManager>();
        skipButton.onClick.AddListener(() => SceneManager.LoadScene(nextScene));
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
        if (i == steps.Count - 1) skipText.text = "게임 시작";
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
        Add("전투", $"오른쪽의 적을 처치하세요. 벽에 여러 번 튕긴 공일수록 {K("더 아프게")} 맞아요.",
            DummiesDead, () => SpawnDummies(firstEnemy));
        Add("상자", $"왼쪽 상자에 다가가 {K("E")}를 눌러 여세요.",
            () => inventory.ItemCount > 0 || FindAnyObjectByType<FieldFragment>() != null,
            () => PoolManager.Inst.Spawn<Chest>("Chest", World(chestSpot), Quaternion.identity));
        Add("조각", $"튀어나온 조각에 닿으면 주워요. 마우스를 올리면 {K("효과")}를 볼 수 있어요.", () => inventory.ItemCount > 0);
        Add("인벤토리", $"{K("I")}를 눌러 인벤토리를 여세요.", () => inventory.IsOpen);
        Add("조각 설치", $"조각을 {K("클릭")}해서 집고, 조각판의 테두리 칸에 놓으세요. {K("R")}: 회전  {K("우클릭")}: 취소",
            () => inventory.PlacedFragments.Length > 0);
        Add("공의 모양", $"붙인 모양이 곧 공의 모양이에요. {K("4x4")}를 넘으면 튕김이 줄어드니 조심하세요. {K("I")}로 닫으세요.",
            () => !inventory.IsOpen);
        Add("실전", "조각의 힘이 담긴 공으로 남은 적을 모두 처치하세요.", DummiesDead, () => SpawnDummies(finalEnemies));
        Add("준비 완료", $"튜토리얼 끝! 오른쪽 위 {K("게임 시작")} 버튼을 누르세요.", () => false);
    }

    private void Add(string title, string body, Func<bool> done, Action enter = null) =>
        steps.Add(new Step { title = title, body = body, done = done, enter = enter });

    private static string K(string key) => $"<color=#FFD36B>{key}</color>";

    // 배치 좌표 → 월드 (3D면 바닥 위)
    private Vector3 World(Vector2 spot) => is3D ? new Vector3(spot.x, 0f, spot.y) : spot;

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
            dummies.Add(enemy.GetComponent<EnemyHealth>());
        }
    }

    private bool DummiesDead() => dummies.TrueForAll(d => d == null || d.IsDead);
}
