using System.Collections.Generic;
using UnityEngine;
using _Project.Pooling;

public enum RoomType { Start, Combat, Shop, End }

[System.Serializable]
public class StageSetting
{
    [Header("이 스테이지에 순서대로 생성할 방 프리팹 목록")]
    [Tooltip("0번(시작방)부터 마지막(보스방)까지 입력한 순서대로 일렬 생성됩니다.")]
    public GameObject[] roomPrefabs;

    [Header("이 스테이지의 보스 프리팹")]
    [Tooltip("마지막 방(보스방)의 BossSpawnPoint에 소환될 보스 프리팹")]
    public GameObject bossPrefab;

    [Header("이 스테이지에 나올 몬스터 종류 (균등 스폰)")]
    public GameObject[] enemyPrefabs;

    [Header("전투방 하나당 스폰될 최소/최대 마리수")]
    public int minEnemiesPerRoom = 2;
    public int maxEnemiesPerRoom = 4;

    [Header("일반 전투방 보상 상자 설정")]
    [Tooltip("체크 시 이 스테이지의 일반 전투방 클리어 후 보상 상자가 스폰됩니다.")]
    public bool spawnChestInCombatRoom = true;
}

public class MapGenerator : MonoBehaviour
{
    [Header("스테이지 설정")]
    public int currentStage = 1;

    [Tooltip("Stage Settings 배열 개수에 맞춰 자동으로 설정됩니다.")]
    public int maxStage = 1;

    [Header("방 배치 간격")]
    [Tooltip("방 사이 간격 (X, Z는 고정하고 Y축으로만 일렬 분리)")]
    public Vector3 roomSpacing = new Vector3(0f, 30f, 0f);

    [Header("스테이지별 방 순서, 보스 및 난이도 설정")]
    [Tooltip("원하는 스테이지 개수만큼 Size를 입력하고, 각 스테이지 안에 방 프리팹과 보스를 설정해주세요.")]
    public StageSetting[] stageSettings;

    [Header("엘리트 (일반 전투방마다 1마리)")]
    [Tooltip("전투방마다 엘리트로 만들 적 수 (0이면 없음)")]
    public int elitesPerRoom = 1;
    public float eliteHealthMultiplier = 3f;
    public float eliteScale = 1.35f;
    public Color eliteTint = new Color(1f, 0.45f, 0.45f);
    [Tooltip("원거리 엘리트: 투사체 크기 배율 (맞는 판정도 같이 커짐)")]
    public float eliteProjectileScale = 1.8f;
    [Tooltip("근접 엘리트: 이동(돌진) 속도 배율")]
    public float eliteSpeedMultiplier = 1.5f;
    [Tooltip("폭탄 엘리트: 폭발 범위 배율")]
    public float eliteBombRadiusMultiplier = 1.6f;
    [Tooltip("서포트 엘리트: 한 번에 보호막을 거는 적 수")]
    public int eliteShieldTargets = 2;

    [Header("공용 스폰 프리팹")]
    public GameObject playerPrefab;
    public GameObject[] obstaclePrefabs;

    [Header("Hierarchy")]
    public Transform mapParent;

    private readonly List<GameObject> spawnedObjects = new List<GameObject>();
    private readonly List<GameObject> enemyShuffleBag = new List<GameObject>();
    private GameObject currentPlayerInstance;
    private RoomController startRoomController;

    private void OnValidate()
    {
        if (stageSettings != null && stageSettings.Length > 0)
        {
            maxStage = stageSettings.Length;
            currentStage = Mathf.Clamp(currentStage, 1, maxStage);
        }
    }

    private void Start()
    {
        GenerateStage();
    }

