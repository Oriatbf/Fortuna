using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public enum RoomType { None, Start, Combat, Shop, Event, End }

public class Room
{
    public Vector2Int position;
    public RoomType type;
    public float width;
    public float height;

    public Room(Vector2Int pos, RoomType type, float w, float h)
    {
        this.position = pos;
        this.type = type;
        this.width = w;
        this.height = h;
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
    
    [Header("Room Size")]
    public float baseWidth = 34f;     
    public float baseHeight = 16f;    
    public float widthVariation = 10f; 
    public float heightVariation = 5f; 
    
    [Header("Grid & Corridor")]
    public float gridOffset = 48f;    
    public float corridorThickness = 8f; 

    [Header("Prefabs")]
    public GameObject roomPrefab;     
    public GameObject corridorPrefab; 
    
    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
    private List<GameObject> spawnedObjects = new List<GameObject>(); 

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
                Debug.Log($"[{currentStage} 스테이지] 맵을 새로 생성합니다!");
                GenerateStage();
            }
            else
            {
                Debug.Log("🎉 1챕터(3스테이지) 올 클리어! 테스트 종료.");
            }
        }
    }

    public void GenerateStage()
    {
        foreach (GameObject obj in spawnedObjects) Destroy(obj);
        spawnedObjects.Clear(); 
        rooms.Clear();

        int targetRoomCount = Random.Range(minRooms, maxRooms + 1);

        Vector2Int startPos = Vector2Int.zero;
        rooms.Add(startPos, new Room(startPos, RoomType.Start, baseWidth, baseHeight));
        List<Vector2Int> currentRooms = new List<Vector2Int> { startPos };

        while (rooms.Count < targetRoomCount)
        {
            Vector2Int randomRoomPos = currentRooms[Random.Range(0, currentRooms.Count)];
            Vector2Int randomDir = directions[Random.Range(0, directions.Length)];
            Vector2Int newRoomPos = randomRoomPos + randomDir;

            if (!rooms.ContainsKey(newRoomPos))
            {
                Vector2 size = GetRandomRoomSize();
                rooms.Add(newRoomPos, new Room(newRoomPos, RoomType.Combat, size.x, size.y));
                currentRooms.Add(newRoomPos);
            }
        }

        AssignSpecialRooms(startPos);

        foreach (var kvp in rooms)
        {
            if (kvp.Value.type != RoomType.Combat)
            {
                kvp.Value.width = baseWidth;
                kvp.Value.height = baseHeight;
            }
        }

        InstantiateRoomsAndCorridors();
    }

    private Vector2 GetRandomRoomSize()
    {
        float w = baseWidth + Random.Range(-widthVariation, widthVariation + 1);
        float h = baseHeight + Random.Range(-heightVariation, heightVariation + 1);
        return new Vector2(w, h);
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
        else
        {
            var combatRooms = rooms.Where(r => r.Value.type == RoomType.Combat && Vector2Int.Distance(startPos, r.Key) > 1.0f).ToList();
            if (combatRooms.Count > 0)
            {
                Vector2Int endRoomPos = combatRooms.OrderByDescending(r => Vector2Int.Distance(startPos, r.Key)).First().Key;
                rooms[endRoomPos].type = RoomType.End;
            }
        }

        if (deadEnds.Count > 0)
        {
            Vector2Int shopPos = deadEnds[Random.Range(0, deadEnds.Count)];
            rooms[shopPos].type = RoomType.Shop;
            deadEnds.Remove(shopPos);
        }
        else 
        {
            var combatRooms = rooms.Where(r => r.Value.type == RoomType.Combat && Vector2Int.Distance(startPos, r.Key) > 1.0f).Select(r => r.Key).ToList();
            if (combatRooms.Count > 0)
            {
                Vector2Int shopPos = combatRooms[Random.Range(0, combatRooms.Count)];
                rooms[shopPos].type = RoomType.Shop;
            }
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
            else
            {
                var combatRooms = rooms.Where(r => r.Value.type == RoomType.Combat && Vector2Int.Distance(startPos, r.Key) > 1.0f).Select(r => r.Key).ToList();
                if (combatRooms.Count > 0)
                {
                    Vector2Int eventPos = combatRooms[Random.Range(0, combatRooms.Count)];
                    rooms[eventPos].type = RoomType.Event;
                }
            }
        }
    }

    private void InstantiateRoomsAndCorridors()
    {
        foreach (var kvp in rooms)
        {
            Room room = kvp.Value;
            Vector2Int pos = room.position;
            
            Vector3 roomCenterPos = new Vector3(pos.x * gridOffset, pos.y * gridOffset, 0);
            
            GameObject spawnedRoom = Instantiate(roomPrefab, roomCenterPos, Quaternion.identity, this.transform);
            spawnedRoom.transform.localScale = new Vector3(room.width, room.height, 1);
            
            SpriteRenderer sr = spawnedRoom.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                switch (room.type)
                {
                    case RoomType.Start: sr.color = Color.green; break;
                    case RoomType.Combat: sr.color = Color.white; break;
                    case RoomType.Shop: sr.color = Color.yellow; break;
                    case RoomType.Event: sr.color = Color.magenta; break;
                    case RoomType.End: sr.color = Color.red; break;
                }
            }
            spawnedObjects.Add(spawnedRoom);

            if (rooms.ContainsKey(pos + Vector2Int.right))
            {
                CreateCorridor(room, rooms[pos + Vector2Int.right], Vector2Int.right);
            }
            if (rooms.ContainsKey(pos + Vector2Int.up))
            {
                CreateCorridor(room, rooms[pos + Vector2Int.up], Vector2Int.up);
            }
        }
    }

    private void CreateCorridor(Room roomA, Room roomB, Vector2Int dir)
    {
        Vector3 posA = new Vector3(roomA.position.x * gridOffset, roomA.position.y * gridOffset, 0);
        Vector3 posB = new Vector3(roomB.position.x * gridOffset, roomB.position.y * gridOffset, 0);

        Vector3 corridorPos = Vector3.zero;
        Vector3 corridorScale = Vector3.one;

        if (dir == Vector2Int.right)
        {
            float edgeA = posA.x + (roomA.width / 2f);
            float edgeB = posB.x - (roomB.width / 2f);
            float length = edgeB - edgeA;

            corridorPos = new Vector3(edgeA + (length / 2f), posA.y, 0);
            corridorScale = new Vector3(length, corridorThickness, 1); 
        }
        else if (dir == Vector2Int.up)
        {
            float edgeA = posA.y + (roomA.height / 2f);
            float edgeB = posB.y - (roomB.height / 2f);
            float length = edgeB - edgeA;

            corridorPos = new Vector3(posA.x, edgeA + (length / 2f), 0);
            corridorScale = new Vector3(corridorThickness, length, 1); 
        }

        GameObject corridor = Instantiate(corridorPrefab, corridorPos, Quaternion.identity, this.transform);
        corridor.transform.localScale = corridorScale;
        corridor.GetComponent<SpriteRenderer>().color = Color.gray; 
        spawnedObjects.Add(corridor);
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