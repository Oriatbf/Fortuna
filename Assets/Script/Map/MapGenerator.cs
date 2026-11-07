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
        if (Input.GetKeyDown(KeyCode.N))
        {
            if (currentStage < maxStage)
            {
                currentStage++;
                GenerateStage();
            }
        }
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

    private void AssignSpecialRooms(Vector2Int startPos)
    {
        List<Vector2Int> deadEnds = new List<Vector2Int>();
        foreach (var kvp in rooms)
        {
            Vector2Int pos = kvp.Key;
            if (pos == startPos) continue;
            float distanceToStart = Vector2Int.Distance(startPos, pos);
            if (distanceToStart <= 1.0f) continue; 
            
            if (CountNeighbors(pos) == 1) deadEnds.Add(pos);
        }

        if (deadEnds.Count > 0)
        {
            Vector2Int endRoomPos = deadEnds.OrderByDescending(pos => Vector2Int.Distance(startPos, pos)).First();
            rooms[endRoomPos].type = RoomType.End;
            deadEnds.Remove(endRoomPos);
        }

        if (deadEnds.Count > 0)
        {
            Vector2Int shopPos = deadEnds[Random.Range(0, deadEnds.Count)];
            rooms[shopPos].type = RoomType.Shop;
            deadEnds.Remove(shopPos);
        }

        int eventRoomCount = Random.Range(1, 3);
        for (int i = 0; i < eventRoomCount; i++)
        {
            if (deadEnds.Count > 0)
            {
                Vector2Int eventPos = deadEnds[Random.Range(0, deadEnds.Count)];
                rooms[eventPos].type = RoomType.Event;
                deadEnds.Remove(eventPos);
            }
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

        // 2. 적 스폰 (전투방)
        if (type == RoomType.Combat && enemyPrefabs != null && enemyPrefabs.Length > 0)
        {
            RoomController roomController = spawnedRoom.GetComponent<RoomController>();
            Transform enemySpawnsParent = spawnedRoom.transform.Find("EnemySpawnPoints");
            
            // 프리팹 내부에 지정된 스폰 위치들이 있다면 그곳에 스폰 (고정 스폰)
            if (enemySpawnsParent != null && enemySpawnsParent.childCount > 0)
            {
                foreach (Transform spawnPoint in enemySpawnsParent)
                {
                    GameObject randomEnemy = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    GameObject enemyInstance = Instantiate(randomEnemy, spawnPoint.position, Quaternion.identity, mapParent);
                    if (roomController != null) roomController.AddEnemy(enemyInstance);
                }
            }
            // ★ 지정된 스폰 위치가 없다면? 네모난 방 영역 내에서 무작위 좌표로 스폰 (랜덤 스폰)
            else
            {
                int count = Random.Range(minEnemiesPerRoom, maxEnemiesPerRoom + 1);
                for (int i = 0; i < count; i++)
                {
                    // 방 중앙을 기준으로 가로(X), 세로(Y) 범위 내에서 랜덤 위치 뽑기
                    float randomX = Random.Range(-enemySpawnArea.x / 2f, enemySpawnArea.x / 2f);
                    float randomY = Random.Range(-enemySpawnArea.y / 2f, enemySpawnArea.y / 2f);
                    Vector3 enemySpawnPos = roomCenterPos + new Vector3(randomX, randomY, 0);

                    GameObject randomEnemy = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                    GameObject enemyInstance = Instantiate(randomEnemy, enemySpawnPos, Quaternion.identity, mapParent);
                    
                    if (roomController != null) roomController.AddEnemy(enemyInstance);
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