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
    public float gridOffsetX = 40f;  
    public float gridOffsetY = 30f;  

    // ★ 타일맵 대신 프리팹(GameObject) 배열을 받도록 변경
    [Header("Room Prefabs")]
    public GameObject[] startRoomPrefabs;
    public GameObject[] combatRoomPrefabs; // 동그라미, 세모 등 다양한 전투방 프리팹들
    public GameObject[] shopRoomPrefabs;
    public GameObject[] eventRoomPrefabs;
    public GameObject[] endRoomPrefabs;

    [Header("Corridor Prefabs (통로)")]
    public GameObject horizontalCorridorPrefab; // 가로 통로 프리팹
    public GameObject verticalCorridorPrefab;   // 세로 통로 프리팹

    [Header("Hierarchy")]
    public Transform mapParent; // 생성된 맵을 깔끔하게 담아둘 빈 오브젝트

    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    
    // 맵을 새로 만들 때 이전 방들을 지우기 위한 리스트
    private List<GameObject> spawnedRooms = new List<GameObject>(); 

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
        // 1. 기존 맵 삭제
        foreach (GameObject obj in spawnedRooms)
        {
            Destroy(obj);
        }
        spawnedRooms.Clear();
        rooms.Clear();

        // 2. 방 배치 논리 알고리즘 (기존과 동일하게 완벽한 로직 유지)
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

        // 3. 결정된 위치에 프리팹 생성!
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
            
            // 이웃 방이 1개뿐인 막다른 길 찾기
            if (CountNeighbors(pos) == 1) deadEnds.Add(pos);
        }

        // 보스방(End) 배치
        if (deadEnds.Count > 0)
        {
            Vector2Int endRoomPos = deadEnds.OrderByDescending(pos => Vector2Int.Distance(startPos, pos)).First();
            rooms[endRoomPos].type = RoomType.End;
            deadEnds.Remove(endRoomPos);
        }

        // 상점방(Shop) 배치
        if (deadEnds.Count > 0)
        {
            Vector2Int shopPos = deadEnds[Random.Range(0, deadEnds.Count)];
            rooms[shopPos].type = RoomType.Shop;
            deadEnds.Remove(shopPos);
        }

        // 이벤트방(Event) 배치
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
            
            // 방의 실제 월드 좌표 계산
            Vector3 spawnPosition = new Vector3(room.position.x * gridOffsetX, room.position.y * gridOffsetY, 0);

            // 방 타입에 맞는 랜덤 프리팹 가져오기
            GameObject prefabToSpawn = GetRandomPrefab(room.type);

            if (prefabToSpawn != null)
            {
                // 프리팹 생성
                GameObject spawnedRoom = Instantiate(prefabToSpawn, spawnPosition, Quaternion.identity, mapParent);
                spawnedRooms.Add(spawnedRoom);

                // =========================================================
                // ★ 핵심 추가 로직: 이어진 방이 있다면 해당 방향의 가짜 벽을 비활성화(제거)합니다!
                // =========================================================
                if (rooms.ContainsKey(room.position + Vector2Int.up))
                {
                    Transform door = spawnedRoom.transform.Find("Door_Up");
                    if (door != null) door.gameObject.SetActive(false); // 윗방이 있으니 윗문을 연다
                }
                
                if (rooms.ContainsKey(room.position + Vector2Int.down))
                {
                    Transform door = spawnedRoom.transform.Find("Door_Down");
                    if (door != null) door.gameObject.SetActive(false); // 아랫방이 있으니 아랫문을 연다
                }

                if (rooms.ContainsKey(room.position + Vector2Int.left))
                {
                    Transform door = spawnedRoom.transform.Find("Door_Left");
                    if (door != null) door.gameObject.SetActive(false); // 왼쪽 방이 있으니 왼쪽 문을 연다
                }

                if (rooms.ContainsKey(room.position + Vector2Int.right))
                {
                    Transform door = spawnedRoom.transform.Find("Door_Right");
                    if (door != null) door.gameObject.SetActive(false); // 오른쪽 방이 있으니 오른쪽 문을 연다
                }
            }

            // 통로 생성 (오른쪽과 위쪽에 방이 있다면 통로를 놓습니다)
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
        
        return null; // 배열이 비어있으면 null 반환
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