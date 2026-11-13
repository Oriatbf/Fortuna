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

    void Update()
    {
        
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

        // 2. 방 배치 논리 알고리즘
        int targetRoomCount = Random.Range(minRooms, maxRooms + 1);
        Vector2Int startPos = Vector2Int.zero;
        rooms.Add(startPos, new Room(startPos, RoomType.Start));
        List<Vector2Int> currentRooms = new List<Vector2Int> { startPos };

        while (rooms.Count < targetRoomCount)
        {
            Vector2Int randomRoomPos = currentRooms[Random.Range(0, currentRooms.Count)];
            Vector2Int randomDir = directions[Random.Range(0, directions.Length)];
            Vector2Int newRoomPos = randomRoomPos + randomDir;

            if (!rooms.ContainsKey(newRoomPos))
            {
                rooms.Add(newRoomPos, new Room(newRoomPos, RoomType.Combat));
                currentRooms.Add(newRoomPos);
            }
        }

        AssignSpecialRooms(startPos);

        // 3. 결정된 위치에 프리팹 생성 및 스폰 처리
        InstantiateRooms();
        
        Invoke("ForceEnterStartRoom", 0.1f);
    }

    private void ClearLeftoverItems()
{
    // 1. 씬에 굴러다니는 아이템 조각(FieldFragment) 삭제
    FieldFragment[] fragments = FindObjectsOfType<FieldFragment>();
    foreach (var frag in fragments)
    {
        if (frag != null) Destroy(frag.gameObject);
    }

    // 2. 안 까고 남겨둔 포션(HealthPotion) 삭제
    HealthPotion[] potions = FindObjectsOfType<HealthPotion>();
    foreach (var potion in potions)
    {
        if (potion != null) Destroy(potion.gameObject);
    }

    // 3. 남겨진 보물상자(Chest) 풀링 반납 (수정됨)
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

    private void AssignSpecialRooms(Vector2Int startPos)
    {
        List<Vector2Int> deadEnds = new List<Vector2Int>();
        List<Vector2Int> availableRooms = new List<Vector2Int>(); 

        foreach (var kvp in rooms)
        {
            Vector2Int pos = kvp.Key;
            if (pos == startPos) continue;

            availableRooms.Add(pos);
            if (CountNeighbors(pos) == 1) deadEnds.Add(pos);
        }

        // 이미 특수방으로 지정된 위치들을 기록할 리스트 (서로 붙지 않게 체크용)
        List<Vector2Int> assignedSpecialRooms = new List<Vector2Int>();

        // 1. 보스방(End) 배치: 시작방에서 최대한 먼 곳
        Vector2Int endRoomPos;
        if (deadEnds.Count > 0)
        {
            endRoomPos = deadEnds.OrderByDescending(pos => Vector2Int.Distance(startPos, pos)).First();
            deadEnds.Remove(endRoomPos);
        }
        else
        {
            endRoomPos = availableRooms.OrderByDescending(pos => Vector2Int.Distance(startPos, pos)).First();
        }
        rooms[endRoomPos].type = RoomType.End;
        availableRooms.Remove(endRoomPos);
        assignedSpecialRooms.Add(endRoomPos); // 특수방 목록에 추가

        // 2. 시작방 주변 1칸(상하좌우)을 제외한 안전한 방 리스트 생성
        List<Vector2Int> safeDeadEnds = deadEnds.Where(pos => 
            Mathf.Abs(pos.x - startPos.x) + Mathf.Abs(pos.y - startPos.y) > 1).ToList();
            
        List<Vector2Int> safeAvailableRooms = availableRooms.Where(pos => 
            Mathf.Abs(pos.x - startPos.x) + Mathf.Abs(pos.y - startPos.y) > 1).ToList();

        // =========================================================
        // ★ 핵심: "이미 배치된 다른 특수방과 최소 2칸 이상 떨어져 있는가?" 검사하는 함수
        // =========================================================
        bool IsFarFromOtherSpecials(Vector2Int pos)
        {
            foreach (var specialPos in assignedSpecialRooms)
            {
                // 맨해튼 거리(가로 + 세로 칸수)가 2 미만이면 너무 붙어있는 것임
                if (Mathf.Abs(pos.x - specialPos.x) + Mathf.Abs(pos.y - specialPos.y) < 2)
                {
                    return false; 
                }
            }
            return true;
        }

        // 3. 특수방(상점/이벤트) 위치를 똑똑하게 뽑는 내부 함수
        Vector2Int GetRandomSpecialRoomPos()
        {
            Vector2Int selectedPos;

            // 1순위: 시작방과도 멀고, 다른 특수방들과도 안 붙어 있는 '안전 + 거리 유지' 막다른 길
            var perfectDeadEnds = safeDeadEnds.Where(IsFarFromOtherSpecials).ToList();
            if (perfectDeadEnds.Count > 0)
            {
                selectedPos = perfectDeadEnds[Random.Range(0, perfectDeadEnds.Count)];
                safeDeadEnds.Remove(selectedPos);
                deadEnds.Remove(selectedPos);
                safeAvailableRooms.Remove(selectedPos);
                availableRooms.Remove(selectedPos);
            }
            // 2순위: 막다른 길은 아니지만 특수방끼리 안 붙는 일반 방
            else
            {
                var perfectAvailable = safeAvailableRooms.Where(IsFarFromOtherSpecials).ToList();
                if (perfectAvailable.Count > 0)
                {
                    selectedPos = perfectAvailable[Random.Range(0, perfectAvailable.Count)];
                }
                else
                {
                    // 3순위 (최후의 보루): 방 개수가 너무 적어 자리가 없다면 조건 완화해서 남은 곳 중 선택
                    selectedPos = availableRooms.Count > 0 ? availableRooms[0] : endRoomPos;
                }

                safeDeadEnds.Remove(selectedPos);
                deadEnds.Remove(selectedPos);
                safeAvailableRooms.Remove(selectedPos);
                availableRooms.Remove(selectedPos);
            }

            assignedSpecialRooms.Add(selectedPos); // 이번에 뽑힌 방도 특수방 리스트에 등록
            return selectedPos;
        }

        // 4. 상점방(Shop) 배치
        rooms[GetRandomSpecialRoomPos()].type = RoomType.Shop;

        // 5. 이벤트방(Event) 배치 (1~2개)
        int eventRoomCount = Random.Range(1, 3);
        for (int i = 0; i < eventRoomCount; i++)
        {
            rooms[GetRandomSpecialRoomPos()].type = RoomType.Event;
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

            // ★ 현재 스테이지 번호에 맞는 난이도 설정 가져오기 (배열은 0부터 시작하므로 -1)
            int stageIndex = Mathf.Min(currentStage - 1, stageSettings.Length - 1);
            StageSetting currentSetting = stageSettings[stageIndex];

            if (currentSetting.enemyPrefabs != null && currentSetting.enemyPrefabs.Length > 0 && spawnPointsParent != null && spawnPointsParent.childCount > 0)
            {
                List<Transform> availablePoints = new List<Transform>();
                foreach (Transform point in spawnPointsParent)
                {
                    availablePoints.Add(point);
                }

                // ★ 현재 스테이지의 설정된 스폰 수 적용
                int spawnCount = Random.Range(currentSetting.minEnemiesPerRoom, currentSetting.maxEnemiesPerRoom + 1);
                spawnCount = Mathf.Min(spawnCount, availablePoints.Count);

                for (int i = 0; i < spawnCount; i++)
                {
                    int randomIndex = Random.Range(0, availablePoints.Count);
                    Transform selectedPoint = availablePoints[randomIndex];
                    availablePoints.RemoveAt(randomIndex); 

                    // ★ 현재 스테이지의 몬스터 배열에서 스폰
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

        // 이벤트방: 핀볼 기계 (프리팹에 직접 넣어 뒀으면 그걸 씀)
        if (type == RoomType.Event && spawnedRoom.GetComponentInChildren<PinballMachine>() == null)
        {
            var machine = new GameObject("PinballMachine");
            machine.transform.SetParent(spawnedRoom.transform, false);
            machine.AddComponent<PinballMachine>();
        }

        if (type == RoomType.Combat && obstaclePrefabs != null && obstaclePrefabs.Length > 0)
        {
            // 방 안에서 "ObstacleSpawnSets"라는 부모 찾기
            Transform obstacleSetsParent = spawnedRoom.transform.Find("ObstacleSpawnSets");

            if (obstacleSetsParent != null && obstacleSetsParent.childCount > 0)
            {
                // 1) 여러 세트(자식 오브젝트들) 중 하나를 랜덤으로 뽑기
                int randomSetIndex = Random.Range(0, obstacleSetsParent.childCount);
                Transform selectedSet = obstacleSetsParent.GetChild(randomSetIndex);

                // 2) 뽑힌 세트 안에 있는 모든 좌표(Point)들에 장애물 생성
                foreach (Transform point in selectedSet)
                {
                    // 등록된 장애물(벽, 상자 등) 중 하나를 랜덤으로 골라서 생성
                    GameObject randomObs = obstaclePrefabs[Random.Range(0, obstaclePrefabs.Length)];
                    
                    // 생성한 장애물을 방(spawnedRoom)의 자식으로 묶어주어 깔끔하게 정리
                    Instantiate(randomObs, point.position, Quaternion.identity, spawnedRoom.transform);
                }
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