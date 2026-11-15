using System.Collections.Generic;
using _Project.Pooling;
using UnityEngine;

public class RoomController : MonoBehaviour
{
    [Header("Room Settings")]
    // ★ 보스방 프리팹도 이 체크박스가 켜져 있어야 입장 시 문이 닫힙니다.
    public bool isCombatRoom = true;

    [Header("보스방 설정")]
    [Tooltip("비워두면 방 자식 오브젝트 중 NextStagePortal을 자동으로 찾습니다.")]
    public GameObject nextStagePortal;

    [Header("콤보 보상")]
    [Tooltip("방을 클리어하면 이 방에서 나온 최대 콤보 × 이 값만큼 골드")]
    public int goldPerCombo = 2;

    private GameObject doorUp, doorDown, doorLeft, doorRight;
    private List<GameObject> activeDoors = new List<GameObject>();
    private List<GameObject> enemies = new List<GameObject>();
    
    private bool isCleared = false; 
    private bool isFighting = false;
    private Vector2Int gridPos;
    private Transform player; // 콤보 보상 글자 띄울 위치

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

        // 포탈이 직접 연결되지 않았다면 자식 오브젝트(비활성화 포함)에서 자동 탐색
        if (nextStagePortal == null)
        {
            NextStagePortal portal = GetComponentInChildren<NextStagePortal>(true);
            if (portal != null) nextStagePortal = portal.gameObject;
        }

        // 방 생성 시점에는 포탈 숨김 (클리어 후 활성화)
        if (nextStagePortal != null)
        {
            nextStagePortal.SetActive(false);
        }
    }

    private void Start()
    {
        gridPos = new Vector2Int(
            Mathf.RoundToInt(transform.position.x / 48f), 
            Mathf.RoundToInt(transform.position.y / 30f)
        );

        if (MinimapManager.Inst != null) MinimapManager.Inst.AddRoom(gridPos);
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
        if (isConnected) { activeDoors.Add(doorObj); doorObj.SetActive(false); }
        else doorObj.SetActive(true);  
    }

    public void AddEnemy(GameObject enemy)
    {
        enemies.Add(enemy);

        // 보이는 상태로 가만히 서 있다가, 플레이어가 방에 들어오면 움직이기 시작
        if (enemy.GetComponent<EnemySleep>() == null)
            enemy.AddComponent<EnemySleep>();
    }

    public void CloseDoors()
    {
        foreach (GameObject door in activeDoors) if (door != null) door.SetActive(true);
    }

    public void OpenDoors()
    {
        foreach (GameObject door in activeDoors) if (door != null) door.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player")) return;

        // 1. 미니맵 현재 위치 업데이트
        if (MinimapManager.Inst != null) MinimapManager.Inst.EnterRoom(gridPos);

        // 2. 안전방이거나 이미 클리어한 방이면 문 안 닫음
        if (!isCombatRoom || isCleared) return;

        // 3. 전투방(보스방 포함)일 경우 문을 닫고 전투 돌입
        CloseDoors();
        isFighting = true;
        Ball.BestCombo = 0;
        player = collision.transform;

        // 잠들어 있던 적(보스 포함)들을 깨움
        foreach (GameObject enemy in enemies)
        {
            if (enemy == null) continue;
            EnemySleep sleep = enemy.GetComponent<EnemySleep>();
            if (sleep != null) sleep.Wake();
        }
    }

    private void Update()
    {
        if (isFighting && !isCleared) CheckEnemiesStatus();
    }

    private void CheckEnemiesStatus()
    {
        bool allDead = true;
        foreach (GameObject enemy in enemies)
        {
            if (enemy != null) { allDead = false; break; }
        }

        if (allDead)
        {
            isFighting = false;
            isCleared = true; 
            OpenDoors();
            PoolManager.Inst.Spawn<Chest>("Chest", transform.position, Quaternion.identity);
            GiveComboGold();

            // ★ 보스방 클리어 시 다음 스테이지 포탈 활성화
            if (nextStagePortal != null)
            {
                nextStagePortal.SetActive(true);
            }
        }
    }

    private void GiveComboGold()
    {
        int combo = Ball.BestCombo;
        int gold = combo * goldPerCombo;
        if (gold <= 0) return;
        GoldManager.Inst.AddGold(gold);
        Vector3 at = player != null ? player.position + Vector3.up * 1.5f : transform.position;
        EnemyHealth.Popup($"MAX COMBO {combo}  +{gold}G", at, Color.yellow, 0.06f);
    }
}