using System;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// 핀볼(파칭코) 창. 이벤트방 PinballMachine 앞에서 E를 누르면 열림 (Resources/PinballCanvas 프리팹).
/// Space로 게임비를 내면 결과 칸을 확률(slots의 weight)로 먼저 정하고, 공은 그 칸까지 핀을 하나씩 맞으며 통통 튀어 내려감 (물리 아님).
/// 판 모양은 프리팹에서 바로 고치면 됨 (공 경로는 실제 핀 위치를 따라감):
///   Pegs 아래 = 동그란 핀 (높이가 같은 핀끼리 한 줄), Walls 아래 = 벽/칸막이 (그림만), Slots 아래 = 바닥 칸 (왼쪽부터 slots 배열 순서), Drop = 공이 떨어지는 구간
/// 열려 있는 동안 게임은 멈춤
/// </summary>
public class PinballUI : MonoBehaviour
{
    public enum RewardType { Nothing, Gold, Fragment }

    [Serializable]
    public struct Slot
    {
        public RewardType type;
        public int gold; // type이 Gold일 때만
        [Tooltip("이 칸에 들어갈 비중. 모든 칸 합 대비 비율이라 합이 100이면 그대로 %")]
        public float weight;
    }

    public static bool IsOpen { get; private set; }
    public static int ToggledFrame { get; private set; } = -1; // 열고 닫은 프레임. 같은 E 입력으로 열자마자 닫히거나 다시 열리지 않게
    private static PinballUI inst;

    [Header("게임")]
    [SerializeField] private int cost = 30;
    [Tooltip("Slots 아래 칸과 같은 순서 (왼쪽부터). 조각 15% / 60G 20% / 20G 30% / 꽝 35% (같은 보상 두 칸은 반씩)")]
    [SerializeField] private Slot[] slots =
    {
        new() { type = RewardType.Fragment, weight = 7.5f },
        new() { type = RewardType.Gold, gold = 60, weight = 10f },
        new() { type = RewardType.Gold, gold = 20, weight = 15f },
        new() { type = RewardType.Nothing, weight = 35f },
        new() { type = RewardType.Gold, gold = 20, weight = 15f },
        new() { type = RewardType.Gold, gold = 60, weight = 10f },
        new() { type = RewardType.Fragment, weight = 7.5f },
    };

    [Header("연출")]
    [Tooltip("핀 하나에서 다음 핀까지 걸리는 시간 (초)")]
    [SerializeField] private float hopTime = 0.15f;
    [Tooltip("핀에 맞고 튀어 오르는 높이 (Board 픽셀)")]
    [SerializeField] private float hopHeight = 18f;

    [Header("연결")]
    [SerializeField] private RectTransform board;
    [SerializeField] private RectTransform pegs, slotRoot, drop, ball;
    [SerializeField] private Text info, result;

    public int Cost => cost;

    private readonly List<Vector2> path = new(); // 떨어지는 곳 → 맞는 핀들 → 칸 바닥
    private int segment, target, landed = -1;
    private float segmentTime, landedTime, prevTimeScale;
    private bool playing;
    private Vector3 rewardPos;

    public static void Open(PinballUI prefab, Vector3 rewardPos)
    {
        if (IsOpen || prefab == null) return;
        if (inst == null) inst = Instantiate(prefab);
        inst.rewardPos = rewardPos;
        inst.prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        IsOpen = true;
        ToggledFrame = Time.frameCount;
        inst.gameObject.SetActive(true);
        inst.ball.gameObject.SetActive(false);
        inst.result.text = "";
        inst.RefreshLabels();
        inst.RefreshInfo();
    }

    private void Close()
    {
        IsOpen = false;
        ToggledFrame = Time.frameCount;
        Time.timeScale = prevTimeScale;
        gameObject.SetActive(false);
    }

    // 씬이 바뀌어 사라져도 게임이 멈춘 채로 남지 않게
    private void OnDestroy()
    {
        if (inst != this) return;
        if (IsOpen) Time.timeScale = prevTimeScale;
        IsOpen = false;
    }

