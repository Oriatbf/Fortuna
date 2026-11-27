using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 공 모양 안의 조각 하나 (그 조각의 칸들을 묶은 것). Ball.BuildPieces가 만들고, 공에 붙어 있는 동안은 꺼져 있음.
/// 공이 사라지면 Release로 떨어져 나와 통째로 튀어 나가다 멈춰서 바닥에 남고,
/// 다음 차징 때 ChargeAssembly가 주워서 발사 지점의 자기 자리로 다시 붙임. 한동안 안 주워 가면 서서히 사라짐.
/// </summary>
public class BallPiece : MonoBehaviour
{
    /// <summary>떨어져 나와 바닥에 남아 있는 조각 (차징 때 ChargeAssembly가 주워 감)</summary>
    public static readonly List<BallPiece> Lying = new();

    public FragmentData data; // 직렬화: 분열 복제본(Instantiate)도 어떤 조각인지 물려받음

    private const float Drag = 5f;       // 클수록 빨리 멈춤
    private const float LieTime = 8f;    // 이만큼 지나도 안 주워 가면
    private const float FadeTime = 0.5f; // 이 시간 동안 사라짐

    private Vector2 vel;
    private float spin, age;
    private SpriteRenderer[] renderers;
    private float[] alphas;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Lying.Clear(); // Domain Reload를 꺼도 플레이마다 비움

    /// <summary>공(또는 모이던 자리)에서 떼어 내 vel로 튀어 나가게 함. 이후 바닥에 남음</summary>
    // velocity는 바닥 좌표. 조각은 Ground3D.Root(공 높이) 아래에서 움직이고, 바닥(y ≈ 0)까지 내려앉음
    public void Release(Vector2 velocity, float spinSpeed)
    {
        transform.SetParent(Ground3D.Root, true); // 공이 사라져도 남게 (월드 크기/각도 유지)
        Vector3 p = transform.localPosition;
        transform.localPosition = new Vector3(p.x, p.y, Ground3D.Height - 0.02f); // Root의 local +z = 아래: 바닥 바로 위
        vel = velocity;
        spin = spinSpeed;
        age = 0f;
        renderers = GetComponentsInChildren<SpriteRenderer>(); // 칸 + 후광
        alphas = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) alphas[i] = renderers[i].color.a;
        enabled = true;
        if (!Lying.Contains(this)) Lying.Add(this);
    }

    /// <summary>ChargeAssembly가 주워 감: 더는 혼자 움직이거나 사라지지 않음</summary>
    public void Capture()
    {
        enabled = false;
        Lying.Remove(this);
        if (renderers == null) return;
        for (int i = 0; i < renderers.Length; i++) SetAlpha(i, alphas[i]); // 사라지던 중이면 되돌림
    }

    private void Update()
    {
        // 공과 같은 시간: 느려져도 원래 속도, 멈췄을 땐(timeScale 0) 같이 멈춤
        float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        float drag = Mathf.Exp(-Drag * dt);
        transform.localPosition += (Vector3)(vel * dt);
        transform.Rotate(0f, 0f, spin * dt);
        vel *= drag;
        spin *= drag;

        age += dt;
        if (age < LieTime) return;
        float k = (age - LieTime) / FadeTime;
        if (k >= 1f) { Destroy(gameObject); return; }
        for (int i = 0; i < renderers.Length; i++) SetAlpha(i, alphas[i] * (1f - k));
    }

    private void SetAlpha(int i, float a)
    {
        if (renderers[i] == null) return;
        Color c = renderers[i].color;
        c.a = a;
        renderers[i].color = c;
    }

    private void OnDestroy() => Lying.Remove(this);
}
