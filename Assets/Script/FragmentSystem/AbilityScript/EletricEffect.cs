using UnityEngine;
[CreateAssetMenu(menuName = "Fragment/Effect/EletricEffect")]
public class EletricEffect : FragmentEffect
{
   
    public float distance = 3f;
    public int damage = 1; // 감전 데미지
    public Color boltColor = new(0.55f, 0.85f, 1f); // 번개 색 (하늘색)

    private const float LightningVolume = 0.4f; // 번개 소리 크기 (1 = 원래). 원래 소리가 다른 효과음보다 커서 줄임

    public override void Apply(BallContext ctx)
    {
        var enemies = FindObjectsByType<EnemyHealth>();
        Vector2 at = ctx.Position; // 바닥 좌표. 공에서 발동이면 공 위치, 플레이어 시전(키 입력)이면 플레이어 위치
        AudioManager.Inst.PlaySFX("Lightning", Random.Range(0.9f, 1.05f), LightningVolume); // 한 번 발동에 한 번 (맞은 적마다 X). 피치를 조금씩 바꿔 반복감 줄임
        LightningBolt.Ring(at, distance, boltColor); // 범위 (적이 없어도 보임)
        LightningBolt.Strike(at, boltColor);         // 충격 위치에 내려침
        for (int i = 0; i < enemies.Length; i++)
        {
            Vector2 enemy = Ground3D.ToGround(enemies[i].transform.position); // 3D 월드 → 바닥 좌표 (x, z)
            if (Vector2.Distance(at, enemy) > distance) continue;
            LightningBolt.Strike(enemy, boltColor); // 맞은 적마다 내려침
            enemies[i].TakeDamage(damage);
        }
    }
}