    public void GenerateStage()
    {
        ClearLeftoverItems();

        // 기존 스테이지 오브젝트 즉시 비활성화 후 파괴
        foreach (GameObject obj in spawnedObjects)
        {
            if (obj != null)
            {
                obj.SetActive(false);
                Destroy(obj);
            }
        }
        spawnedObjects.Clear();
        enemyShuffleBag.Clear();
        startRoomController = null;

        if (stageSettings == null || stageSettings.Length == 0)
        {
            Debug.LogWarning("[MapGenerator] Stage Settings가 비어 있습니다. 스테이지 개수를 설정해주세요.");
            return;
        }

        maxStage = stageSettings.Length;
        int stageIndex = Mathf.Clamp(currentStage - 1, 0, stageSettings.Length - 1);
        StageSetting currentSetting = stageSettings[stageIndex];

        if (currentSetting.roomPrefabs == null || currentSetting.roomPrefabs.Length == 0)
        {
            Debug.LogWarning($"[MapGenerator] Stage {currentStage}의 Room Prefabs 목록이 비어 있습니다.");
            return;
        }

        // 비어있지 않은 프리팹만 입력된 순서대로 수집
        List<GameObject> orderedPrefabs = new List<GameObject>();
        for (int i = 0; i < currentSetting.roomPrefabs.Length; i++)
        {
            if (currentSetting.roomPrefabs[i] != null)
                orderedPrefabs.Add(currentSetting.roomPrefabs[i]);
        }

        if (orderedPrefabs.Count == 0)
        {
            Debug.LogWarning($"[MapGenerator] Stage {currentStage}에 유효한 방 프리팹이 없습니다.");
            return;
        }

        List<GameObject> stageRooms = new List<GameObject>();
        List<RoomController> controllers = new List<RoomController>();
        GameObject playerRoomObj = null;

        for (int i = 0; i < orderedPrefabs.Count; i++)
        {
            Vector3 spawnPos = roomSpacing * i;
            GameObject roomObj = Instantiate(orderedPrefabs[i], spawnPos, Quaternion.identity);

            if (mapParent != null)
            {
                roomObj.transform.SetParent(mapParent, true);
            }

            spawnedObjects.Add(roomObj);
            stageRooms.Add(roomObj);

            RoomController ctrl = roomObj.GetComponent<RoomController>();
            controllers.Add(ctrl);

            bool isFirstRoom = (i == 0);
            bool isLastRoom = (i == orderedPrefabs.Count - 1);

            if (isFirstRoom)
            {
                playerRoomObj = roomObj;
                startRoomController = ctrl;
            }

            SetupRoomContents(roomObj, ctrl, spawnPos, isFirstRoom, isLastRoom, currentSetting);
        }

        Physics.SyncTransforms();

        // 입력된 순서대로 0번 -> 1번 -> 2번 ... 일자형 연결
        for (int i = 0; i < controllers.Count; i++)
        {
            if (controllers[i] == null) continue;
            RoomController nextRoom = (i < controllers.Count - 1) ? controllers[i + 1] : null;
            controllers[i].InitRoom(new Vector2Int(0, i), nextRoom);
        }

        // 플레이어가 존재하는 첫 번째 방만 활성화하고 뒤의 방들은 전부 비활성화
        for (int i = 0; i < stageRooms.Count; i++)
        {
            GameObject roomObj = stageRooms[i];
            if (roomObj == null) continue;

            bool isPlayerRoom = (roomObj == playerRoomObj);
            RoomController ctrl = controllers[i];

            if (ctrl != null)
                ctrl.SetRoomActive(isPlayerRoom);
            else
                roomObj.SetActive(isPlayerRoom);
        }

        Physics.SyncTransforms();
        EnterStartRoom();
    }

