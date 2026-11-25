using UnityEngine;

/// <summary>
/// 다크 판타지 UI 공통 색과 그림 (그림: Resources/UI). 코드로 만드는 UI(툴팁, 조각 선택 카드, 상호작용 안내, 미니맵 등)가 같이 씀.
/// 프리팹/씬의 UI도 같은 그림(Panel, Button)과 같은 색 값을 씀.
/// </summary>
public static class UITheme
{
    public static readonly Color Text = new(0.93f, 0.89f, 0.85f);          // 뼈빛 흰색 (기본 글자)
    public static readonly Color Gold = new(1f, 0.83f, 0.42f);             // 강조 (키, 제목, 골드)
    public static readonly Color Crimson = new(0.86f, 0.17f, 0.27f);       // 경고, 최대치, 지금 위치
    public static readonly Color Backdrop = new(0.03f, 0f, 0.02f, 0.8f);   // 창 뒤를 어둡게
    public static readonly Color LabelBack = new(0.07f, 0.04f, 0.09f, 0.85f); // 작은 이름표 배경

    private const float WorldPanelPPU = 200f; // 월드 스프라이트로 쓸 때 테두리 두께 (클수록 얇음). 200이면 테두리 0.17 유닛
    private static Sprite worldPanel;

    /// <summary>월드(SpriteRenderer)용 패널 그림. 9-slice라 크기는 SpriteRenderer.size로</summary>
    public static Sprite WorldPanel
    {
        get
        {
            if (worldPanel != null) return worldPanel;
            var ui = Resources.Load<Sprite>("UI/Panel");
            worldPanel = Sprite.Create(ui.texture, ui.rect, new Vector2(0.5f, 0.5f), WorldPanelPPU, 0, SpriteMeshType.FullRect, ui.border);
            return worldPanel;
        }
    }

    /// <summary>SpriteRenderer를 패널로 바꿈. 크기는 이후 sr.size로 (localScale로 늘리면 테두리도 늘어남)</summary>
    public static void MakePanel(SpriteRenderer sr, Color tint)
    {
        sr.sprite = WorldPanel;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.color = tint;
    }
}