    private void Update()
    {
        if (Time.frameCount != ToggledFrame)
        {
            // 공이 굴러가는 중엔 못 닫음 (보상 받기 전에 나가지 않게)
            if (!playing && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Escape))) { Close(); return; }
            if (!playing && Input.GetKeyDown(KeyCode.Space)) Drop();
        }
        if (!playing) return;

        if (landed < 0) Move();
        else if (Time.unscaledTime - landedTime > 0.8f) // 칸에 들어간 게 잠깐 보이게
        {
            playing = false;
            ball.gameObject.SetActive(false);
        }
    }

    private void Drop()
    {
        if (!GoldManager.Inst.UseGold(cost))
        {
            ShowResult("골드 부족", Color.red);
            return;
        }
        RefreshInfo();
        target = RollSlot();
        BuildPath(target);
        segment = 0;
        segmentTime = 0f;
        landed = -1;
        playing = true;
        result.text = "";
        ball.localPosition = path[0];
        ball.gameObject.SetActive(true);
    }

    // ───────────────────────── 결과 정하기 ─────────────────────────

    private int RollSlot()
    {
        int count = Mathf.Min(slots.Length, slotRoot.childCount);
        float total = 0f;
        for (int i = 0; i < count; i++) total += Mathf.Max(0f, slots[i].weight);
        if (total <= 0f) return Random.Range(0, slotRoot.childCount); // 비중을 안 적었으면 아무 칸
        float roll = Random.value * total;
        for (int i = 0; i < count; i++)
        {
            roll -= Mathf.Max(0f, slots[i].weight);
            if (roll < 0f) return i;
        }
        return count - 1;
    }

    // 위에서부터 핀 줄마다 지금 위치 바로 왼쪽/오른쪽 핀 중 하나에 맞음 (파칭코처럼 반 칸씩 좌우로).
    // 목표 칸이 멀수록, 남은 줄이 적을수록 목표 쪽 핀을 고를 확률이 높아져서 자연스럽게 그 칸으로 모임
    private void BuildPath(int slotIndex)
    {
        path.Clear();
        float radius = ball.rect.width * 0.5f;
        Rect zone = LocalRect(drop);
        float x = Random.Range(zone.xMin, zone.xMax);
        path.Add(new Vector2(x, zone.center.y));

        Rect slot = LocalRect((RectTransform)slotRoot.GetChild(slotIndex));
        float goal = slot.center.x;
        var rows = PegRows(zone.center.y);
        for (int i = 0; i < rows.Count; i++)
        {
            Rect? left = null, right = null;
            foreach (var p in rows[i])
            {
                if (p.center.x <= x) { if (left == null || p.center.x > left.Value.center.x) left = p; }
                else if (right == null || p.center.x < right.Value.center.x) right = p;
            }
            if (left == null && right == null) continue;

            Rect hit;
            if (left == null) hit = right.Value;       // 벽 쪽 끝이면 안쪽으로만
            else if (right == null) hit = left.Value;
            else
            {
                bool goRight = goal > x;
                Rect toward = goRight ? right.Value : left.Value, away = goRight ? left.Value : right.Value;
                float step = Mathf.Max(1f, Mathf.Abs(toward.center.x - x));
                float chance = 0.5f + 0.5f * Mathf.Clamp01(Mathf.Abs(goal - x) / (step * (rows.Count - i)));
                hit = Random.value < chance ? toward : away;
            }
            x = hit.center.x;
            path.Add(new Vector2(x, hit.yMax + radius)); // 핀 꼭대기에 맞음
        }
        path.Add(new Vector2(goal + Random.Range(-0.2f, 0.2f) * slot.width, slot.yMin + radius)); // 마지막엔 꼭 목표 칸 바닥으로
    }

    // Drop보다 아래 있는 핀을 높이가 같은 것끼리 묶어서 위 줄부터
    private List<List<Rect>> PegRows(float belowY)
    {
        var rows = new List<List<Rect>>();
        foreach (var p in RectsOf(pegs).Where(p => p.center.y < belowY).OrderByDescending(p => p.center.y))
        {
            var last = rows.Count > 0 ? rows[rows.Count - 1] : null;
            if (last != null && Mathf.Abs(last[0].center.y - p.center.y) < p.height * 0.5f) last.Add(p);
            else rows.Add(new List<Rect> { p });
        }
        return rows;
    }

    // ───────────────────────── 움직임 ─────────────────────────

    // 경로 점 사이를 한 칸씩: 처음은 떨어지며 빨라지고, 핀에 맞을 때마다 살짝 튀어 오름
    private void Move()
    {
        Vector2 a = path[segment], b = path[segment + 1];
        bool first = segment == 0, last = segment == path.Count - 2;
        float duration = hopTime * (first ? 1.5f : last ? 1.8f : 1f);
        segmentTime += Time.unscaledDeltaTime;
        float s = Mathf.Clamp01(segmentTime / duration);
        float y = Mathf.Lerp(a.y, b.y, first || last ? s * s : s);
        float hop = first ? 0f : hopHeight * 4f * s * (1f - s);
        ball.localPosition = new Vector2(Mathf.Lerp(a.x, b.x, s), y + hop);
        if (s < 1f) return;

        segment++;
        segmentTime = 0f;
        if (segment < path.Count - 1) return;
        landed = target;
        landedTime = Time.unscaledTime;
        Reward(target);
    }

    // ───────────────────────── 보상 / 표시 ─────────────────────────

    private void Reward(int index)
    {
        var slotView = slotRoot.GetChild(index);
        slotView.DOKill(true);
        slotView.DOPunchScale(Vector3.one * 0.25f, 0.4f).SetUpdate(true);
        if (index >= slots.Length) { ShowResult("꽝", Color.gray); return; } // 칸이 배열보다 많으면 꽝

        Slot slot = slots[index];
        switch (slot.type)
        {
            case RewardType.Fragment:
                FragmentSpawnManager.Inst.SpawnRandomFragment(rewardPos, true); // 기계 앞에 떨어짐 (창을 닫고 줍기)
                ShowResult("조각!", new Color(0.5f, 0.9f, 1f));
                break;
            case RewardType.Gold:
                GoldManager.Inst.AddGold(slot.gold);
                ShowResult($"+{slot.gold}G", Color.yellow);
                break;
            default:
                ShowResult("꽝", Color.gray);
                break;
        }
        RefreshInfo();
        AudioManager.Inst.PlaySFX("Bounce", slot.type == RewardType.Nothing ? 0.5f : 1.5f);
    }

    private void ShowResult(string message, Color color)
    {
        result.text = message;
        result.color = color;
        result.transform.DOKill(true);
        result.transform.DOPunchScale(Vector3.one * 0.3f, 0.3f).SetUpdate(true);
    }

    private void RefreshInfo() => info.text = $"보유 {GoldManager.Inst.CurrentGold}G  ·  한 판 {cost}G";

    private void RefreshLabels()
    {
        for (int i = 0; i < slotRoot.childCount; i++)
        {
            var label = slotRoot.GetChild(i).GetComponentInChildren<Text>();
            if (label == null) continue;
            Slot slot = i < slots.Length ? slots[i] : default;
            (label.text, label.color) = slot.type switch
            {
                RewardType.Fragment => ("조각", new Color(0.5f, 0.9f, 1f)),
                RewardType.Gold => ($"{slot.gold}G", Color.yellow),
                _ => ("꽝", Color.gray),
            };
        }
    }

    // ───────────────────────── 판 모양 읽기 ─────────────────────────

    private Rect[] RectsOf(RectTransform parent)
    {
        var rects = new Rect[parent.childCount];
        for (int i = 0; i < rects.Length; i++) rects[i] = LocalRect((RectTransform)parent.GetChild(i));
        return rects;
    }

    // Board 기준 좌표의 사각형 (Board 안 어디에 두든, 크기를 바꾸든 그대로 계산됨)
    private readonly Vector3[] corners = new Vector3[4];
    private Rect LocalRect(RectTransform rt)
    {
        rt.GetWorldCorners(corners);
        Vector2 a = board.InverseTransformPoint(corners[0]), b = board.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
}