    private void SetupRoomContents(
        GameObject roomObj,
        RoomController ctrl,
        Vector3 centerPos,
        bool isFirstRoom,
        bool isLastRoom,
        StageSetting setting)
    {
        bool hasShop = roomObj.GetComponentInChildren<ShopController>(true) != null;

        // 1. 방 타입, 전투 여부 및 상자 스폰 여부 정리
        if (ctrl != null)
        {
            ctrl.isEndRoom = isLastRoom;

            if (isLastRoom)
            {
                ctrl.roomType = RoomType.End;
                ctrl.spawnRewardChest = true;
            }
            else if (hasShop || ctrl.roomType == RoomType.Shop)
            {
                ctrl.roomType = RoomType.Shop;
                ctrl.isCombatRoom = false;
                ctrl.spawnRewardChest = false;
            }
            else if (isFirstRoom && !ctrl.isCombatRoom)
            {
                ctrl.roomType = RoomType.Start;
                ctrl.spawnRewardChest = false;
            }
            else if (ctrl.isCombatRoom)
            {
                ctrl.roomType = RoomType.Combat;
                ctrl.spawnRewardChest = setting.spawnChestInCombatRoom;
            }
        }

        // 2. 첫 번째 방이면 플레이어 스폰 또는 이동
        if (isFirstRoom)
        {
            Vector3 spawnPos = ctrl != null ? ctrl.GetEntryPosition() : centerPos;
            Transform customPoint = roomObj.transform.Find("PlayerSpawnPoint");
            if (customPoint != null) spawnPos = customPoint.position;

            if (currentPlayerInstance == null)
            {
                PlayerMovement existingPlayer = FindAnyObjectByType<PlayerMovement>();
                if (existingPlayer != null)
                    currentPlayerInstance = existingPlayer.gameObject;
            }

            if (currentPlayerInstance == null && playerPrefab != null)
            {
                currentPlayerInstance = Instantiate(playerPrefab, spawnPos, Quaternion.identity);
                currentPlayerInstance.name = "Player";
            }
            else if (currentPlayerInstance != null)
            {
                WarpPlayer(currentPlayerInstance, spawnPos);
            }
        }

        // 3. 마지막 방(보스방) 콘텐츠 스폰 - 스테이지별 지정된 보스 소환
        if (isLastRoom)
        {
            if (ctrl == null || ctrl.isCombatRoom)
            {
                Transform bossPoint = roomObj.transform.Find("BossSpawnPoint");
                if (setting.bossPrefab != null)
                {
                    Vector3 bossPos = bossPoint != null ? bossPoint.position : centerPos;
                    GameObject boss = Instantiate(setting.bossPrefab, bossPos, Quaternion.identity);
                    boss.transform.SetParent(roomObj.transform, true);
                    spawnedObjects.Add(boss);

                    if (ctrl != null) ctrl.AddEnemy(boss);
                }
                else
                {
                    SpawnEnemies(roomObj, ctrl, setting);
                    SpawnObstacles(roomObj, ctrl);
                }
            }
            return;
        }

        // 4. 일반 전투방 콘텐츠 스폰 (상점방이나 비전투 시작방은 제외)
        if (!hasShop && (ctrl == null || ctrl.isCombatRoom))
        {
            SpawnEnemies(roomObj, ctrl, setting);
            SpawnObstacles(roomObj, ctrl);
        }
    }

    private void SpawnEnemies(GameObject roomObj, RoomController ctrl, StageSetting setting)
    {
        if (setting == null || setting.enemyPrefabs == null || setting.enemyPrefabs.Length == 0) return;

        Transform pointsParent = roomObj.transform.Find("EnemySpawnPoints");
        if (pointsParent == null || pointsParent.childCount == 0) return;

        List<GameObject> validPrefabs = new List<GameObject>();
        for (int i = 0; i < setting.enemyPrefabs.Length; i++)
        {
            if (setting.enemyPrefabs[i] != null)
                validPrefabs.Add(setting.enemyPrefabs[i]);
        }

        if (validPrefabs.Count == 0) return;

        List<Transform> points = new List<Transform>();
        foreach (Transform p in pointsParent) points.Add(p);

        int count = Mathf.Min(Random.Range(setting.minEnemiesPerRoom, setting.maxEnemiesPerRoom + 1), points.Count);
        int elites = Mathf.Min(elitesPerRoom, count);

        for (int i = 0; i < count; i++)
        {
            int idx = Random.Range(0, points.Count);
            Transform pt = points[idx];
            points.RemoveAt(idx);

            GameObject enemyPrefab = GetNextBalancedEnemy(validPrefabs);
            if (enemyPrefab == null) continue;

            GameObject enemy = Instantiate(enemyPrefab, pt.position, Quaternion.identity);
            enemy.transform.SetParent(roomObj.transform, true);
            spawnedObjects.Add(enemy);

            if (i < elites) MakeElite(enemy);
            if (ctrl != null) ctrl.AddEnemy(enemy);
        }
    }

