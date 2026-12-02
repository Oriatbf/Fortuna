// 공(Ball)이 튕길 때 알림을 받고 싶은 오브젝트가 붙이는 약속(인터페이스)
// 적(EnemyHealth)이 아닌 오브젝트(HeartNode 등)도 공에 맞았는지 알 수 있게 해 줌
// 공은 이 오브젝트를 벽처럼 튕기고(데미지 없음, 콤보 +1), OnBallHit을 불러 줌
public interface IBallHitReceiver
{
    void OnBallHit(Ball ball);
}
