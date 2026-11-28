using System.Collections.Generic;
using UnityEngine;



public class BallContext
{
    public Ball ball;
    public int leftBounceCnt = 0; //남은 튕김 횟수
    public int curBounceCnt = 0;    //현재 튕김 횟수
    public int enemyBounceCnt = 0;  //적에게 튕김 횟수
    public int wallBounceCnt = 0;   //벽에 튕김 횟수
    public int gimicBounceCnt = 0;  //특수 오브젝트 튕김 횟수
    public float ballSpeed = 1.0f;  //공 속도
    public float distance = 0;      //지나온 거리
    //콤보: 벽에 튕기면 +1, 적에게 튕기면 +2, 공이 적을 처치하면 +3 (Ball이 더함)
    //분열/추가 발사로 생긴 공은 같은 콤보를 같이 씀 (CloneForSplit이 참조를 그대로 복사) → 어느 공이 튕겨도 다 같이 오름
    public int combo { get => sharedCombo.value; set => sharedCombo.value = value; }
    private class Counter { public int value; }
    private Counter sharedCombo = new();
    public int Damage => Mathf.Max(1, Mathf.CeilToInt(combo * damageScale)); //데미지 = 콤보 × 배율 (최소 1)
    public float damageScale = 1f; //분열로 생긴 공은 부모의 Ball.splitDamageScale배 (콤보는 같이 오르고 데미지만 약함). 공마다 따로

    public EnemyHealth target; //이번에 맞은 적 없으면 NULL , 후에 튕길 수 있는 오브젝트 클래스로 받을 예정

    // 분열 (SplitEffect가 요청 → Ball이 튕긴 직후 처리)
    public int splitCount = 0;        //이번 튕김에서 분열할 공 개수 (0이면 분열 안 함)
    public float splitSpread = 20f;   //분열된 공 사이 각도
    public int splitGeneration = 0;   //지금까지 분열한 횟수 (원래 공 0)

    public bool boomerang = false;    //튕김을 다 쓰면 사라지지 않고 지나온 길을 거꾸로 되짚어 돌아옴 (한 번만, BoomerangEffect)
    public float sizeBonus = 0f;      //공 크기 보너스 (0.5면 1.5배). 충돌 판정도 같이 커짐 (GrowEffect)
    public List<float> extraShotAngles = new(); //발사 때 추가로 날릴 공의 각도 (180 = 반대 방향). Ball이 발사 직후 처리 (ExtraShotEffect)

    // 키 입력 발동 (KeyPressed 이벤트일 때만 채워짐)
    public KeyCode pressedKey = KeyCode.None; //이번에 눌린 키
    public CastOrigin castOrigin;             //어디서 발동 중인지
    public Vector2 castPosition;              //플레이어 시전일 때 위치, 바닥 좌표 (공이 없으니까)
    public FragmentData fragment;             //지금 조건/효과를 확인 중인 조각 (조각별 쿨타임용)
    public List<FragmentData> armed;          //키로 장전해서 이 공에 부여된 조각 (CastOrigin.NextShot). 분열한 공도 같이 씀

    // 효과가 쓸 위치 (바닥 좌표 x, z): 공에서 발동이면 공 위치, 플레이어 시전이면 플레이어 위치
    public Vector2 Position => ball != null ? Ground3D.ToGround(ball.transform.position) : castPosition;

    // 분열된 공용 복사본. 튕김 횟수 등은 공마다 따로 줄어들게 새 객체로 (콤보만 공유)
    public BallContext CloneForSplit(Ball ball)
    {
        var c = (BallContext)MemberwiseClone();
        c.ball = ball;
        c.target = null;
        c.splitCount = 0;
        c.extraShotAngles = new List<float>(); // 목록은 공마다 따로 (같이 쓰면 한쪽에서 비울 때 같이 비워짐)
        return c;
    }

    
    public BallContext(int bounceCnt, Ball ball)
    {
        this.ball = ball;
        leftBounceCnt = bounceCnt; 
        curBounceCnt = 0;    
    }
    
    
    
}
