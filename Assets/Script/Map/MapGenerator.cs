using System.Collections.Generic;
using UnityEngine;
using System.Linq;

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
    public GameObject[] enemyPrefabs;
    public int minEnemiesPerRoom = 2;
    public int maxEnemiesPerRoom = 4;
    
    // ★ 수정: 원형 반경 대신 방의 가로/세로 스폰 가능 구역을 직접 설정 (예: 가로 20, 세로 10)
    public Vector2 enemySpawnArea = new Vector2(20f, 10f);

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
    }

    public void GoToNextStage()
    {
        if (currentStage < maxStage)
        {
            currentStage++;
            if (MinimapManager.Inst != null) MinimapManager.Inst.ClearMap();
            GenerateStage(); // 맵 재생성 + HandleSpawns에서 플레이어를 0,0 시작방으로 자동 이동시킴
        }
        else
        {
            Debug.Log("최종 스테이지 클리어!");
        }
    }

    private void AssignSpecialRooms(Vector2Int startPos)
    {
        List<Vector2Int> deadEnds = new List<Vector2Int>();
        List<Vector2Int> availableRooms = new List<Vector2Int>(); // 막다른 길이 부족할 때 쓸 후보군

        foreach (var kvp in rooms)
        {
            Vector2Int pos = kvp.Key;
            if (pos == startPos) continue;

            availableRooms.Add(pos);
            if (CountNeighbors(pos) == 1) deadEnds.Add(pos);
        }

        // 1. 보스방(End) 배치: 막다른 길 중 가장 먼 곳, 없으면 전체 중 가장 먼 곳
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

        // 2. 특수방(상점/이벤트) 위치를 뽑는 내부 함수
        Vector2Int GetRandomSpecialRoomPos()
        {
            Vector2Int selectedPos;
            if (deadEnds.Count > 0)
            {
                selectedPos = deadEnds[Random.Range(0, deadEnds.Count)];
                deadEnds.Remove(selectedPos);
            }
            else
            {
                selectedPos = availableRooms[Random.Range(0, availableRooms.Count)];
            }
            availableRooms.Remove(selectedPos);
            return selectedPos;
        }

        // 3. 상점방(Shop) 배치
        if (availableRooms.Count > 0) rooms[GetRandomSpecialRoomPos()].type = RoomType.Shop;

        // 4. 이벤트방(Event) 배치
        int eventRoomCount = Random.Range(1, 3);
        for (int i = 0; i < eventRoomCount; i++)
        {
            if (availableRooms.Count > 0) rooms[GetRandomSpecialRoomPos()].type = RoomType.Event;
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

                // =========================================================
                // ★ 수정됨: RoomController를 찾아서 문 설정을 맡깁니다.
                // =========================================================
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

                // 스폰 처리 (시작방 & 전투방)
                HandleSpawns(room.type, spawnedRoom, spawnPosition);
            }

            // 통로 생성 (기존과 동일)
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

        // 2. 적 스폰 (전투방 - 스폰 포인트 지정 방식)
        if (type == RoomType.Combat && enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            RoomController roomController = spawnedRoom.GetComponent<RoomController>();
            
            // ★ 방 안에서 "EnemySpawnPoints"라는 이름의 부모 오브젝트 찾기
            Transform spawnPointsParent = spawnedRoom.transform.Find("EnemySpawnPoints");

            if (spawnPointsParent != null && spawnPointsParent.childCount > 0)
            {
                // 1) 자식으로 있는 모든 스폰 위치를 리스트에 수집
                List<Transform> availablePoints = new List<Transform>();
                foreach (Transform point in spawnPointsParent)
                {
                    availablePoints.Add(point);
                }

                // 2) 이 방에 스폰할 몬스터 수 결정 (스폰 포인트 개수를 넘지 않도록 안전장치)
                int spawnCount = Random.Range(minEnemiesPerRoom, maxEnemiesPerRoom + 1);
                spawnCount = Mathf.Min(spawnCount, availablePoints.Count);

                // 3) 스폰 포인트 리스트에서 랜덤하게 뽑아서 생성 (중복 방지)
                for (int i = 0; i < spawnCount; i++)
                {
                    // 남은 스폰 자리 중 하나를 랜덤으로 뽑음
                    int randomIndex = Random.Range(0, availablePoints.Count);
                    Transform selectedPoint = availablePoints[randomIndex];
                    
                    // 뽑힌 자리는 리스트에서 제거해서 중복 스폰 방지
                    availablePoints.RemoveAt(randomIndex); 

                    // 몬스터 생성 및 룸 컨트롤러에 등록
                    GameObject randomEnemy = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    GameObject enemyInstance = Instantiate(randomEnemy, selectedPoint.position, Quaternion.identity, mapParent);
                    
                    if (roomController != null) roomController.AddEnemy(enemyInstance);
                }
            }
            else
            {
                Debug.LogWarning(spawnedRoom.name + " 방에 'EnemySpawnPoints'가 없어서 몬스터를 스폰하지 않습니다!");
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