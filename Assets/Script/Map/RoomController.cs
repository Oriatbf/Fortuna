using System.Collections.Generic;
using _Project.Pooling;
using UnityEngine;

public class RoomController : MonoBehaviour
{
    [Header("방 설정")]
    public RoomType roomType = RoomType.Combat;
    public bool isCombatRoom = true;

    [Tooltip("보스방(스테이지 마지막 방) 여부 - MapGenerator에서 자동 설정됩니다.")]
    public bool isEndRoom = false;

    [Header("출구 문 및 도착 좌표 설정")]
    [Tooltip("전투 중 길을 막는 출구 문 오브젝트 (비워두면 위쪽 출구 문을 자동 탐색)")]
    public GameObject exitDoor;

    [Tooltip("이 방으로 이동했을 때 방 중심(transform.position) 기준 플레이어가 도착할 좌표 오프셋")]
    public Vector3 entryOffset = new Vector3(0f, 0f, -8f);

    [Header("출구 이동 콜라이더 크기 조절")]
    [Tooltip("문 중심 기준 출구 센서 위치 오프셋")]
    public Vector3 exitSensorOffset = new Vector3(0f, 0f, -0.2f);

    [Tooltip("문 오브젝트 크기에 더해질 여백 (X, Y, Z)")]
    public Vector3 exitSensorPadding = new Vector3(0.2f, 0.5f, 0.6f);

    [Tooltip("출구 센서의 최소 크기 (X, Y, Z)")]
    public Vector3 minExitSensorSize = new Vector3(1.8f, 2.0f, 1.2f);

    [Header("콤보 보상")]
    public int goldPerCombo = 2;

    private RoomController nextRoom;
    private BoxCollider exitSensorBox;
    private Vector3 exitWorldCenter;
    private Vector3 exitWorldHalfExtents;
    private bool hasExitSensor = false;

    private readonly List<GameObject> enemies = new List<GameObject>();
    private readonly List<GameObject> roomProps = new List<GameObject>();

    private bool isFighting = false;
    private bool isCleared = false;
    private bool isTransitioning = false;
    private Vector2Int gridPos;
    private Transform player;

