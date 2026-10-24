
public enum BallEventType {
    HitEnemy,           //적을 피격할 시
    KillEnemy,          //적을 죽일 시
    PlayerDamaged,      //플레이어가 피격 당할 시
    Bounce,             //튕길 시
    Launch,             //발사 시
    BallDestroyed,      //공이 사라질 시
    BallSplit,          //공 분할 시
    HitSpecialObject,   //특별 오브젝트에 튕길 시
    RoomEnter,          //새로운 방에 들어갈 시
    TravelTick,         //특정 거리
    
}

public enum Rarity
{
    Common,Rare,Epic,Legendary
}