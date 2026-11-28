using System.Collections.Generic;
using UnityEngine;
using _Project.Pooling;

public enum RoomType { Start, Combat, Shop, End }

[System.Serializable]
public class StageSetting
{
    [Header("이 스테이지에 나올 몬스터 종류")]
    public GameObject[] enemyPrefabs;

    [Header("방 하나당 스폰될 최소/최대 마리수")]
    public int minEnemiesPerRoom = 2;
    public int maxEnemiesPerRoom = 4;
}

public class MapGenerator : MonoBehaviour
{
    [Header("스테이지 설정")]
    public int currentStage = 1;
    public int maxStage = 3;

    [Header("일자형 맵 설정")]
    [Tooltip("총 방 개수 (시작방 + 중간방 + 보스방 포함)")]
    public int minRooms = 7;
    public int maxRooms = 10;

    [Tooltip("중간에 배치할 상점방 개수")]
    public int shopCount = 2;

    [Tooltip("방 사이 간격 (X, Z는 고정하고 Y축으로만 일렬 분리)")]
    public Vector3 roomSpacing = new Vector3(0f, 30f, 0f);

    [Header("방 프리팹")]
    public GameObject[] startRoomPrefabs;
    public GameObject[] combatRoomPrefabs;
    public GameObject[] shopRoomPrefabs;
    public GameObject[] endRoomPrefabs;

    [Header("스폰 프리팹")]
    public GameObject playerPrefab;
    public GameObject[] obstaclePrefabs;
    public GameObject[] bossPrefabs;

    [Header("스테이지별 난이도 설정")]
    public StageSetting[] stageSettings;

    [Header("Hierarchy")]
    public Transform mapParent;

    private readonly List<GameObject> spawnedObjects = new List<GameObject>();
    private GameObject currentPlayerInstance;
    private RoomController startRoomController;

    private void Start()
    {
        GenerateStage();
    }

    public void GenerateStage()
    {
        ClearLeftoverItems();

        foreach (GameObject obj in spawnedObjects)
        {
            if (obj != null) Destroy(obj);
        }
        spawnedObjects.Clear();
        startRoomController = null;

        int totalRooms = Mathf.Max(4, Random.Range(minRooms, maxRooms + 1));
        HashSet<int> shopIndices = PickShopIndices(totalRooms, shopCount);
        List<RoomController> controllers = new List<RoomController>();

        for (int i = 0; i < totalRooms; i++)
        {
            RoomType type = RoomType.Combat;
            if (i == 0) type = RoomType.Start;
            else if (i == totalRooms - 1) type = RoomType.End;
            else if (shopIndices.Contains(i)) type = RoomType.Shop;

            Vector3 spawnPos = roomSpacing * i;
            GameObject prefab = GetRandomPrefab(type);

            if (prefab == null)
            {
                controllers.Add(null);
                continue;
            }

            GameObject roomObj = Instantiate(prefab, spawnPos, Quaternion.identity);
            if (mapParent != null)
            {
                roomObj.transform.SetParent(mapParent, true);
            }
            spawnedObjects.Add(roomObj);

            RoomController ctrl = roomObj.GetComponent<RoomController>();
            if (i == 0) startRoomController = ctrl;
            controllers.Add(ctrl);

            SetupRoomContents(type, roomObj, ctrl, spawnPos);
        }

        // 일자형 연결: i번째 방의 출구가 (i + 1)번째 위층 방으로 연결
        for (int i = 0; i < controllers.Count; i++)
        {
            if (controllers[i] == null) continue;
            RoomController nextRoom = (i < controllers.Count - 1) ? controllers[i + 1] : null;
            controllers[i].InitRoom(new Vector2Int(0, i), nextRoom);
        }

        Invoke(nameof(EnterStartRoom), 0.1f);
    }

    private HashSet<int> PickShopIndices(int totalRooms, int count)
    {
        HashSet<int> result = new HashSet<int>();
        if (count <= 0 || totalRooms < 5) return result;

        int minIdx = 2;
        int maxIdx = totalRooms - 3;

        if (count == 2 && maxIdx - minIdx >= 2)
        {
            int mid = (minIdx + maxIdx) / 2;
            int first = Random.Range(minIdx, mid + 1);
            int secondMin = Mathf.Max(first + 2, mid + 1);
            int second = (secondMin <= maxIdx) ? Random.Range(secondMin, maxIdx + 1) : maxIdx;

            result.Add(first);
            result.Add(second);
        }
        else
        {
            List<int> pool = new List<int>();
            for (int i = minIdx; i <= maxIdx; i++) pool.Add(i);

            while (result.Count < count && pool.Count > 0)
            {
                int pick = pool[Random.Range(0, pool.Count)];
                result.Add(pick);
                pool.Remove(pick);
                pool.Remove(pick - 1);
                pool.Remove(pick + 1);
            }
        }

        return result;
    }

