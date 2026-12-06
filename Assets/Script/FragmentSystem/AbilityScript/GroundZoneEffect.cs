using UnityEngine;

[CreateAssetMenu(menuName = "Fragment/Effect/GroundZoneEffect")]
// 맞은 적에게 장판 감시(GroundZoneWatcher)를 붙임. 한 번 붙으면 그 적이 죽을 때까지 유지 (조각 trigger는 HitEnemy로)
//  Trail: 그 적이 requires 상태인 동안 지나간 자리마다 장판 (꺼지지 않는 불꽃)
//  OnDeath: 그 적이 requires 상태로 죽으면 그 자리에 장판 (독성 분출). 공이 아니라 독/화상 틱으로 죽어도 됨
// ponytail: 공에 한 번이라도 맞은 적만 감시. 장판에만 닿은 적까지 넣으려면 StatusZone이 상태를 걸 때도 붙이면 됨 (연쇄 주의)
public class GroundZoneEffect : FragmentEffect
{
    public enum When { Trail, OnDeath }

    public When when;
    public StatusEffect requires;  // 이 상태이상이 걸려 있을 때만 (비우면 항상)
    public StatusEffect status;    // 장판이 거는 상태이상
    public int stacks = 1;         // 장판이 틱마다 거는 스택
    public float radius = 0.6f;    // 장판 반지름 (바닥 단위)
    public float lifetime = 3f;    // 장판이 남아 있는 시간(초)
    public float tickInterval = 1f; // 장판 안의 적에게 상태이상을 거는 간격(초)
    public float spacing = 0.8f;   // Trail: 이만큼 움직일 때마다 장판 하나
    public Color color = new(1f, 0.45f, 0.1f, 0.5f);

    public override void Apply(BallContext ctx)
    {
        if (ctx.target == null || ctx.target.IsDead || status == null) return;
        foreach (GroundZoneWatcher w in ctx.target.GetComponents<GroundZoneWatcher>())
            if (w.Source == this) return; // 이미 감시 중
        ctx.target.gameObject.AddComponent<GroundZoneWatcher>().Init(this, ctx.target);
    }

    public bool Ready(EnemyHealth e) => requires == null || e.Status.Has(requires);

    public void Spawn(Vector3 world, EnemyHealth ignore) =>
        StatusZone.Spawn(world, radius, lifetime, status, stacks, tickInterval, color, ignore);
}

// GroundZoneEffect가 적에게 붙이는 감시. 적이 죽으면 EnemyHealth가 스크립트를 꺼서 Trail도 멈춤
public class GroundZoneWatcher : MonoBehaviour
{
    public GroundZoneEffect Source { get; private set; }
    private EnemyHealth enemy;
    private Vector2 last;  // 마지막으로 장판을 남긴 바닥 좌표
    private bool dropping; // 상태이상이 풀렸다 다시 걸리면 바로 하나 남기게

    public void Init(GroundZoneEffect source, EnemyHealth target)
    {
        Source = source;
        enemy = target;
        if (source.when != GroundZoneEffect.When.OnDeath) return;
        enemy.Died += OnDied; // 같은 타격으로 죽어도 Start 전이라 놓치지 않게 여기서 구독
        enabled = false;      // OnDeath는 Update 필요 없음
    }

    private void OnDestroy()
    {
        if (enemy != null) enemy.Died -= OnDied;
    }

    private void OnDied(EnemyHealth e)
    {
        if (Source.Ready(e)) Source.Spawn(e.transform.position, null);
    }

    private void Update()
    {
        if (!Source.Ready(enemy)) { dropping = false; return; }
        Vector2 p = Ground3D.ToGround(transform.position);
        if (dropping && (p - last).sqrMagnitude < Source.spacing * Source.spacing) return;
        dropping = true;
        last = p;
        Source.Spawn(transform.position, enemy);
    }
}
