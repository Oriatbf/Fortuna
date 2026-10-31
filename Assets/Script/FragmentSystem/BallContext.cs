using UnityEngine;



public class BallContext
{
    public int leftBounceCnt = 0; //남은 튕김 횟수
    public int curBounceCnt = 0;    //현재 튕김 횟수
    public int enemyBounceCnt = 0;  //적에게 튕김 횟수
    public int wallBounceCnt = 0;   //벽에 튕김 횟수
    public int gimicBounceCnt = 0;  //특수 오브젝트 튕김 횟수
    public float ballSpeed = 1.0f;  //공 속도
    public float distance = 0;      //지나온 거리
    public int damage = 1;

    public EnemyHealth target; //이번에 맞은 적 없으면 NULL , 후에 튕길 수 있는 오브젝트 클래스로 받을 예정

    
    public BallContext(int bounceCnt)
    {
        leftBounceCnt = bounceCnt; 
        curBounceCnt = 0;    
    }
    
    
    
}
