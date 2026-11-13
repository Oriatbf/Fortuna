using System;
using DG.Tweening;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 이벤트방 핀볼(파칭코) 기계. E + 게임비를 내면 위에서 공이 떨어져 핀에 튕기고,
/// 바닥 칸에 들어간 곳의 보상(조각 / 골드 / 꽝)을 받음.
/// 판(핀, 벽, 칸, 공)은 Start에서 코드로 만들어서 프리팹이 필요 없음.
/// 이벤트방에 이 컴포넌트가 없으면 MapGenerator가 방 가운데에 하나 붙임.
/// </summary>
public class PinballMachine : MonoBehaviour
{
    public enum RewardType { Nothing, Gold, Fragment }

    [Serializable]
    public struct Slot
    {
        public RewardType type;
        public int gold; // type이 Gold일 때만
    }

    [Header("게임")]
    [SerializeField] private int cost = 30;
    [Tooltip("왼쪽부터 바닥 칸. 가운데로 갈수록 잘 들어감")]
    [SerializeField] private Slot[] slots =
    {
        new() { type = RewardType.Fragment },
        new() { type = RewardType.Gold, gold = 60 },
        new() { type = RewardType.Gold, gold = 20 },
        new() { type = RewardType.Nothing },
        new() { type = RewardType.Gold, gold = 20 },
        new() { type = RewardType.Gold, gold = 60 },
        new() { type = RewardType.Fragment },
    };

    [Header("판 모양")]
    [SerializeField] private int pegRows = 7;
    [SerializeField] private float slotWidth = 0.9f;   // 칸 하나 폭 = 핀 가로 간격
    [SerializeField] private float rowSpacing = 0.75f;
    [SerializeField] private float pegRadius = 0.1f;
    [SerializeField] private float ballRadius = 0.18f;
    [SerializeField] private float dividerHeight = 1.2f; // 칸 칸막이 높이
    [SerializeField] private float gravityScale = 0.6f;
    [SerializeField, Range(0f, 1f)] private float bounciness = 0.4f;
    [Tooltip("판끼리만 부딪히게 쓸 레이어. 공의 Wall/Enemy Mask에 없는 레이어여야 플레이어 공이 그냥 지나감")]
    [SerializeField] private int boardLayer = 2; // Ignore Raycast

    [Header("상호작용")]
    [SerializeField] private float interactRange = 2.5f; // 판 아래쪽 가운데에서 이 거리 안이면 E

    private PlayerMovement player;
    private GameObject prompt;
    private Rigidbody2D ball;
    private float stuckTime, readyTime;
    private float width, height, bottom;
    private TextMesh[] slotLabels;
    private PhysicsMaterial2D material;
    private int BoardMask => ~(1 << boardLayer); // 판 조각들이 무시할 레이어 (판 레이어 빼고 전부)

    private Vector3 Front => transform.position + Vector3.down * (height * 0.5f + 1f); // 보상, E 안내 위치

    private void Start()
    {
        BuildBoard();
        prompt = Chest.CreatePrompt(transform, Front - transform.position, 0.45f);
        var price = EnemyHealth.CreateText("Cost", Front + Vector3.down * 0.6f, Color.yellow);
        price.text = $"{cost}G";
        price.characterSize = 0.04f;
        price.transform.SetParent(transform, true);
    }

    private void Update()
    {
        if (player == null) player = FindAnyObjectByType<PlayerMovement>();
        bool near = ball == null && Time.time >= readyTime && player != null
                    && Vector2.Distance(player.transform.position, Front) <= interactRange;
        prompt.SetActive(near);
        if (near && Input.GetKeyDown(KeyCode.E)) Play();
        if (ball != null) TrackBall();
    }

    private void Play()
    {
        if (!GoldManager.Inst.UseGold(cost))
        {
            Popup("골드 부족", Color.red);
            return;
        }
        Vector2 drop = new(Random.Range(-slotWidth, slotWidth), height * 0.5f - 0.4f);
        var go = Part("PinballBall", Circle, drop, Vector2.one * ballRadius * 2f, new Color(1f, 0.85f, 0.2f), 6, true);
        ball = go.AddComponent<Rigidbody2D>();
        ball.gravityScale = gravityScale;
        ball.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ball.interpolation = RigidbodyInterpolation2D.Interpolate;
        stuckTime = 0f;
    }

    private void TrackBall()
    {
        Vector2 local = transform.InverseTransformPoint(ball.position);
        if (local.y < bottom + dividerHeight) // 칸막이 사이로 들어감 → 칸 확정
        {
            int index = Mathf.Clamp(Mathf.FloorToInt((local.x + width * 0.5f) / slotWidth), 0, slots.Length - 1);
            Destroy(ball.gameObject, 0.6f); // 칸에 들어간 게 잠깐 보이게
            ball = null;
            readyTime = Time.time + 0.6f;
            Reward(index);
            return;
        }
        // 핀 꼭대기에 딱 멈추면 살짝 밀어 줌
        stuckTime = ball.linearVelocity.sqrMagnitude < 0.02f ? stuckTime + Time.deltaTime : 0f;
        if (stuckTime > 0.5f)
        {
            ball.AddForce(new Vector2(Random.value < 0.5f ? -1f : 1f, 0.5f), ForceMode2D.Impulse);
            stuckTime = 0f;
        }
    }