    private static float lastMoveTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lastMoveTime = -10f;
    }

    private bool HasExitDestination => nextRoom != null || isEndRoom;

    private void Awake()
    {
        if (exitDoor == null)
        {
            exitDoor = FindDoorObject();
        }
    }

    private GameObject FindDoorObject()
    {
        string[] exactCandidates = { "ExitDoor", "UpDoor", "Door_Up", "TopDoor", "NorthDoor", "Door" };
        foreach (string candidate in exactCandidates)
        {
            Transform found = transform.Find(candidate);
            if (found != null) return found.gameObject;
        }

        GameObject bestDoor = null;
        float highestZ = float.MinValue;

        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child == transform) continue;
            string lower = child.name.ToLower();
            if (!lower.Contains("door")) continue;
            if (lower.Contains("frame") || lower.Contains("down") || lower.Contains("bottom") || lower.Contains("entry")) continue;

            if (child.position.z > highestZ)
            {
                highestZ = child.position.z;
                bestDoor = child.gameObject;
            }
        }

        return bestDoor;
    }

    public void InitRoom(Vector2Int pos, RoomController next)
    {
        gridPos = pos;
        nextRoom = next;

        if (MinimapManager.Inst != null)
            MinimapManager.Inst.AddRoom(gridPos, roomType);

        if (HasExitDestination)
        {
            if (exitDoor == null)
                exitDoor = FindDoorObject();

            if (exitDoor != null)
                CreateExitSensor();
            else
                Debug.LogWarning($"[{gameObject.name}] 출구와 연결되어야 하는데 Exit Door 오브젝트를 찾지 못했습니다!");
        }

        bool hasAliveEnemies = isCombatRoom && !AreAllEnemiesDead();
        isCleared = !hasAliveEnemies;
        SetExitOpen(!hasAliveEnemies && HasExitDestination);
    }

    public void SetRoomActive(bool active)
    {
        gameObject.SetActive(active);

        for (int i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != null)
                enemies[i].SetActive(active);
        }

        for (int i = 0; i < roomProps.Count; i++)
        {
            if (roomProps[i] != null)
                roomProps[i].SetActive(active);
        }

        if (active)
        {
            bool hasAliveEnemies = isCombatRoom && !AreAllEnemiesDead();
            SetExitOpen(!hasAliveEnemies && HasExitDestination);
        }
    }

    private void CreateExitSensor()
    {
        GetExitSensorBounds(true, out exitWorldCenter, out Vector3 sensorSize);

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

    private void GetExitSensorBounds(bool allowTempActivate, out Vector3 center, out Vector3 size)
    {
        Bounds doorBounds = GetDoorWorldBounds(allowTempActivate);

        center = doorBounds.center + exitSensorOffset;
        size = new Vector3(
            Mathf.Max(doorBounds.size.x + exitSensorPadding.x, minExitSensorSize.x),
            Mathf.Max(doorBounds.size.y + exitSensorPadding.y, minExitSensorSize.y),
            Mathf.Max(doorBounds.size.z + exitSensorPadding.z, minExitSensorSize.z)
        );
    }

    private Bounds GetDoorWorldBounds(bool allowTempActivate)
    {
        if (exitDoor == null)
            return new Bounds(transform.position, minExitSensorSize);

        bool wasDoorActive = exitDoor.activeSelf;
        if (!wasDoorActive && allowTempActivate)
        {
            exitDoor.SetActive(true);
            Physics.SyncTransforms();
        }

        bool hasValidBounds = false;
        Bounds combined = new Bounds();

        foreach (Collider col in exitDoor.GetComponentsInChildren<Collider>(true))
        {
            if (!col.enabled) continue;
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

        if (!hasValidBounds)
        {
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
        }

        if (!wasDoorActive && allowTempActivate)
        {
            exitDoor.SetActive(false);
        }

        if (hasValidBounds) return combined;

        return new Bounds(exitDoor.transform.position, minExitSensorSize);
    }

    public bool AreAllEnemiesDead()
    {
        float fallLimitY = transform.position.y - 10f;

        for (int i = 0; i < enemies.Count; i++)
        {
            GameObject enemy = enemies[i];
            if (enemy == null || !enemy.activeInHierarchy) continue;
            if (enemy.transform.position.y < fallLimitY) continue;

            return false;
        }
        return true;
    }

    public void SetExitOpen(bool open)
    {
        if (!HasExitDestination) open = false;

        if (exitDoor != null)
            exitDoor.SetActive(!open);

        if (exitSensorBox != null)
            exitSensorBox.gameObject.SetActive(open);
    }

    public Vector3 GetEntryPosition()
    {
        return transform.position + entryOffset;
    }

    public void MovePlayerToNextRoom(GameObject playerObj)
    {
        if (!HasExitDestination || playerObj == null || isTransitioning) return;
        if (!AreAllEnemiesDead()) return;
        if (ScreenFader.Inst != null && ScreenFader.Inst.IsFading) return;
        if (Time.unscaledTime - lastMoveTime < 0.4f) return;

        lastMoveTime = Time.unscaledTime;
        isTransitioning = true;

        PlayerMovement movement = playerObj.GetComponentInChildren<PlayerMovement>();
        if (movement != null) movement.enabled = false;

        Rigidbody rb = playerObj.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (nextRoom != null)
        {
            ScreenFader.Inst.FadeTransition(
                onBlackout: () =>
                {
                    nextRoom.SetRoomActive(true);
                    Physics.SyncTransforms();

                    MapGenerator.WarpPlayer(playerObj, nextRoom.GetEntryPosition());
                    nextRoom.OnPlayerEntered(playerObj);

                    SetRoomActive(false);
                    isTransitioning = false;
                },
                onComplete: () =>
                {
                    if (movement != null) movement.enabled = true;
                }
            );
        }
        else if (isEndRoom)
        {
            MapGenerator mapGen = FindAnyObjectByType<MapGenerator>();
            if (mapGen != null && mapGen.currentStage < mapGen.maxStage)
            {
                ScreenFader.Inst.FadeTransition(
                    onBlackout: () =>
                    {
                        mapGen.GoToNextStage();
                        isTransitioning = false;
                    },
                    onComplete: () =>
                    {
                        if (movement != null) movement.enabled = true;
                    }
                );
            }
            else
            {
                isTransitioning = false;
                if (movement != null) movement.enabled = true;
                if (mapGen != null) mapGen.GoToNextStage();
            }
        }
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
            SetExitOpen(HasExitDestination);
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
        EnemyHealth hp = enemy.GetComponent<EnemyHealth>();
        if (hp != null) hp.Died += OnEnemyDied;
        if (enemy.GetComponent<EnemySleep>() == null)
            enemy.AddComponent<EnemySleep>();
    }

    // 죽는 순간 바로 확인 (방 클리어 판정은 시체가 사라진 뒤라 2초 늦음). 보스는 자체 사망 연출이 있어서 제외
    private void OnEnemyDied(EnemyHealth dead)
    {
        if (!isCombatRoom || dead.GetComponent<BossDeath>() != null) return;
        foreach (GameObject enemy in enemies)
        {
            if (enemy == null || !enemy.activeInHierarchy) continue;
            EnemyHealth hp = enemy.GetComponent<EnemyHealth>();
            if (hp == null || !hp.IsDead) return; // 아직 살아 있는 적이 있음
        }
        RoomClearEffect.Play(dead.transform.position);
    }

    public void AddProp(GameObject prop)
    {
        if (prop != null)
            roomProps.Add(prop);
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
        if (isTransitioning) return;

        if (player == null)
        {
            GameObject pObj = GameObject.FindWithTag("Player");
            if (pObj != null) player = pObj.transform;
        }

        if (isFighting && !isCleared && AreAllEnemiesDead())
        {
            isFighting = false;
            isCleared = true;
            SetExitOpen(true);

            if (MinimapManager.Inst != null)
                MinimapManager.Inst.MarkRoomCleared(gridPos);

            PoolManager.Inst.Spawn<Chest>("Chest", transform.position, Quaternion.identity);
            GiveComboGold();
        }

        if (HasExitDestination && hasExitSensor && player != null && (!isCombatRoom || isCleared))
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
            GetExitSensorBounds(false, out Vector3 center, out Vector3 size);
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(center, size);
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