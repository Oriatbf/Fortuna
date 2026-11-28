using System.Collections.Generic;
using _Project.Pooling;
using UnityEngine;

public class RoomController : MonoBehaviour
{
    [Header("방 설정")]
    public bool isCombatRoom = true;

    [Header("출구 문 및 다음 방 스폰 포인트")]
    [Tooltip("전투 중 길을 막는 문 오브젝트 (비워두면 Door / ExitDoor 이름을 자동으로 찾습니다)")]
    public GameObject exitDoor;

    [Tooltip("다음 방으로 넘어왔을 때 플레이어가 이동할 지정 스폰 포인트")]
    public Transform entryPoint;

    [Tooltip("entryPoint가 없을 때 방 중심 기준 기본 이동 오프셋")]
    public Vector3 entryOffset = new Vector3(0f, 0f, -8f);

    [Header("보스방 포탈")]
    public GameObject nextStagePortal;

    [Header("콤보 보상")]
    public int goldPerCombo = 2;

    private RoomController nextRoom;
    private BoxCollider exitSensorBox;
    private Vector3 exitWorldCenter;
    private Vector3 exitWorldHalfExtents;
    private bool hasExitSensor = false;

    private readonly List<GameObject> enemies = new List<GameObject>();

    private bool isFighting = false;
    private bool isCleared = false;
    private Vector2Int gridPos;
    private Transform player;

    private static float lastMoveTime = -10f;

    private void Awake()
    {
        if (entryPoint == null)
        {
            entryPoint = transform.Find("EntryPoint");
            if (entryPoint == null) entryPoint = transform.Find("PlayerSpawnPoint");
        }

        // Exit Door가 비어 있으면 흔히 쓰는 이름들로 자동 탐색
        if (exitDoor == null)
        {
            exitDoor = FindDoorObject();
        }

        if (nextStagePortal == null)
        {
            NextStagePortal portal = GetComponentInChildren<NextStagePortal>(true);
            if (portal != null) nextStagePortal = portal.gameObject;
        }

        if (nextStagePortal != null)
            nextStagePortal.SetActive(false);
    }

