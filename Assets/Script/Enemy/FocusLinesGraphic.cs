using UnityEngine;
using UnityEngine.UI;

// 만화 집중선: 화면 가장자리에서 가운데(보스)를 향해 뾰족해지는 선들을 UI 삼각형으로 그림
// 그림 파일 없이 선으로 그려서 어떤 해상도에서도 선명함. BossWakeCutscene이 만들어서 씀
public class FocusLinesGraphic : MaskableGraphic
{
    public int lineCount = 110;
    public float innerRadius = 300f;        // 선이 닿지 않는 가운데 빈 원 반지름(픽셀)
    public float innerJitter = 0.5f;        // 선마다 시작점이 빈 원에서 이만큼(비율) 더 바깥으로 들쭉날쭉
    public float outerRadius = 3000f;       // 선 바깥 끝 (화면 밖까지)
    public Vector2 baseWidth = new Vector2(6f, 26f);   // 바깥 끝 굵기 범위(픽셀)
    public int seed = 1;

    public void Reseed(int s) { seed = s; SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var rng = new System.Random(seed);
        Color32 col = color;
        for (int i = 0; i < lineCount; i++)
        {
            float a = (float)(rng.NextDouble() * Mathf.PI * 2f);
            float r0 = innerRadius * (1f + (float)rng.NextDouble() * innerJitter);
            float w = Mathf.Lerp(baseWidth.x, baseWidth.y, (float)rng.NextDouble()) * 0.5f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 side = new Vector2(-dir.y, dir.x);
            Vector2 tip = dir * r0;
            Vector2 b = dir * outerRadius;
            int v = vh.currentVertCount;
            vh.AddVert(tip, col, Vector2.zero);
            vh.AddVert(b + side * w, col, Vector2.zero);
            vh.AddVert(b - side * w, col, Vector2.zero);
            vh.AddTriangle(v, v + 1, v + 2);
        }
    }
}
