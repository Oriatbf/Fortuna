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
        Vector2 ballPos = ctx.ball.transform.position;
        for (int i = 0; i < enemies.Length; i++)
        {
            if (Vector2.Distance(ballPos, enemies[i].transform.position) > distance) continue;
            LightningBolt.Spawn(ballPos, enemies[i].transform.position, boltColor); // 공 → 적 번개
            enemies[i].TakeDamage(damageByRarity[(int)rarity]);
        }
    }
}