    private void SetupRoomContents(RoomType type, GameObject roomObj, RoomController ctrl, Vector3 centerPos)
    {
        if (type == RoomType.Start)
        {
            if (ctrl != null) ctrl.isCombatRoom = false;

            if (playerPrefab != null)
            {
                Vector3 spawnPos = ctrl != null ? ctrl.GetEntryPosition() : centerPos;
                Transform customPoint = roomObj.transform.Find("PlayerSpawnPoint");
                if (customPoint != null) spawnPos = customPoint.position;

                if (currentPlayerInstance == null)
                {
                    currentPlayerInstance = Instantiate(playerPrefab, spawnPos, Quaternion.identity);
                    currentPlayerInstance.name = "Player";
                }
                else
                {
                    WarpPlayer(currentPlayerInstance, spawnPos);
                }
            }
        }
        else if (type == RoomType.Shop)
        {
            if (ctrl != null) ctrl.isCombatRoom = false;
        }
        else if (type == RoomType.Combat)
        {
            if (ctrl != null) ctrl.isCombatRoom = true;

            SpawnEnemies(roomObj, ctrl);
            SpawnObstacles(roomObj);
        }
        else if (type == RoomType.End)
        {
            if (ctrl != null) ctrl.isCombatRoom = true;

            if (bossPrefabs != null && bossPrefabs.Length > 0)
            {
                Transform bossPoint = roomObj.transform.Find("BossSpawnPoint");
                Vector3 bossPos = bossPoint != null ? bossPoint.position : centerPos;

                GameObject bossPrefab = bossPrefabs[Random.Range(0, bossPrefabs.Length)];
                GameObject boss = Instantiate(bossPrefab, bossPos, Quaternion.identity);
                spawnedObjects.Add(boss);

                if (ctrl != null) ctrl.AddEnemy(boss);
            }
        }
    }

    private void SpawnEnemies(GameObject roomObj, RoomController ctrl)
    {
        if (stageSettings == null || stageSettings.Length == 0) return;

        Transform pointsParent = roomObj.transform.Find("EnemySpawnPoints");
        if (pointsParent == null || pointsParent.childCount == 0) return;

        int stageIndex = Mathf.Clamp(currentStage - 1, 0, stageSettings.Length - 1);
        StageSetting setting = stageSettings[stageIndex];
        if (setting.enemyPrefabs == null || setting.enemyPrefabs.Length == 0) return;

        List<Transform> points = new List<Transform>();
        foreach (Transform p in pointsParent) points.Add(p);

        int count = Mathf.Min(Random.Range(setting.minEnemiesPerRoom, setting.maxEnemiesPerRoom + 1), points.Count);

        for (int i = 0; i < count; i++)
        {
            int idx = Random.Range(0, points.Count);
            Transform pt = points[idx];
            points.RemoveAt(idx);

            GameObject enemyPrefab = setting.enemyPrefabs[Random.Range(0, setting.enemyPrefabs.Length)];
            GameObject enemy = Instantiate(enemyPrefab, pt.position, Quaternion.identity);
            spawnedObjects.Add(enemy);

            if (ctrl != null) ctrl.AddEnemy(enemy);
        }
    }

    private void SpawnObstacles(GameObject roomObj)
    {
        if (obstaclePrefabs == null || obstaclePrefabs.Length == 0) return;

        Transform setsParent = roomObj.transform.Find("ObstacleSpawnSets");
        if (setsParent == null || setsParent.childCount == 0) return;

        Transform selectedSet = setsParent.GetChild(Random.Range(0, setsParent.childCount));
        foreach (Transform pt in selectedSet)
        {
            GameObject obsPrefab = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
            GameObject obs = Instantiate(obsPrefab, pt.position, Quaternion.identity);
            spawnedObjects.Add(obs);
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
        if (currentStage < maxStage)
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

    private GameObject GetRandomPrefab(RoomType type)
    {
        GameObject[] arr = type switch
        {
            RoomType.Start => startRoomPrefabs,
            RoomType.Combat => combatRoomPrefabs,
            RoomType.Shop => shopRoomPrefabs,
            RoomType.End => endRoomPrefabs,
            _ => null
        };

        return (arr != null && arr.Length > 0) ? arr[Random.Range(0, arr.Length)] : null;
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