    private void Reward(int index)
    {
        Slot slot = slots[index];
        slotLabels[index].transform.DOPunchScale(Vector3.one * 0.5f, 0.4f);
        switch (slot.type)
        {
            case RewardType.Fragment:
                FragmentSpawnManager.Inst.SpawnRandomFragment(Front, true);
                Popup("조각!", new Color(0.5f, 0.9f, 1f));
                break;
            case RewardType.Gold:
                GoldManager.Inst.AddGold(slot.gold);
                Popup($"+{slot.gold}G", Color.yellow);
                break;
            default:
                Popup("꽝", Color.gray);
                break;
        }
        AudioManager.Inst.PlaySFX("Bounce", slot.type == RewardType.Nothing ? 0.5f : 1.5f);
    }

    private void Popup(string message, Color color) => EnemyHealth.Popup(message, Front + Vector3.up * 0.5f, color);

    // ───────────────────────── 판 만들기 ─────────────────────────

    // 아래에서부터: 칸막이 → 핀 줄들 → 공 떨어지는 공간. 판 가운데가 transform 위치
    private void BuildBoard()
    {
        int n = slots.Length;
        width = n * slotWidth;
        height = dividerHeight + 0.6f + (pegRows - 1) * rowSpacing + 1.2f;
        bottom = -height * 0.5f;
        float left = -width * 0.5f;
        material = new PhysicsMaterial2D("Pinball") { bounciness = bounciness, friction = 0.1f };

        Part("Back", Square, Vector2.zero, new Vector2(width + 0.4f, height + 0.2f), new Color(0.08f, 0.06f, 0.12f, 0.9f), 2, null);
        Color wall = new(0.6f, 0.5f, 0.8f);
        Part("WallL", Square, new Vector2(left - 0.1f, 0f), new Vector2(0.2f, height), wall, 3, false);
        Part("WallR", Square, new Vector2(-left + 0.1f, 0f), new Vector2(0.2f, height), wall, 3, false);
        Part("Floor", Square, new Vector2(0f, bottom - 0.1f), new Vector2(width + 0.4f, 0.2f), wall, 3, false);

        slotLabels = new TextMesh[n];
        for (int k = 0; k < n; k++)
        {
            float x = left + (k + 0.5f) * slotWidth;
            if (k > 0) Part("Divider", Square, new Vector2(left + k * slotWidth, bottom + dividerHeight * 0.5f),
                new Vector2(0.08f, dividerHeight), wall, 3, false);
            slotLabels[k] = SlotLabel(slots[k], new Vector2(x, bottom + dividerHeight * 0.4f));
        }

        // 맨 아래 줄은 칸막이 바로 위(칸 경계)에, 그 위 줄은 칸 가운데에 → 번갈아 엇갈림
        float firstRow = bottom + dividerHeight + 0.6f;
        for (int r = 0; r < pegRows; r++)
        {
            float y = firstRow + r * rowSpacing;
            bool onBoundary = r % 2 == 0;
            for (int k = onBoundary ? 1 : 0; k < n; k++)
            {
                float x = left + (onBoundary ? k : k + 0.5f) * slotWidth;
                Part("Peg", Circle, new Vector2(x, y), Vector2.one * pegRadius * 2f, Color.white, 3, true);
            }
        }
    }

    private TextMesh SlotLabel(Slot slot, Vector2 local)
    {
        var text = EnemyHealth.CreateText("SlotLabel", transform.TransformPoint(local), Color.white);
        (text.text, text.color) = slot.type switch
        {
            RewardType.Fragment => ("조각", new Color(0.5f, 0.9f, 1f)),
            RewardType.Gold => ($"{slot.gold}G", Color.yellow),
            _ => ("꽝", Color.gray),
        };
        text.characterSize = 0.03f;
        text.GetComponent<MeshRenderer>().sortingOrder = 4;
        text.transform.SetParent(transform, true);
        return text;
    }

    // collider: null = 그림만, true = 원, false = 네모. 판 레이어끼리만 부딪힘
    private GameObject Part(string name, Sprite sprite, Vector2 local, Vector2 size, Color color, int order, bool? collider)
    {
        var go = new GameObject(name) { layer = boardLayer };
        go.transform.SetParent(transform, false);
        go.transform.localPosition = local;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;
        if (collider == null) return go;
        Collider2D col = collider.Value ? (Collider2D)go.AddComponent<CircleCollider2D>() : go.AddComponent<BoxCollider2D>();
        col.sharedMaterial = material;
        col.excludeLayers = BoardMask; // 플레이어/적/방 벽과는 안 부딪힘
        return go;
    }

    // 1유닛 크기 스프라이트 (흰색이라 color로 칠함)
    private static Sprite square, circle;
    private static Sprite Square => square ??= Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * 0.5f, 4f);
    private static Sprite Circle
    {
        get
        {
            if (circle != null) return circle;
            const int size = 32;
            var tex = new Texture2D(size, size);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d))); // 가장자리 1픽셀 부드럽게
            }
            tex.Apply();
            return circle = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        }
    }
}
