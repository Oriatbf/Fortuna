using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조각 고르기 창. 화면 가운데에 조각 후보를 띄우고, 클릭한 1개를 인벤토리에 넣는다. 이걸 rounds번 반복.
/// 열려 있는 동안 게임이 멈추고 플레이어 조작이 막힌다. 처음 Open할 때 자동으로 만들어지니 씬에 따로 둘 필요 없음.
/// 사용: FragmentPicker.Open(2, () => FragmentSpawnManager.Inst.RollChoices(3))
/// </summary>
public class FragmentPicker : MonoBehaviour
{
    public static bool IsOpen { get; private set; }
    private static FragmentPicker inst;

    // 화면 높이 10 기준 단위 (카메라 orthographicSize에 맞춰 전체를 키우고 줄임)
    private const float CardGap = 3.6f;
    private static readonly Vector3 CardSize = new(3f, 3.8f, 1f);
    private static readonly Color DimColor = UITheme.Backdrop;
    private static readonly Color CardColor = new(0.8f, 0.78f, 0.82f, 1f); // 패널 그림에 곱함 (평소엔 살짝 어둡게)
    private static readonly Color HoverColor = Color.white;
    private const int Order = 150; // 툴팁(200)보다 아래, 게임 화면보다 위

    private Func<FragmentData[]> roll;
    private int round, rounds;
    private float prevTimeScale;
    private TextMesh title;
    private readonly List<(SpriteRenderer back, FragmentData data)> cards = new();

    public static void Open(int rounds, Func<FragmentData[]> roll)
    {
        if (rounds <= 0) return;
        if (inst == null) inst = new GameObject("FragmentPicker").AddComponent<FragmentPicker>();
        inst.rounds = rounds;
        inst.round = 0;
        inst.roll = roll;
        if (!IsOpen) inst.prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        IsOpen = true;
        inst.gameObject.SetActive(true);
        inst.ShowRound();
    }

    private void Awake()
    {
        var dim = NewSprite("Dim", transform, DimColor, Order);
        dim.transform.localScale = Vector3.one * 100f; // 화면 전체 덮기

        title = EnemyHealth.CreateText("Title", Vector3.zero, UITheme.Gold);
        title.characterSize = 0.08f;
        title.GetComponent<MeshRenderer>().sortingOrder = Order + 3;
        title.transform.SetParent(transform, false);
        title.transform.localPosition = new Vector3(0f, 3f, 0f);
    }

    // 씬이 바뀌어 사라져도 게임이 멈춘 채로 남지 않게
    private void OnDestroy()
    {
        if (IsOpen) Time.timeScale = prevTimeScale;
        IsOpen = false;
    }

    private void ShowRound()
    {
        ClearCards();
        var choices = roll();
        if (choices.Length == 0) { Close(); return; } // 조각 에셋이 없음 (FragmentSpawnManager가 에러 로그)
        title.text = $"조각 선택 ({round + 1}/{rounds})";

        for (int i = 0; i < choices.Length; i++)
        {
            var card = new GameObject("Card").transform;
            card.SetParent(transform, false);
            card.localPosition = new Vector3((i - (choices.Length - 1) * 0.5f) * CardGap, 0f, 0f);

            var back = NewSprite("Back", card, CardColor, Order + 1);
            UITheme.MakePanel(back, CardColor);
            back.size = CardSize; // 9-slice: 크기는 size로 (테두리 두께 유지)

            var shape = new GameObject(choices[i].displayName).transform;
            shape.SetParent(card, false);
            shape.localPosition = new Vector3(0f, 0.4f, 0f);
            shape.localScale = Vector3.one * 0.6f;
            FragmentSpawnManager.Inst.BuildFragment(shape.gameObject, choices[i]);
            foreach (var r in shape.GetComponentsInChildren<SpriteRenderer>()) r.sortingOrder = Order + 2;

            var label = EnemyHealth.CreateText("Name", Vector3.zero, UITheme.Text);
            label.text = choices[i].displayName;
            label.characterSize = 0.04f;
            label.GetComponent<MeshRenderer>().sortingOrder = Order + 3;
            label.transform.SetParent(card, false);
            label.transform.localPosition = new Vector3(0f, -1.4f, 0f);

            cards.Add((back, choices[i]));
        }
    }

    // 카드에 마우스를 올리면 밝아지고 설명이 뜸. 버튼을 뗄 때 고름 (누를 때 고르면 같은 클릭이 공 차징으로 이어짐)
    private void Update()
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 mouse = View25D.UiPoint(cam, Input.mousePosition); // 창이 놓인 평면 위의 마우스
        foreach (var (back, data) in cards)
        {
            bool hover = back.localBounds.Contains((Vector2)back.transform.InverseTransformPoint(mouse)); // 카드 기준 좌표로 (창이 기울어 있어도 맞게)
            back.color = hover ? HoverColor : CardColor;
            back.transform.localScale = Vector3.one * (hover ? 1.04f : 1f);
            if (hover) FragmentTooltip.Show(back, data);
            else FragmentTooltip.Hide(back);
            if (hover && Input.GetMouseButtonUp(0)) { AudioManager.Inst.PlaySFX("UIClick"); Pick(data); return; } // cards가 바뀌니 바로 빠져나감
        }
    }

    // 화면 가운데에 카메라를 마주 보게 붙이고, 화면 크기에 맞춰 키움 (2D 카메라면 예전처럼 바닥 위 카메라 아래)
    private void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * View25D.UiDepth(cam), cam.transform.rotation);
        transform.localScale = Vector3.one * (View25D.UiHalfHeight(cam) / 5f);
    }

    private void Pick(FragmentData data)
    {
        InventoryManager.Inst.Add(data);
        if (++round >= rounds) Close();
        else ShowRound();
    }

    private void Close()
    {
        ClearCards();
        IsOpen = false;
        Time.timeScale = prevTimeScale;
        gameObject.SetActive(false);
    }

    private void ClearCards()
    {
        foreach (var (back, _) in cards)
        {
            FragmentTooltip.Hide(back);
            Destroy(back.transform.parent.gameObject);
        }
        cards.Clear();
    }

    private static SpriteRenderer NewSprite(string name, Transform parent, Color color, int order)
    {
        var sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sprite = FragmentTooltip.Square;
        sr.color = color;
        sr.sortingOrder = order;
        sr.transform.SetParent(parent, false);
        return sr;
    }
}
