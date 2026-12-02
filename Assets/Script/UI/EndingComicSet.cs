using UnityEngine;

/// <summary>승리/패배 4컷 만화 그림 (Resources/EndingComics 에셋). EndingComic이 읽음</summary>
[CreateAssetMenu(menuName = "Fortuna/Ending Comic Set")]
public class EndingComicSet : ScriptableObject
{
    [Tooltip("읽는 순서대로 4장 (왼쪽 위 → 오른쪽 위 → 왼쪽 아래 → 오른쪽 아래)")]
    public Texture2D[] victory;
    public Texture2D[] defeat;
    [Tooltip("나타날 때 번쩍이며 흔들리는 칸 번호 (0부터). -1이면 없음")]
    public int victoryImpact = 1;
    public int defeatImpact = 2;
}
