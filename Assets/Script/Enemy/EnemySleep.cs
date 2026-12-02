using System.Collections.Generic;
using UnityEngine;

// 플레이어가 방에 들어오기 전까지 적을 멈춰 두는 스크립트
// Wake()가 불리면 다시 일어남
// 적 프리팹에 붙여 두거나, 적을 생성하는 코드에서 AddComponent<EnemySleep>() 해도 된다.
[DefaultExecutionOrder(-100)]   // 다른 적 스크립트보다 먼저 실행되어야 그것들이 작동을 시작하기 전에 끌 수 있음
public class EnemySleep : MonoBehaviour
{
    [SerializeField] private bool startAsleep = true;       // 생성되자마자 잠들지 여부
    [SerializeField] private bool wakeWhenDamaged = true;   // 잠든 상태에서 맞으면 깨어남 (투사체가 튕겨 들어온 경우 등)

    // 잠든 동안에도 켜 둘 스크립트
    private static bool IsAlwaysOn(MonoBehaviour b) =>
        b is EnemySleep || b is EnemyHealth || b is EnemyHitFlash || b is EnemyWalkBob || b is BossVeinSleep ||
        b is HeartNodePuzzle;   // 자는 동안에도 HeartNode 순서/발사를 세야 함

    // 씬에 있는 모든 잠든 적 목록 (방 단위로 한꺼번에 깨우기 위해)
    private static readonly List<EnemySleep> all = new List<EnemySleep>();

    private readonly List<MonoBehaviour> sleptBehaviours = new List<MonoBehaviour>();
    private Rigidbody2D rb;
    private RigidbodyConstraints2D savedConstraints;

    public bool IsAsleep { get; private set; }

    // true면 방에 들어오거나 맞아도 깨어나지 않음. Unlock()으로만 깨울 수 있음 (보스: 혈관이 모두 끊겨야 깨어남)
    public bool Locked { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { all.Clear(); }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        all.Add(this);
        if (startAsleep) Sleep();
    }

    private void OnDestroy()
    {
        all.Remove(this);
    }

    public void Sleep()
    {
        if (IsAsleep) return;
        IsAsleep = true;

        // 켜져 있던 스크립트를 기억해 두고 끔 (나중에 그것만 다시 켜기 위해)
        sleptBehaviours.Clear();
        foreach (MonoBehaviour b in GetComponents<MonoBehaviour>())
        {
            if (IsAlwaysOn(b) || !b.enabled) continue;
            sleptBehaviours.Add(b);
            b.enabled = false;
        }

        // 몸을 그 자리에 고정 (다른 것에 밀려 돌아다니지 않도록)
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            savedConstraints = rb.constraints;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }
    }

    public void Wake()
    {
        if (!IsAsleep || Locked) return;
        IsAsleep = false;

        if (rb != null) rb.constraints = savedConstraints;

        foreach (MonoBehaviour b in sleptBehaviours)
            if (b != null) b.enabled = true;
        sleptBehaviours.Clear();
    }

    // 잠금을 풀고 깨움
    public void Unlock()
    {
        Locked = false;
        Wake();
    }

    // EnemyHealth가 맞았을 때 부름
    public void OnDamaged()
    {
        if (wakeWhenDamaged) Wake();
    }

    // 주어진 영역 안에 있는 잠든 적을 모두 깨움 (방 입구 트리거가 사용)
    public static int WakeAllInside(Bounds area)
    {
        int count = 0;
        // 목록을 복사해서 순회 (깨우는 중에 목록이 바뀔 수 있으므로)
        foreach (EnemySleep e in new List<EnemySleep>(all))
        {
            if (e == null || !e.IsAsleep) continue;
            Vector3 p = e.transform.position;
            if (area.Contains(new Vector3(p.x, p.y, area.center.z)))
            {
                e.Wake();
                count++;
            }
        }
        return count;
    }
}