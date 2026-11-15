using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/EletricEffect")]
public class EletricEffect : FragmentEffect
{
   
    public float distance = 3f;
    public int[] damageByRarity = { 1, 2, 3, 4 }; // 일반~전설, 감전 데미지
    public Color boltColor = new(0.55f, 0.85f, 1f); // 번개 색 (하늘색)

    public override void Apply(BallContext ctx, Rarity rarity)
    {
        var enemies = FindObjectsByType<EnemyHealth>();
        Vector2 at = ctx.Position; // 공에서 발동이면 공 위치, 플레이어 시전(키 입력)이면 플레이어 위치
        LightningBolt.Ring(at, distance, boltColor); // 범위 (적이 없어도 보임)
        LightningBolt.Strike(at, boltColor);         // 충격 위치에 내려침
        for (int i = 0; i < enemies.Length; i++)
        {
            if (Vector2.Distance(at, enemies[i].transform.position) > distance) continue;
            LightningBolt.Strike(enemies[i].transform.position, boltColor); // 맞은 적마다 내려침
            enemies[i].TakeDamage(damageByRarity[(int)rarity]);
        }
    }
}