    private GameObject FindDoorObject()
    {
        string[] candidates = { "ExitDoor", "Door", "UpDoor", "Door_Up" };
        foreach (string name in candidates)
        {
            Transform found = transform.Find(name);
            if (found != null) return found.gameObject;
        }

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child != transform && child.name.ToLower().Contains("door"))
                return child.gameObject;
        }

        return null;
    }

    public void InitRoom(Vector2Int pos, RoomController next)
    {
        gridPos = pos;
        nextRoom = next;

        if (MinimapManager.Inst != null)
            MinimapManager.Inst.AddRoom(gridPos);

        if (nextRoom != null)
        {
            if (exitDoor == null)
                exitDoor = FindDoorObject();

            if (exitDoor != null)
                CreateExitSensor();
            else
                Debug.LogWarning($"[{gameObject.name}] 다음 방과 연결되어야 하는데 Exit Door 오브젝트를 찾지 못했습니다!");
        }

        bool hasAliveEnemies = isCombatRoom && !AreAllEnemiesDead();
        isCleared = !hasAliveEnemies;
        SetExitOpen(!hasAliveEnemies && nextRoom != null);
    }

    private void CreateExitSensor()
    {
        Bounds doorBounds = GetDoorWorldBounds();
        Vector3 sensorSize = new Vector3(
            Mathf.Max(doorBounds.size.x + 1.5f, 3.5f),
            Mathf.Max(doorBounds.size.y + 2.0f, 3.5f),
            Mathf.Max(doorBounds.size.z + 2.0f, 2.5f)
        );

        exitWorldCenter = doorBounds.center;
        exitWorldHalfExtents = sensorSize * 0.5f;
        hasExitSensor = true;

        GameObject sensorObj = new GameObject("ExitSensor");
        sensorObj.transform.SetParent(transform, true);
        sensorObj.transform.position = exitWorldCenter;
        sensorObj.transform.rotation = Quaternion.identity;

        Vector3 parentScale = transform.lossyScale;
        sensorObj.transform.localScale = new Vector3(
            parentScale.x != 0f ? 1f / parentScale.x : 1f,
            parentScale.y != 0f ? 1f / parentScale.y : 1f,
            parentScale.z != 0f ? 1f / parentScale.z : 1f
        );

        exitSensorBox = sensorObj.AddComponent<BoxCollider>();
        exitSensorBox.isTrigger = true;
        exitSensorBox.size = sensorSize;

        ExitSensor3D sensor = sensorObj.AddComponent<ExitSensor3D>();
        sensor.owner = this;
    }

    private Bounds GetDoorWorldBounds()
    {
        if (exitDoor == null)
            return new Bounds(transform.position, new Vector3(3.5f, 3.5f, 2.5f));

        // 1. 활성화된 콜라이더 기준 영역 계산
        bool hasValidBounds = false;
        Bounds combined = new Bounds();

        foreach (Collider col in exitDoor.GetComponentsInChildren<Collider>(true))
        {
            if (!col.enabled || !col.gameObject.activeInHierarchy) continue;
            if (col.bounds.size == Vector3.zero) continue;

            if (!hasValidBounds)
            {
                combined = col.bounds;
                hasValidBounds = true;
            }
            else
            {
                combined.Encapsulate(col.bounds);
            }
        }

        if (hasValidBounds) return combined;

        // 2. 콜라이더가 꺼져 있다면 렌더러(메시/스프라이트) 영역으로 계산
        foreach (Renderer rend in exitDoor.GetComponentsInChildren<Renderer>(true))
        {
            if (rend.bounds.size == Vector3.zero) continue;

            if (!hasValidBounds)
            {
                combined = rend.bounds;
                hasValidBounds = true;
            }
            else
            {
                combined.Encapsulate(rend.bounds);
            }
        }

        if (hasValidBounds) return combined;

        return new Bounds(exitDoor.transform.position, new Vector3(3.5f, 3.5f, 2.5f));
    }

    public bool AreAllEnemiesDead()
    {
        float fallLimitY = transform.position.y - 10f;

        for (int i = 0; i < enemies.Count; i++)
        {
            GameObject enemy = enemies[i];
            if (enemy == null || !enemy.activeInHierarchy) continue;

            // 바닥 아래로 떨어진 적은 사망 처리하여 문 잠김 방지
            if (enemy.transform.position.y < fallLimitY) continue;

            return false;
        }
        return true;
    }

    public void SetExitOpen(bool open)
    {
        if (nextRoom == null) open = false;

        if (exitDoor != null)
            exitDoor.SetActive(!open);

        if (exitSensorBox != null)
            exitSensorBox.gameObject.SetActive(open);
    }

    public Vector3 GetEntryPosition()
    {
        if (entryPoint != null)
            return entryPoint.position;

        return transform.position + entryOffset;
    }

    public void MovePlayerToNextRoom(GameObject playerObj)
    {
        if (nextRoom == null || playerObj == null) return;
        if (!AreAllEnemiesDead()) return;
        if (Time.unscaledTime - lastMoveTime < 0.35f) return;

        lastMoveTime = Time.unscaledTime;

        // 1. 다음 방 지정 스폰 포인트로 이동
        MapGenerator.WarpPlayer(playerObj, nextRoom.GetEntryPosition());

        // 2. 다음 방 입장 인식 (미니맵 갱신 + 전투 시작)
        nextRoom.OnPlayerEntered(playerObj);
    }

    public void OnPlayerEntered(GameObject playerObj)
    {
        if (playerObj == null) return;
        player = playerObj.transform;

        if (MinimapManager.Inst != null)
            MinimapManager.Inst.EnterRoom(gridPos);

        if (!isCombatRoom || AreAllEnemiesDead())
        {
            isCleared = true;
            SetExitOpen(nextRoom != null);
            return;
        }

        if (isFighting) return;

        SetExitOpen(false);
        isFighting = true;
        Ball.BestCombo = 0;

        foreach (GameObject enemy in enemies)
        {
            if (enemy == null) continue;
            EnemySleep sleep = enemy.GetComponent<EnemySleep>();
            if (sleep != null) sleep.Wake();
        }
    }

    public void AddEnemy(GameObject enemy)
    {
        enemies.Add(enemy);
        if (enemy.GetComponent<EnemySleep>() == null)
            enemy.AddComponent<EnemySleep>();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;

        GameObject playerObj = ResolvePlayerObject(other);
        if (playerObj != null)
        {
            OnPlayerEntered(playerObj);
        }
    }

    private void Update()
    {
        if (player == null)
        {
            GameObject pObj = GameObject.FindWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }

        // 1. 전투 중 적 전멸 체크
        if (isFighting && !isCleared && AreAllEnemiesDead())
        {
            isFighting = false;
            isCleared = true;
            SetExitOpen(true);

            PoolManager.Inst.Spawn<Chest>("Chest", transform.position, Quaternion.identity);
            GiveComboGold();

            if (nextStagePortal != null)
                nextStagePortal.SetActive(true);
        }

        // 2. 물리 트리거 누락 방지용 직접 위치 체크 (클리어 상태에서 출구 범위 진입 시 즉시 이동)
        if (nextRoom != null && hasExitSensor && player != null && (!isCombatRoom || isCleared))
        {
            Vector3 p = player.position;
            if (Mathf.Abs(p.x - exitWorldCenter.x) <= exitWorldHalfExtents.x &&
                Mathf.Abs(p.y - exitWorldCenter.y) <= exitWorldHalfExtents.y &&
                Mathf.Abs(p.z - exitWorldCenter.z) <= exitWorldHalfExtents.z)
            {
                MovePlayerToNextRoom(player.gameObject);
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
        EnemyHealth.Popup($"MAX COMBO {combo}  +{gold}G", at, UITheme.Gold, 0.06f);
    }

    public static GameObject ResolvePlayerObject(Collider col)
    {
        if (col == null) return null;
        if (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player"))
            return col.attachedRigidbody.gameObject;
        if (col.CompareTag("Player"))
            return col.gameObject;
        if (col.transform.root != null && col.transform.root.CompareTag("Player"))
            return col.transform.root.gameObject;
        return null;
    }

    private void OnDrawGizmos()
    {
        if (exitDoor != null)
        {
            Bounds b = GetDoorWorldBounds();
            Vector3 size = new Vector3(
                Mathf.Max(b.size.x + 1.5f, 3.5f),
                Mathf.Max(b.size.y + 2.0f, 3.5f),
                Mathf.Max(b.size.z + 2.0f, 2.5f)
            );
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(b.center, size);
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(GetEntryPosition(), 0.6f);
    }

    private class ExitSensor3D : MonoBehaviour
    {
        public RoomController owner;

        private void OnTriggerEnter(Collider other)
        {
            TryAdvance(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryAdvance(other);
        }

        private void TryAdvance(Collider other)
        {
            if (other.isTrigger || owner == null) return;
            if (!owner.AreAllEnemiesDead()) return;

            GameObject playerObj = ResolvePlayerObject(other);
            if (playerObj != null)
            {
                owner.MovePlayerToNextRoom(playerObj);
            }
        }
    }
}