    private void MakeElite(GameObject enemy)
    {
        enemy.name += " (엘리트)";
        enemy.transform.localScale *= eliteScale;
        EnemyHealth hp = enemy.GetComponent<EnemyHealth>();
        if (hp != null) hp.MultiplyMaxHealth(eliteHealthMultiplier);
        SpriteRenderer body = EnemyHitFlash.FindBodySprite(enemy);
        if (body != null) body.color *= eliteTint;

        // 엘리트 능력: 적 종류에 따라 하나씩 강해짐
        RangedEnemyAttack3D ranged = enemy.GetComponent<RangedEnemyAttack3D>();
        LobEnemyAttack3D lob = enemy.GetComponent<LobEnemyAttack3D>();
        if (ranged != null || lob != null)                                                                             // 원거리/터렛: 투사체 크기
        {
            if (ranged != null) ranged.ProjectileScale = eliteProjectileScale;
            if (lob != null) lob.ProjectileScale = eliteProjectileScale;
        }
        else if (enemy.TryGetComponent(out BombEnemy3D bomb)) bomb.MultiplyExplosionRadius(eliteBombRadiusMultiplier);  // 폭탄: 폭발 범위
        else if (enemy.TryGetComponent(out EnemyShieldCaster caster)) caster.TargetCount = eliteShieldTargets;         // 서포트: 보호막 여러 명
        else if (!enemy.TryGetComponent(out ComboArmor _) && enemy.TryGetComponent(out StatusHolder status))           // 나머지(근접/돌진): 속도. 탱크(ComboArmor)는 제외
            status.BaseSpeedMultiplier = eliteSpeedMultiplier;
    }

    /// <summary>
    /// 지정된 적 프리팹들이 편중되지 않고 한 바퀴씩 고르게 나오도록 셔플 백에서 추출
    /// </summary>
    private GameObject GetNextBalancedEnemy(List<GameObject> validPrefabs)
    {
        if (validPrefabs == null || validPrefabs.Count == 0) return null;

        if (enemyShuffleBag.Count == 0)
        {
            enemyShuffleBag.AddRange(validPrefabs);
            for (int i = enemyShuffleBag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (enemyShuffleBag[i], enemyShuffleBag[j]) = (enemyShuffleBag[j], enemyShuffleBag[i]);
            }
        }

        int lastIndex = enemyShuffleBag.Count - 1;
        GameObject picked = enemyShuffleBag[lastIndex];
        enemyShuffleBag.RemoveAt(lastIndex);
        return picked;
    }

    private void SpawnObstacles(GameObject roomObj, RoomController ctrl)
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return;

        Transform setsParent = roomObj.transform.Find("ObstacleSpawnSets");
        if (setsParent == null || setsParent.childCount == 0) return;

        Transform selectedSet = setsParent.GetChild(Random.Range(0, setsParent.childCount));
        foreach (Transform pt in selectedSet)
        {
            GameObject obsPrefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            GameObject obs = Instantiate(obsPrefab, pt.position, Quaternion.identity);
            obs.transform.SetParent(roomObj.transform, true);
            spawnedObjects.Add(obs);

            if (ctrl != null) ctrl.AddProp(obs);
        }
    }

    private void ClearLeftoverItems()
    {
        foreach (var frag in FindObjectsOfType<FieldFragment>())
            if (frag != null) Destroy(frag.gameObject);

        foreach (var potion in FindObjectsOfType<HealthPotion>())
            if (potion != null) Destroy(potion.gameObject);

        foreach (var chest in FindObjectsOfType<Chest>())
            if (chest != null) PoolManager.Inst.ReturnToPool("Chest", chest.transform);
    }

    private void EnterStartRoom()
    {
        if (startRoomController != null && currentPlayerInstance != null)
        {
            startRoomController.OnPlayerEntered(currentPlayerInstance);
        }
        else if (MinimapManager.Inst != null)
        {
            MinimapManager.Inst.EnterRoom(Vector2Int.zero);
        }
    }

    public void GoToNextStage()
    {
        int totalStages = (stageSettings != null && stageSettings.Length > 0) ? stageSettings.Length : maxStage;

        if (currentStage < totalStages)
        {
            currentStage++;
            if (MinimapManager.Inst != null) MinimapManager.Inst.ClearMap();
            GenerateStage();
        }
        else
        {
            Debug.Log("최종 스테이지 클리어!");
        }
    }

    public static void WarpPlayer(GameObject playerObj, Vector3 targetPos)
    {
        if (playerObj == null) return;

        CharacterController cc = playerObj.GetComponent<CharacterController>();
        if (cc != null)
        {
            cc.enabled = false;
            playerObj.transform.position = targetPos;
            cc.enabled = true;
            Physics.SyncTransforms();
            return;
        }

        Rigidbody rb = playerObj.GetComponent<Rigidbody>();
        if (rb != null)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.position = targetPos;
        }

        playerObj.transform.position = targetPos;
        Physics.SyncTransforms();
    }
}