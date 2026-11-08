using System.Collections.Generic;
using UnityEngine;

public class RoomController : MonoBehaviour
{
    private GameObject doorUp;
    private GameObject doorDown;
    private GameObject doorLeft;
    private GameObject doorRight;

    private List<GameObject> activeDoors = new List<GameObject>();
    
    // ★ 몬스터 관리용 변수
    private List<GameObject> enemies = new List<GameObject>();
    private bool isCleared = false; 
    private bool isFighting = false; // 현재 전투가 진행 중인지 확인

    private void Awake()
    {
        Transform up = transform.Find("Door_Up");
        if (up != null) doorUp = up.gameObject;

        Transform down = transform.Find("Door_Down");
        if (down != null) doorDown = down.gameObject;

        Transform left = transform.Find("Door_Left");
        if (left != null) doorLeft = left.gameObject;

        Transform right = transform.Find("Door_Right");
        if (right != null) doorRight = right.gameObject;
    }

    public void SetupDoors(bool hasUp, bool hasDown, bool hasLeft, bool hasRight)
    {
        activeDoors.Clear();
        ConfigureDoor(doorUp, hasUp);
        ConfigureDoor(doorDown, hasDown);
        ConfigureDoor(doorLeft, hasLeft);
        ConfigureDoor(doorRight, hasRight);
    }

    private void ConfigureDoor(GameObject doorObj, bool isConnected)
    {
        if (doorObj == null) return;
        if (isConnected)
        {
            activeDoors.Add(doorObj);
            doorObj.SetActive(false); 
        }
        else
        {
            doorObj.SetActive(true);  
        }
    }

    // ==========================================
    // ★ 추가: 맵 생성기가 몬스터를 이 방에 등록할 때 씀
    // ==========================================
    public void AddEnemy(GameObject enemy)
    {
        enemies.Add(enemy);
        enemy.SetActive(false); // 처음 스폰될 때는 숨겨둠(정지 상태)
    }

    public void CloseDoors()
    {
        foreach (GameObject door in activeDoors)
            if (door != null) door.SetActive(true);
    }

    public void OpenDoors()
    {
        foreach (GameObject door in activeDoors)
            if (door != null) door.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isCleared || !collision.CompareTag("Player")) return;

        CloseDoors();
        isFighting = true; // 전투 상태 돌입
        Debug.Log("플레이어 입장! 문이 닫히고 전투가 시작됩니다.");

        // ★ 잠들어 있던 적들 모두 깨우기
        foreach (GameObject enemy in enemies)
        {
            if (enemy != null) enemy.SetActive(true); 
        }
    }

    // ==========================================
    // ★ 추가: 매 프레임마다 적들이 다 죽었는지 감시
    // ==========================================
    private void Update()
    {
        // 전투 중일 때만 적의 생존 여부를 검사
        if (isFighting && !isCleared)
        {
            CheckEnemiesStatus();
        }
    }

    private void CheckEnemiesStatus()
    {
        bool allDead = true;

        foreach (GameObject enemy in enemies)
        {
            // 유니티에서 몬스터가 Destroy 되면 null로 처리됨
            if (enemy != null) 
            {
                allDead = false; // 살아있는 놈이 하나라도 있으면 아직 클리어 아님
                break;
            }
        }

        // 다 죽었다면?
        if (allDead)
        {
            isFighting = false;
            isCleared = true; // 클리어 처리 (다시 들어와도 안 닫힘)
            OpenDoors();      // 문 열기!
            Debug.Log("방 클리어! 모든 적을 처치하여 문이 열립니다.");
        }
    }
}