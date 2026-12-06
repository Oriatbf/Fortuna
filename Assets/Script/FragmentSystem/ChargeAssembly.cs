using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 차징하는 동안 조각들이 발사 지점으로 날아와 공 모양으로 다시 붙는 연출. PlayerShooter가 매 프레임 Tick.
/// 바닥에 떨어진 같은 조각(BallPiece)이 있으면 그 자리에서 날아오고, 없으면(첫 발, 새로 붙인 조각) 주변에서 날아옴.
/// 조각마다 출발 시점이 달라서 하나씩 빨려 들어오고, 차징이 가득 차는 순간 마지막 조각이 붙음.
/// 조각을 안 붙인 기본 공이면 아무것도 안 함.
/// </summary>
public class ChargeAssembly : MonoBehaviour
{
    private const float Stagger = 0.5f;     // 조각들의 출발이 차징 0~50% 사이에 퍼짐 (마지막 조각은 0.5에 출발해 1.0에 도착)
    private const float NewPieceScale = 0.6f; // 바닥에 없던 조각은 이 크기에서 커지며 날아옴
    private static readonly Vector2 SpawnRing = new(1.5f, 2.5f); // 바닥에 없던 조각이 날아오는 거리

    private class Piece
    {
        public Transform t;
        public FragmentData data;
        public Vector3 from;
        public Quaternion fromRot;
        public float fromScale, toScale;
        public Vector2 slot;  // 발사 지점 기준 자리 (월드 단위)
        public float delay;   // 이 차징 비율부터 출발
        public bool vanish;   // 남는 조각: 가운데로 빨려 들어가 사라짐
    }

    private readonly List<Piece> pieces = new();
    private bool complete;

    public bool Active => pieces.Count > 0;

    /// <summary>cells: 격자판에 붙인 칸. at: 발사 지점</summary>
    public void Begin(Ball prefab, IReadOnlyDictionary<Vector2Int, FragmentData> cells, Vector2 at)
    {
        Clear();
        complete = false;
        cells = Ball.OrPlain(cells); // 조각이 없으면 한 칸짜리 정사각형이 모임 (공과 같은 모양)
        if (!prefab.TryGetComponent(out SpriteRenderer body)) return;

        float size = prefab.ShapeCellSize;
        var lying = new List<BallPiece>(BallPiece.Lying);
        // 위치/회전은 전부 바닥 좌표 (Ground3D.Root 아래, 공과 같은 평면)
        var built = Ball.BuildPieces(cells, Ground3D.Root, body.sortingLayerID, body.sortingOrder, prefab.AddHalo);
        for (int i = 0; i < built.Count; i++)
        {
            var b = built[i];
            var p = new Piece
            {
                t = b.transform, data = b.data, toScale = size,
                slot = (Vector2)b.transform.localPosition * size, // BuildPieces가 칸 단위로 둔 자리 (Root는 크기 1이라 그대로 읽음)
                delay = built.Count > 1 ? Stagger * i / (built.Count - 1) : Stagger,
            };
            int k = lying.FindIndex(l => l.data == b.data);
            if (k >= 0) // 바닥에 떨어진 같은 조각 자리에서 출발 (떨어진 건 치우고 새로 만든 걸 그 자리에 둠)
            {
                Transform l = lying[k].transform;
                p.from = l.localPosition; p.fromRot = l.localRotation; p.fromScale = l.lossyScale.x;
                Destroy(l.gameObject);
                lying.RemoveAt(k);
            }
            else
            {
                p.from = at + Random.insideUnitCircle.normalized * Random.Range(SpawnRing.x, SpawnRing.y);
                p.fromRot = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                p.fromScale = size * NewPieceScale;
            }
            pieces.Add(p);
        }

        // 남는 조각 (분열한 공들이 남긴 같은 조각, 격자판에서 뗀 조각): 가운데로 빨려 들어가 사라짐
        foreach (var l in lying)
        {
            l.Capture();
            pieces.Add(new Piece
            {
                t = l.transform, data = l.data, from = l.transform.localPosition, fromRot = l.transform.localRotation,
                fromScale = l.transform.lossyScale.x, toScale = 0f, delay = Random.Range(0f, Stagger), vanish = true,
            });
        }
        Tick(0f, at);
    }

    /// <summary>ratio: 차징 비율(0~1), at: 지금 발사 지점 (조준 방향에 따라 움직임)</summary>
    public void Tick(float ratio, Vector2 at)
    {
        foreach (var p in pieces)
        {
            float k = Mathf.Clamp01((ratio - p.delay) / (1f - Stagger));
            float e = k * k * k; // 처음엔 천천히 떠오르다가 붙기 직전에 확 빨려 들어감
            p.t.localPosition = Vector3.Lerp(p.from, at + p.slot, e); // 바닥에 누운 조각(local z)은 공 높이(z 0)로 떠오르며 날아옴
            p.t.localRotation = Quaternion.Slerp(p.fromRot, Quaternion.identity, e);
            p.t.localScale = Vector3.one * Mathf.Lerp(p.fromScale, p.toScale, e);
            if (p.vanish) p.t.gameObject.SetActive(k < 1f);
        }
        if (complete || ratio < 1f || pieces.Count == 0) return;
        complete = true; // 다 붙은 순간 번쩍
        HitEffect.Spawn(at, Vector2.up, Color.white, null, null, strong: false);
    }

    /// <summary>차징 취소: 모이던 조각을 그 자리에 다시 떨어뜨림 (다음 차징 때 또 주워 옴)</summary>
    public void Cancel()
    {
        foreach (var p in pieces)
        {
            if (!p.t.gameObject.activeSelf) { Destroy(p.t.gameObject); continue; } // 이미 빨려 들어간 남는 조각
            p.t.GetComponent<BallPiece>().Release(Random.insideUnitCircle * 2f, Random.Range(-180f, 180f));
        }
        pieces.Clear();
    }

    /// <summary>발사: 그 자리에 진짜 공이 생기니 모인 조각은 치움</summary>
    public void Clear()
    {
        foreach (var p in pieces)
            if (p.t != null) Destroy(p.t.gameObject);
        pieces.Clear();
    }

    private void OnDestroy() => Clear();
}
