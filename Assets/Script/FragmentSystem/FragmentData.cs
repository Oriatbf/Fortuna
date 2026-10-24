using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Fragment")]
public class FragmentData : ScriptableObject {
    public string displayName;
    [TextArea] public string description;
    public Color color;
    public Sprite pattern;
    public Vector2Int[] cells;               // 형태: (0,0) 기준 칸 좌표
    public BallEventType trigger;
    public Condition[] conditions;   // 모두 만족해야 발동, 비어 있으면 항상 발동
    public FragmentEffect[] effects;
}

public static class Cell
{
    public static Vector2Int[] GetCell(int cnt)
    {
        int maxWidth = 3;
        HashSet<Vector2Int> cells = new HashSet<Vector2Int>();
        int x = Random.Range(0, maxWidth);
        int y = Random.Range(0, maxWidth);
        cells.Add(new Vector2Int(x, y));
        List<Vector2Int> points = new List<Vector2Int>();
        points.Add(new Vector2Int(x,y));
        while(cells.Count != cnt)
        {
            Vector2Int[] dirs = RandomDir();
            bool flag = false;
            for (int i = 0; i < dirs.Length; i++)
            {
                if(x+dirs[i].x < 0 || x+dirs[i].x >= maxWidth)continue;
                if(y+dirs[i].y < 0 || y+dirs[i].y >= maxWidth)continue;
                Vector2Int target = dirs[i] + new Vector2Int(x,y);
                points.Add(target);
                cells.Add(target);
                flag = true;
                break;
            }
            if(!flag) points.RemoveAt(points.Count - 1);
            x = points[^1].x;
            y = points[^1].y;
            
        }

        return cells.ToArray();
    }

    public static Vector2Int[] RandomDir()
    {
        Vector2Int[] dirs = {Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left};
        dirs.Shuffle();
        return dirs;
    }
}