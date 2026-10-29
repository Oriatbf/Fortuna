using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using System.Linq;

public enum RoomType { None, Start, Combat, Shop, Event, End }

public class Room
{
    public Vector2Int position;
    public RoomType type;
    public int width;
    public int height;

    public Room(Vector2Int pos, RoomType type, int w, int h)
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
    
    [Header("Room Size (Tile Count)")]
    public int baseWidth = 34;     
    public int baseHeight = 16;    
    public int widthVariation = 10; 
    public int heightVariation = 5; 
    
    [Header("Grid & Corridor")]
    public int gridOffset = 60;    
    public int corridorThickness = 10; 

    [Header("Tilemap Settings")]
    public Tilemap floorTilemap; 
    public TileBase floorTile; 
    
    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    private List<Vector3Int> tilePositions = new List<Vector3Int>();
    private List<TileBase> tileBases = new List<TileBase>();
        private List<Color> tileColors = new List<Color>(); 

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
            else
            {
                Debug.Log("🎉 1챕터 올 클리어!");
            }
        }
    }

    public void GenerateStage()
    {
        if (floorTilemap != null) floorTilemap.ClearAllTiles(); 
        rooms.Clear();
        
        tilePositions.Clear();
        tileBases.Clear();
        tileColors.Clear();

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
                Vector2Int size = GetRandomRoomSize();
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

        DrawMapOnTilemap();

        if (tilePositions.Count > 0)
        {
            floorTilemap.SetTiles(tilePositions.ToArray(), tileBases.ToArray());

            for (int i = 0; i < tilePositions.Count; i++)
            {
                floorTilemap.SetTileFlags(tilePositions[i], TileFlags.None);
                floorTilemap.SetColor(tilePositions[i], tileColors[i]);
            }
        }
    }

    private Vector2Int GetRandomRoomSize()
    {
        int w = baseWidth + Random.Range(-widthVariation, widthVariation + 1);
        int h = baseHeight + Random.Range(-heightVariation, heightVariation + 1);
        return new Vector2Int(w, h);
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

    private void DrawMapOnTilemap()
    {
        if (floorTilemap == null || floorTile == null) return;

        foreach (var kvp in rooms)
        {
            Room room = kvp.Value;
            Vector2Int pos = room.position;
            
            int startX = Mathf.RoundToInt((pos.x * gridOffset) - (room.width / 2f));
            int startY = Mathf.RoundToInt((pos.y * gridOffset) - (room.height / 2f));

            Color roomColor = Color.white; 
            switch (room.type)
            {
                case RoomType.Start: roomColor = new Color(0.6f, 1f, 0.6f); break; // 연한 초록
                case RoomType.Combat: roomColor = Color.white; break;              // 원본 색상 (흰색)
                case RoomType.Shop: roomColor = new Color(1f, 0.9f, 0.5f); break;  // 연한 노랑
                case RoomType.Event: roomColor = new Color(0.9f, 0.6f, 1f); break; // 연한 보라
                case RoomType.End: roomColor = new Color(1f, 0.6f, 0.6f); break;   // 연한 빨강
            }

            for (int x = 0; x < room.width; x++)
            {
                for (int y = 0; y < room.height; y++)
                {
                    Vector3Int tilePos = new Vector3Int(startX + x, startY + y, 0);
                    tilePositions.Add(tilePos);
                    tileBases.Add(floorTile);
                    
                    tileColors.Add(roomColor); 
                }
            }

            if (rooms.ContainsKey(pos + Vector2Int.right))
                DrawCorridorOnTilemap(room, rooms[pos + Vector2Int.right], Vector2Int.right);
            if (rooms.ContainsKey(pos + Vector2Int.up))
                DrawCorridorOnTilemap(room, rooms[pos + Vector2Int.up], Vector2Int.up);
        }
    }

    private void DrawCorridorOnTilemap(Room roomA, Room roomB, Vector2Int dir)
    {
        int roomA_StartX = Mathf.RoundToInt((roomA.position.x * gridOffset) - (roomA.width / 2f));
        int roomA_StartY = Mathf.RoundToInt((roomA.position.y * gridOffset) - (roomA.height / 2f));
        int roomB_StartX = Mathf.RoundToInt((roomB.position.x * gridOffset) - (roomB.width / 2f));
        int roomB_StartY = Mathf.RoundToInt((roomB.position.y * gridOffset) - (roomB.height / 2f));

        if (dir == Vector2Int.right) 
        {
            int startX = roomA_StartX + roomA.width; 
            int endX = roomB_StartX;                 
            int startY = Mathf.RoundToInt((roomA.position.y * gridOffset) - (corridorThickness / 2f));

            for (int x = startX; x < endX; x++)
            {
                for (int y = 0; y < corridorThickness; y++)
                {
                    Vector3Int tilePos = new Vector3Int(x, startY + y, 0);
                    tilePositions.Add(tilePos);
                    tileBases.Add(floorTile);
                    
                    tileColors.Add(Color.gray); 
                }
            }
        }
        else if (dir == Vector2Int.up) 
        {
            int startY = roomA_StartY + roomA.height; 
            int endY = roomB_StartY;                  
            int startX = Mathf.RoundToInt((roomA.position.x * gridOffset) - (corridorThickness / 2f));

            for (int y = startY; y < endY; y++)
            {
                for (int x = 0; x < corridorThickness; x++)
                {
                    Vector3Int tilePos = new Vector3Int(startX + x, y, 0);
                    tilePositions.Add(tilePos);
                    tileBases.Add(floorTile);
                    
                    tileColors.Add(Color.gray); 
                }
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