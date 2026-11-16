using System.Collections.Generic;
using UnityEngine;
using System.Linq;
using _Project.Pooling;

public enum RoomType { None, Start, Combat, Shop, Event, End }

public class Room
{
    public Vector2Int position;
    public RoomType type;

    public Room(Vector2Int pos, RoomType type)
    {
        this.position = pos;
        this.type = type;
    }
}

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
    [Header("Stage Settings")]
    public int currentStage = 1;
    public int maxStage = 3;

    [Header("Map Settings")]
    public int minRooms = 7;
    public int maxRooms = 10;

    [Tooltip("특수방(특히 이벤트방끼리) 사이에 유지할 최소 이동 거리(칸 수)")]
    public int minDistanceBetweenSpecialRooms = 3;
    
    [Header("Grid Offset (방 사이의 간격)")]
    public float gridOffsetX = 48f;  
    public float gridOffsetY = 30f;  

    [Header("Room Prefabs")]
    public GameObject[] startRoomPrefabs;
    public GameObject[] combatRoomPrefabs;
    public GameObject[] shopRoomPrefabs;
    public GameObject[] eventRoomPrefabs;
    public GameObject[] endRoomPrefabs;

    [Header("Corridor Prefabs (통로)")]
    public GameObject horizontalCorridorPrefab;
    public GameObject verticalCorridorPrefab;

    [Header("Spawn Settings")]
    public GameObject playerPrefab;
    public GameObject[] obstaclePrefabs;
    public GameObject[] bossPrefabs; // 엔드 룸에 소환될 보스 프리팹 배열
    
    [Header("스테이지별 난이도 설정")]
    public StageSetting[] stageSettings;

    [Header("Hierarchy")]
    public Transform mapParent;

    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    
    private List<GameObject> spawnedRooms = new List<GameObject>(); 
    private GameObject currentPlayerInstance;

    void Start()
    {
        GenerateStage();
    }

    public void GenerateStage()
    {
        ClearLeftoverItems();

        // 1. 기존 맵 및 스폰 오브젝트 삭제
        foreach (GameObject obj in spawnedRooms)
        {
            if (obj != null) Destroy(obj);
        }
        spawnedRooms.Clear();
        rooms.Clear();

        // 2. 줄기-가지(Spine & Branch) 던전 구조 생성
        int targetRoomCount = Random.Range(minRooms, maxRooms + 1);
        Vector2Int startPos = Vector2Int.zero;
        rooms.Add(startPos, new Room(startPos, RoomType.Start));

        // [Step 1] 시작방에서 바깥쪽으로 멀어지는 메인 줄기(Spine) 생성
        int mainPathLength = Mathf.Clamp(Mathf.RoundToInt(targetRoomCount * 0.6f), 4, targetRoomCount - 2);
        Vector2Int currentPos = startPos;
        Vector2Int lastDirection = Vector2Int.zero;
        List<Vector2Int> spineRooms = new List<Vector2Int>();

        for (int i = 1; i < mainPathLength; i++)
        {
            List<Vector2Int> outwardCleanCandidates = new List<Vector2Int>();
            List<Vector2Int> cleanCandidates = new List<Vector2Int>();
            List<Vector2Int> fallbackCandidates = new List<Vector2Int>();

            int currentDistFromStart = GetManhattanDistance(startPos, currentPos);

            foreach (Vector2Int dir in directions)
            {
                Vector2Int nextPos = currentPos + dir;
                if (!rooms.ContainsKey(nextPos))
                {
                    fallbackCandidates.Add(nextPos);
                    if (CountNeighbors(nextPos) == 1)
                    {
                        cleanCandidates.Add(nextPos);
                        
                        if (GetManhattanDistance(startPos, nextPos) > currentDistFromStart)
                        {
                            outwardCleanCandidates.Add(nextPos);
                            if (dir == lastDirection) outwardCleanCandidates.Add(nextPos);
                        }
                    }
                }
            }

            Vector2Int chosenPos;
            if (outwardCleanCandidates.Count > 0)
                chosenPos = outwardCleanCandidates[Random.Range(0, outwardCleanCandidates.Count)];
            else if (cleanCandidates.Count > 0)
                chosenPos = cleanCandidates[Random.Range(0, cleanCandidates.Count)];
            else if (fallbackCandidates.Count > 0)
                chosenPos = fallbackCandidates[Random.Range(0, fallbackCandidates.Count)];
            else
                break;

            lastDirection = chosenPos - currentPos;
            currentPos = chosenPos;
            rooms.Add(currentPos, new Room(currentPos, RoomType.Combat));
            spineRooms.Add(currentPos);
        }

        Vector2Int spineTipPos = currentPos;

        // [Step 2] 나머지 방들을 곁가지(Branch)로 확장 (여러 갈래가 생기도록 중간 줄기 방 우선 선택)
        int safetyCounter = 0;
        while (rooms.Count < targetRoomCount && safetyCounter < 200)
        {
            safetyCounter++;

            // 시작방과 메인 줄기 끝(보스방 후보)을 제외한 중간 줄기 방들에서 먼저 가지를 뻗음
            List<Vector2Int> preferredParents = spineRooms
                .Where(pos => pos != spineTipPos && CountNeighbors(pos) <= 2)
                .ToList();

            List<Vector2Int> branchParents = preferredParents.Count > 0
                ? preferredParents
                : rooms.Keys.Where(pos => pos != startPos && pos != spineTipPos).ToList();

            if (branchParents.Count == 0)
                branchParents = rooms.Keys.Where(pos => pos != startPos).ToList();

            Vector2Int parentPos = branchParents[Random.Range(0, branchParents.Count)];

            List<Vector2Int> validNeighbors = new List<Vector2Int>();
            foreach (Vector2Int dir in directions)
            {
                Vector2Int nextPos = parentPos + dir;
                if (!rooms.ContainsKey(nextPos) && CountNeighbors(nextPos) == 1)
                {
                    validNeighbors.Add(nextPos);
                }
            }

            if (validNeighbors.Count == 0 && safetyCounter > 100)
            {
                foreach (Vector2Int dir in directions)
                {
                    Vector2Int nextPos = parentPos + dir;
                    if (!rooms.ContainsKey(nextPos)) validNeighbors.Add(nextPos);
                }
            }

            if (validNeighbors.Count > 0)
            {
                Vector2Int branchPos = validNeighbors[Random.Range(0, validNeighbors.Count)];
                rooms.Add(branchPos, new Room(branchPos, RoomType.Combat));
            }
        }

        // [Step 3] 시작방에서 실제 이동 거리(BFS) 및 직선 거리가 가장 먼 방을 보스방으로 확정
        Dictionary<Vector2Int, int> distancesFromStart = CalculateDistancesFrom(startPos);

        Vector2Int endRoomPos = rooms.Keys
            .Where(pos => pos != startPos)
            .OrderByDescending(pos => distancesFromStart.ContainsKey(pos) ? distancesFromStart[pos] : 0)
            .ThenByDescending(pos => GetManhattanDistance(startPos, pos))
            .ThenByDescending(pos => CountNeighbors(pos) == 1 ? 1 : 0)
            .First();

        rooms[endRoomPos].type = RoomType.End;

        // [Step 4] 시작방 주위 1칸 제외 + 특수방 및 이벤트방끼리 최대한 떨어지도록 배치
        AssignSpecialRooms(startPos, endRoomPos);

        // 3. 결정된 위치에 프리팹 생성 및 스폰 처리
        InstantiateRooms();
        
        Invoke("ForceEnterStartRoom", 0.1f);
    }

    private Dictionary<Vector2Int, int> CalculateDistancesFrom(Vector2Int origin)
    {
        Dictionary<Vector2Int, int> distances = new Dictionary<Vector2Int, int>();
        Queue<Vector2Int> queue = new Queue<Vector2Int>();

        distances[origin] = 0;
        queue.Enqueue(origin);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            int currentDist = distances[current];

            foreach (Vector2Int dir in directions)
            {
                Vector2Int neighbor = current + dir;
                if (rooms.ContainsKey(neighbor) && !distances.ContainsKey(neighbor))
                {
                    distances[neighbor] = currentDist + 1;
                    queue.Enqueue(neighbor);
                }
            }
        }

        return distances;
    }

    private void AssignSpecialRooms(Vector2Int startPos, Vector2Int endRoomPos)
    {
        // 시작방(0칸) 및 시작방 상하좌우 인접 1칸(거리 <= 1)은 원천 제외
        List<Vector2Int> validSpecialCandidates = rooms.Keys
            .Where(pos => pos != startPos && pos != endRoomPos && GetManhattanDistance(startPos, pos) > 1)
            .ToList();

        List<Vector2Int> assignedSpecialRooms = new List<Vector2Int>();
        List<Vector2Int> assignedEventRooms = new List<Vector2Int>();
        Dictionary<Vector2Int, Dictionary<Vector2Int, int>> distanceMaps = new Dictionary<Vector2Int, Dictionary<Vector2Int, int>>();

        void RegisterSpecialRoom(Vector2Int specialPos, bool isEventRoom = false)
        {
            assignedSpecialRooms.Add(specialPos);
            if (isEventRoom) assignedEventRooms.Add(specialPos);
            distanceMaps[specialPos] = CalculateDistancesFrom(specialPos);
        }

        RegisterSpecialRoom(endRoomPos);

        int GetMinPathDist(Vector2Int pos, List<Vector2Int> targets)
        {
            if (targets.Count == 0) return 999;
            int minDist = int.MaxValue;
            foreach (var target in targets)
            {
                int d = distanceMaps[target].TryGetValue(pos, out int dist) ? dist : 0;
                if (d < minDist) minDist = d;
            }
            return minDist;
        }

        int GetMinManhattanDist(Vector2Int pos, List<Vector2Int> targets)
        {
            if (targets.Count == 0) return 999;
            int minDist = int.MaxValue;
            foreach (var target in targets)
            {
                int d = GetManhattanDistance(pos, target);
                if (d < minDist) minDist = d;
            }
            return minDist;
        }

        bool TryGetSpecialRoomPos(bool isEventRoom, out Vector2Int selectedPos)
        {
            selectedPos = Vector2Int.zero;
            if (validSpecialCandidates.Count == 0) return false;

            // 후보 리스트를 미리 섞어서 동일 조건 내 무작위성 확보
            var shuffled = validSpecialCandidates.OrderBy(_ => Random.value).ToList();

            // 우선순위 점수 계산 후 최적의 방 선택 (이벤트방끼리의 거리를 최우선으로 보장)
            selectedPos = shuffled
                // 1순위: 이벤트방인 경우, 기존 이벤트방과 절대 인접하지 않음 (실제 거리 2 이상 & 격자 거리 2 이상)
                .OrderByDescending(pos => !isEventRoom || (GetMinPathDist(pos, assignedEventRooms) >= 2 && GetMinManhattanDist(pos, assignedEventRooms) >= 2) ? 1 : 0)
                // 2순위: 이벤트방인 경우, 기존 이벤트방과 설정 거리(minDistanceBetweenSpecialRooms) 이상 떨어짐
                .ThenByDescending(pos => !isEventRoom || GetMinPathDist(pos, assignedEventRooms) >= minDistanceBetweenSpecialRooms ? 1 : 0)
                // 3순위: 모든 특수방(보스/상점/이벤트)과 벽을 맞대지 않음 (실제 거리 2 이상 & 격자 거리 2 이상)
                .ThenByDescending(pos => (GetMinPathDist(pos, assignedSpecialRooms) >= 2 && GetMinManhattanDist(pos, assignedSpecialRooms) >= 2) ? 1 : 0)
                // 4순위: 모든 특수방과 설정 거리(minDistanceBetweenSpecialRooms) 이상 떨어짐
                .ThenByDescending(pos => GetMinPathDist(pos, assignedSpecialRooms) >= minDistanceBetweenSpecialRooms ? 1 : 0)
                // 5순위(동점 시): 다른 이벤트방으로부터 최대한 멀리 떨어진 곳
                .ThenByDescending(pos => isEventRoom ? GetMinPathDist(pos, assignedEventRooms) : 0)
                // 6순위(동점 시): 모든 특수방으로부터 최대한 멀리 떨어진 곳
                .ThenByDescending(pos => GetMinPathDist(pos, assignedSpecialRooms))
                // 7순위(최후 동점 시): 막다른 길(Dead-End) 우선
                .ThenByDescending(pos => CountNeighbors(pos) == 1 ? 1 : 0)
                .First();

            validSpecialCandidates.Remove(selectedPos);
            RegisterSpecialRoom(selectedPos, isEventRoom);
            return true;
        }

        // 1. 상점방(Shop) 배치
        if (TryGetSpecialRoomPos(false, out Vector2Int shopPos))
        {
            rooms[shopPos].type = RoomType.Shop;
        }

        // 2. 이벤트방(Event) 배치: 최소/최대 방 개수의 중간값 기준으로 1개 또는 2개 결정
        float midRoomCount = (minRooms + maxRooms) / 2f;
        int eventRoomCount = (rooms.Count >= midRoomCount) ? 2 : 1;

        for (int i = 0; i < eventRoomCount; i++)
        {
            if (TryGetSpecialRoomPos(true, out Vector2Int eventPos))
            {
                rooms[eventPos].type = RoomType.Event;
            }
        }
    }

    private int GetManhattanDistance(Vector2Int a, Vector2Int b)
    {
        return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
    }

    private void ClearLeftoverItems()
    {
        FieldFragment[] fragments = FindObjectsOfType<FieldFragment>();
        foreach (var frag in fragments)
        {
            if (frag != null) Destroy(frag.gameObject);
        }

        HealthPotion[] potions = FindObjectsOfType<HealthPotion>();
        foreach (var potion in potions)
        {
            if (potion != null) Destroy(potion.gameObject);
        }

        Chest[] chests = FindObjectsOfType<Chest>();
        foreach (var chest in chests)
        {
            if (chest != null)
            {
                PoolManager.Inst.ReturnToPool("Chest", chest.transform);
            }
        }
    }

    private void ForceEnterStartRoom()
    {
        if (MinimapManager.Inst != null)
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

    private void InstantiateRooms()
    {
        foreach (var kvp in rooms)
        {
            Room room = kvp.Value;
            Vector3 spawnPosition = new Vector3(room.position.x * gridOffsetX, room.position.y * gridOffsetY, 0);

            GameObject prefabToSpawn = GetRandomPrefab(room.type);

            if (prefabToSpawn != null)
            {
                GameObject spawnedRoom = Instantiate(prefabToSpawn, spawnPosition, Quaternion.identity, mapParent);
                spawnedRooms.Add(spawnedRoom);

                bool hasUp = rooms.ContainsKey(room.position + Vector2Int.up);
                bool hasDown = rooms.ContainsKey(room.position + Vector2Int.down);
                bool hasLeft = rooms.ContainsKey(room.position + Vector2Int.left);
                bool hasRight = rooms.ContainsKey(room.position + Vector2Int.right);

                RoomController roomController = spawnedRoom.GetComponent<RoomController>();
                if (roomController != null)
                {
                    roomController.SetupDoors(hasUp, hasDown, hasLeft, hasRight);
                }
                else
                {
                    Debug.LogWarning(spawnedRoom.name + " 프리팹에 RoomController가 없습니다!");
                }

                HandleSpawns(room.type, spawnedRoom, spawnPosition);
            }

            if (rooms.ContainsKey(room.position + Vector2Int.right))
            {
                Vector3 corridorPos = spawnPosition + new Vector3(gridOffsetX / 2f, 0, 0);
                if (horizontalCorridorPrefab != null)
                {
                    GameObject spawnedCorridor = Instantiate(horizontalCorridorPrefab, corridorPos, Quaternion.identity, mapParent);
                    spawnedRooms.Add(spawnedCorridor);
                }
            }
            
            if (rooms.ContainsKey(room.position + Vector2Int.up))
            {
                Vector3 corridorPos = spawnPosition + new Vector3(0, gridOffsetY / 2f, 0);
                if (verticalCorridorPrefab != null)
                {
                    GameObject spawnedCorridor = Instantiate(verticalCorridorPrefab, corridorPos, Quaternion.identity, mapParent);
                    spawnedRooms.Add(spawnedCorridor);
                }
            }
        }
    }

    private void HandleSpawns(RoomType type, GameObject spawnedRoom, Vector3 roomCenterPos)
    {
        // 1. 플레이어 스폰 (시작방)
        if (type == RoomType.Start && playerPrefab != null)
        {
            Vector3 spawnPos = roomCenterPos;
            Transform customSpawnPoint = spawnedRoom.transform.Find("PlayerSpawnPoint");
            if (customSpawnPoint != null) spawnPos = customSpawnPoint.position;

            if (currentPlayerInstance == null)
            {
                currentPlayerInstance = Instantiate(playerPrefab, spawnPos, Quaternion.identity);
                currentPlayerInstance.name = "Player";
            }
            else
            {
                currentPlayerInstance.transform.position = spawnPos;
            }
        }

        // 2. 적 스폰 (전투방 - 스테이지 난이도 적용)
        if (type == RoomType.Combat)
        {
            RoomController roomController = spawnedRoom.GetComponent<RoomController>();
            Transform spawnPointsParent = spawnedRoom.transform.Find("EnemySpawnPoints");

            int stageIndex = Mathf.Min(currentStage - 1, stageSettings.Length - 1);
            StageSetting currentSetting = stageSettings[stageIndex];

            if (currentSetting.enemyPrefabs != null && currentSetting.enemyPrefabs.Length > 0 && spawnPointsParent != null && spawnPointsParent.childCount > 0)
            {
                List<Transform> availablePoints = new List<Transform>();
                foreach (Transform point in spawnPointsParent)
                {
                    availablePoints.Add(point);
                }

                int spawnCount = Random.Range(currentSetting.minEnemiesPerRoom, currentSetting.maxEnemiesPerRoom + 1);
                spawnCount = Mathf.Min(spawnCount, availablePoints.Count);

                for (int i = 0; i < spawnCount; i++)
                {
                    int randomIndex = Random.Range(0, availablePoints.Count);
                    Transform selectedPoint = availablePoints[randomIndex];
                    availablePoints.RemoveAt(randomIndex); 

                    GameObject randomEnemy = currentSetting.enemyPrefabs[Random.Range(0, currentSetting.enemyPrefabs.Length)];
                    GameObject enemyInstance = Instantiate(randomEnemy, selectedPoint.position, Quaternion.identity, mapParent);
                    
                    if (roomController != null) roomController.AddEnemy(enemyInstance);
                }
            }
            else
            {
                Debug.LogWarning(spawnedRoom.name + " 방에 'EnemySpawnPoints'가 없거나 몬스터 프리팹이 설정되지 않았습니다!");
            }
        }

        // 3. 장애물 스폰 (전투방 전용)
        if (type == RoomType.Combat && obstaclePrefabs != null && obstaclePrefabs.Length > 0)
        {
            Transform obstacleSetsParent = spawnedRoom.transform.Find("ObstacleSpawnSets");

            if (obstacleSetsParent != null && obstacleSetsParent.childCount > 0)
            {
                int randomSetIndex = Random.Range(0, obstacleSetsParent.childCount);
                Transform selectedSet = obstacleSetsParent.GetChild(randomSetIndex);

                foreach (Transform point in selectedSet)
                {
                    GameObject randomObs = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
                    Instantiate(randomObs, point.position, Quaternion.identity, spawnedRoom.transform);
                }
            }
        }

        // 4. 보스 스폰 (End 룸 전용)
        if (type == RoomType.End && bossPrefabs != null && bossPrefabs.Length > 0)
        {
            RoomController roomController = spawnedRoom.GetComponent<RoomController>();
            
            Vector3 bossSpawnPos = roomCenterPos;
            Transform bossPoint = spawnedRoom.transform.Find("BossSpawnPoint");
            if (bossPoint != null)
            {
                bossSpawnPos = bossPoint.position;
            }

            GameObject randomBoss = bossPrefabs[Random.Range(0, bossPrefabs.Length)];
            GameObject bossInstance = Instantiate(randomBoss, bossSpawnPos, Quaternion.identity, mapParent);

            if (roomController != null)
            {
                roomController.isCombatRoom = true;
                roomController.AddEnemy(bossInstance);
            }
        }
    }

    private GameObject GetRandomPrefab(RoomType type)
    {
        GameObject[] targetArray = null;

        switch (type)
        {
            case RoomType.Start: targetArray = startRoomPrefabs; break;
            case RoomType.Combat: targetArray = combatRoomPrefabs; break;
            case RoomType.Shop: targetArray = shopRoomPrefabs; break;
            case RoomType.Event: targetArray = eventRoomPrefabs; break;
            case RoomType.End: targetArray = endRoomPrefabs; break;
        }

        if (targetArray != null && targetArray.Length > 0)
        {
            return targetArray[Random.Range(0, targetArray.Length)];
        }
        
        return null; 
    }

    private int CountNeighbors(Vector2Int pos)
    {
        int count = 0;
        foreach (Vector2Int dir in directions)
        {
            if (rooms.ContainsKey(pos + dir)) count++;
        }
        return count;
    }
}