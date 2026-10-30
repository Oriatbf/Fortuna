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
    public int gridOffsetX = 48;  
    public int gridOffsetY = 30;  
    public int corridorThickness = 6; 

    [Header("Tilemap Settings (Floor by Room Type)")]
    public Tilemap floorTilemap; 
    public TileBase[] startRoomTiles;
    public TileBase[] combatRoomTiles;
    public TileBase[] shopRoomTiles;
    public TileBase[] eventRoomTiles;
    public TileBase[] endRoomTiles;
    public TileBase[] corridorTiles; 

    // ★ 수정됨: 정확히 8개의 벽 타일 슬롯
    [Header("Tilemap Settings (Wall 8-Slice)")]
    public Tilemap wallTilemap;
    public TileBase wallTopLeft;      // 1. 왼쪽 위 코너
    public TileBase wallMiddleLeft;   // 2. 왼쪽 중간 직선
    public TileBase wallBottomLeft;   // 3. 왼쪽 아래 코너
    public TileBase wallTopRight;     // 4. 오른쪽 위 코너
    public TileBase wallMiddleRight;  // 5. 오른쪽 중간 직선
    public TileBase wallBottomRight;  // 6. 오른쪽 아래 코너
    public TileBase wallTopCenter;    // 7. 위쪽 가운데 (가로 직선 상단)
    public TileBase wallBottomCenter; // 8. 아래쪽 가운데 (가로 직선 하단)
    
    [Header("Color Settings")]
    public Color globalTint = new Color(0.6f, 0.6f, 0.6f); 

    private Dictionary<Vector2Int, Room> rooms = new Dictionary<Vector2Int, Room>();
    private Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    private List<Vector3Int> floorPositions = new List<Vector3Int>();
    private List<TileBase> floorBases = new List<TileBase>();
    private List<Color> floorColors = new List<Color>();

    private HashSet<Vector3Int> floorPositionsSet = new HashSet<Vector3Int>();
    private List<Vector3Int> wallPositions = new List<Vector3Int>();
    private List<TileBase> wallBases = new List<TileBase>();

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
        if (floorTilemap != null) floorTilemap.ClearAllTiles(); 
        if (wallTilemap != null) wallTilemap.ClearAllTiles(); 
        
        rooms.Clear();
        floorPositions.Clear();
        floorBases.Clear();
        floorColors.Clear();
        floorPositionsSet.Clear(); 
        wallPositions.Clear();     
        wallBases.Clear();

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
        GenerateWalls();

        if (floorPositions.Count > 0)
        {
            floorTilemap.SetTiles(floorPositions.ToArray(), floorBases.ToArray());
            for (int i = 0; i < floorPositions.Count; i++)
            {
                floorTilemap.SetTileFlags(floorPositions[i], TileFlags.None);
                floorTilemap.SetColor(floorPositions[i], globalTint);
            }
        }

        if (wallPositions.Count > 0 && wallTilemap != null)
        {
            wallTilemap.SetTiles(wallPositions.ToArray(), wallBases.ToArray());
            for (int i = 0; i < wallPositions.Count; i++)
            {
                wallTilemap.SetTileFlags(wallPositions[i], TileFlags.None);
                wallTilemap.SetColor(wallPositions[i], globalTint);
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

    private TileBase GetRandomTileFromArray(TileBase[] tileArray)
    {
        if (tileArray == null || tileArray.Length == 0) return null;
        return tileArray[Random.Range(0, tileArray.Length)];
    }

    private void DrawMapOnTilemap()
    {
        if (floorTilemap == null) return;

        foreach (var kvp in rooms)
        {
            Room room = kvp.Value;
            Vector2Int pos = room.position;
            
            int startX = Mathf.RoundToInt((pos.x * gridOffsetX) - (room.width / 2f));
            int startY = Mathf.RoundToInt((pos.y * gridOffsetY) - (room.height / 2f));

            for (int x = 0; x < room.width; x++)
            {
                for (int y = 0; y < room.height; y++)
                {
                    Vector3Int tilePos = new Vector3Int(startX + x, startY + y, 0);
                    floorPositions.Add(tilePos);
                    
                    TileBase floorTileToPlace = null;
                    switch (room.type)
                    {
                        case RoomType.Start: floorTileToPlace = GetRandomTileFromArray(startRoomTiles); break;
                        case RoomType.Combat: floorTileToPlace = GetRandomTileFromArray(combatRoomTiles); break;
                        case RoomType.Shop: floorTileToPlace = GetRandomTileFromArray(shopRoomTiles); break;
                        case RoomType.Event: floorTileToPlace = GetRandomTileFromArray(eventRoomTiles); break;
                        case RoomType.End: floorTileToPlace = GetRandomTileFromArray(endRoomTiles); break;
                    }
                    
                    if (floorTileToPlace == null) floorTileToPlace = GetRandomTileFromArray(combatRoomTiles);

                    floorBases.Add(floorTileToPlace);
                    floorColors.Add(globalTint); 
                    floorPositionsSet.Add(tilePos);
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
        int roomA_StartX = Mathf.RoundToInt((roomA.position.x * gridOffsetX) - (roomA.width / 2f));
        int roomA_StartY = Mathf.RoundToInt((roomA.position.y * gridOffsetY) - (roomA.height / 2f));
        int roomB_StartX = Mathf.RoundToInt((roomB.position.x * gridOffsetX) - (roomB.width / 2f));
        int roomB_StartY = Mathf.RoundToInt((roomB.position.y * gridOffsetY) - (roomB.height / 2f));

        if (dir == Vector2Int.right) 
        {
            int startX = roomA_StartX + roomA.width; 
            int endX = roomB_StartX;                 
            int startY = Mathf.RoundToInt((roomA.position.y * gridOffsetY) - (corridorThickness / 2f));

            for (int x = startX; x < endX; x++)
            {
                for (int y = 0; y < corridorThickness; y++)
                {
                    Vector3Int tilePos = new Vector3Int(x, startY + y, 0);
                    floorPositions.Add(tilePos);
                    
                    TileBase corridorTileToPlace = GetRandomTileFromArray(corridorTiles);
                    if (corridorTileToPlace == null) corridorTileToPlace = GetRandomTileFromArray(combatRoomTiles);

                    floorBases.Add(corridorTileToPlace);
                    floorColors.Add(globalTint); 
                    floorPositionsSet.Add(tilePos); 
                }
            }
        }
        else if (dir == Vector2Int.up) 
        {
            int startY = roomA_StartY + roomA.height; 
            int endY = roomB_StartY;                  
            int startX = Mathf.RoundToInt((roomA.position.x * gridOffsetX) - (corridorThickness / 2f));

            for (int y = startY; y < endY; y++)
            {
                for (int x = 0; x < corridorThickness; x++)
                {
                    Vector3Int tilePos = new Vector3Int(startX + x, y, 0);
                    floorPositions.Add(tilePos);
                    
                    TileBase corridorTileToPlace = GetRandomTileFromArray(corridorTiles);
                    if (corridorTileToPlace == null) corridorTileToPlace = GetRandomTileFromArray(combatRoomTiles);

                    floorBases.Add(corridorTileToPlace);
                    floorColors.Add(globalTint); 
                    floorPositionsSet.Add(tilePos); 
                }
            }
        }
    }

    private void GenerateWalls()
    {
        Vector3Int[] wallCheckDirections = new Vector3Int[]
        {
            Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right,
            new Vector3Int(-1, 1, 0), new Vector3Int(1, 1, 0),
            new Vector3Int(-1, -1, 0), new Vector3Int(1, -1, 0)
        };

        HashSet<Vector3Int> wallPositionsSet = new HashSet<Vector3Int>();

        foreach (Vector3Int floorPos in floorPositionsSet)
        {
            foreach (Vector3Int dir in wallCheckDirections)
            {
                Vector3Int neighborPos = floorPos + dir;

                if (!floorPositionsSet.Contains(neighborPos) && !wallPositionsSet.Contains(neighborPos))
                {
                    wallPositionsSet.Add(neighborPos);
                    wallPositions.Add(neighborPos);
                }
            }
        }

        foreach (Vector3Int pos in wallPositions)
        {
            TileBase selectedWallTile = GetWallTileForPosition(pos);
            wallBases.Add(selectedWallTile);
        }
    }

    // 8개 타일 매핑 로직
    private TileBase GetWallTileForPosition(Vector3Int pos)
    {
        bool n = floorPositionsSet.Contains(pos + Vector3Int.up);
        bool s = floorPositionsSet.Contains(pos + Vector3Int.down);
        bool e = floorPositionsSet.Contains(pos + Vector3Int.right);
        bool w = floorPositionsSet.Contains(pos + Vector3Int.left);
        bool ne = floorPositionsSet.Contains(pos + new Vector3Int(1, 1, 0));
        bool nw = floorPositionsSet.Contains(pos + new Vector3Int(-1, 1, 0));
        bool se = floorPositionsSet.Contains(pos + new Vector3Int(1, -1, 0));
        bool sw = floorPositionsSet.Contains(pos + new Vector3Int(-1, -1, 0));

        // 1. 코너 모서리 (바닥이 양방향에 있음)
        if (s && e) return wallTopLeft;     
        if (s && w) return wallTopRight;    
        if (n && e) return wallBottomLeft;  
        if (n && w) return wallBottomRight; 

        // 2. 직선 벽 (바닥이 단방향에 있음)
        if (s) return wallTopCenter;        // 바닥이 아래에 있음 -> 위쪽 직선 벽
        if (n) return wallBottomCenter;     // 바닥이 위에 있음 -> 아래쪽 직선 벽
        if (e) return wallMiddleLeft;       // 바닥이 오른쪽에 있음 -> 왼쪽 직선 벽
        if (w) return wallMiddleRight;      // 바닥이 왼쪽에 있음 -> 오른쪽 직선 벽

        // 3. 대각선 모서리 보정
        if (se) return wallTopLeft;
        if (sw) return wallTopRight;
        if (ne) return wallBottomLeft;
        if (nw) return wallBottomRight;

        // 예외 상황 발생 시 기본 위쪽 직선 벽 반환
        return wallTopCenter != null ? wallTopCenter : wallMiddleLeft;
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