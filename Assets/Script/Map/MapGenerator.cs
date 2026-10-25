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
    [Header("Map Settings")]
    public int minRooms = 7;
    public int maxRooms = 10;
    public float roomOffset = 1.2f; 

    [Header("Room Prefabs")]
    public GameObject startRoomPrefab;
    public GameObject combatRoomPrefab;
    public GameObject shopRoomPrefab;
    public GameObject eventRoomPrefab;
    public GameObject endRoomPrefab;
    
    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    void Start()
    {
        GenerateStage();
    }

    public void GenerateStage()
    {
        rooms.Clear();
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

    private void InstantiateRooms()
    {
        foreach (var kvp in rooms)
        {
            Room room = kvp.Value;
            Vector2Int pos = room.position;
            
            Vector3 spawnPos = new Vector3(pos.x * roomOffset, pos.y * roomOffset, 0);
            
            GameObject prefabToSpawn = combatRoomPrefab;

            switch (room.type)
            {
                case RoomType.Start: prefabToSpawn = startRoomPrefab; break;
                case RoomType.Shop: prefabToSpawn = shopRoomPrefab; break;
                case RoomType.Event: prefabToSpawn = eventRoomPrefab; break;
                case RoomType.End: prefabToSpawn = endRoomPrefab; break;
            }

            GameObject spawnedRoom = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity, this.transform);

            RoomController roomController = spawnedRoom.GetComponent<RoomController>();
            if (roomController != null)
            {
                bool hasTop = rooms.ContainsKey(pos + Vector2Int.up);
                bool hasBottom = rooms.ContainsKey(pos + Vector2Int.down);
                bool hasLeft = rooms.ContainsKey(pos + Vector2Int.left);
                bool hasRight = rooms.ContainsKey(pos + Vector2Int.right);

                roomController.SetupDoors(hasTop, hasBottom, hasLeft, hasRight);
            }
        }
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