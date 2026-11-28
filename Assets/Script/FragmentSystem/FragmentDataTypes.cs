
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
    KeyPressed,         //키를 눌렀을 때 (KeyBindingCondition으로 어떤 키인지/쿨타임/발동 위치 지정)
    // 새 항목은 꼭 맨 뒤에 추가 (에셋에 숫자로 저장돼서 중간에 끼우면 기존 조각 trigger가 밀림)
}

// 키를 눌렀을 때 능력이 어디서 발동하는지
public enum CastOrigin
{
    Balls,  //지금 날아가는 공마다 그 공 위치에서 (공이 없으면 발동 안 함)
    Player, //플레이어 위치에서 (공이 없어도 발동)
    NextShot, //키를 누르면 장전 → 다음에 쏘는 공에 부여. 그 공에서 조각의 trigger 때 발동 (InventoryManager가 장전, PlayerShooter가 넘김)
}

// 조각 가치 등급 (FragmentData.fragmentValueRarity)
public enum Rarity
{
    Common,Rare,Epic,Legendary
}