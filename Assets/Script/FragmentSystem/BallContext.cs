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
    public int damage = 1;

    public EnemyHealth target; //이번에 맞은 적 없으면 NULL , 후에 튕길 수 있는 오브젝트 클래스로 받을 예정

    // 분열 (SplitEffect가 요청 → Ball이 튕긴 직후 처리)
    public int splitCount = 0;        //이번 튕김에서 분열할 공 개수 (0이면 분열 안 함)
    public float splitSpread = 20f;   //분열된 공 사이 각도
    public int splitGeneration = 0;   //지금까지 분열한 횟수 (원래 공 0)

    // 분열된 공용 복사본. 튕김 횟수/데미지 등은 그대로, 공마다 따로 줄어들게 새 객체로
    public BallContext CloneForSplit(Ball ball)
    {
        var c = (BallContext)MemberwiseClone();
        c.ball = ball;
        c.target = null;
        c.splitCount = 0;
        return c;
    }

    
    public BallContext(int bounceCnt, Ball ball)
    {
        this.ball = ball;
        leftBounceCnt = bounceCnt; 
        curBounceCnt = 0;    
    }
    
    
    
}
