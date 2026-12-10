using System.Collections;
using System.Collections.Generic;
using _Project.Pooling;
using UnityEngine;

public enum DoorOpenStyle
{
    SinkDown,   // 바닥 아래로 가라앉으며 열림
    ScaleDown,  // 크기가 줄어들며 사라짐
    Instant     // 즉시 사라짐
}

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

    [Header("문 열림 연출 설정")]
    public DoorOpenStyle doorOpenStyle = DoorOpenStyle.SinkDown;

    [Tooltip("문이 열리고 닫히는 데 걸리는 시간 (초)")]
    public float doorAnimDuration = 0.6f;

    [Tooltip("SinkDown 선택 시 바닥 아래로 가라앉는 깊이")]
    public float doorSinkDistance = 2.5f;

    [Tooltip("방 클리어 시 보상 상자 스폰 여부 (MapGenerator에서 자동 설정)")]
    public bool spawnRewardChest = true;
    [Header("보상 상자 스폰 위치")]
    [Tooltip("출구 문 X/Z 중심 및 방 바닥 Y 기준 상자 스폰 오프셋 (기본값: 문 앞쪽 2.5m)")]
    
    public Vector3 chestOffsetFromDoor = new Vector3(0f, 0f, -5.0f);

    [Header("출구 이동 콜라이더 크기 조절")]
    [Tooltip("문 중심 기준 출구 센서 위치 오프셋")]
    public Vector3 exitSensorOffset = new Vector3(0f, 0f, -0.2f);

    [Tooltip("문 오브젝트 크기에 더해질 여백 (X, Y, Z)")]
    public Vector3 exitSensorPadding = new Vector3(0.2f, 0.5f, 0.6f);

    [Tooltip("출구 센서의 최소 크기 (X, Y, Z)")]
    public Vector3 minExitSensorSize = new Vector3(1.8f, 2.0f, 1.2f);

    [Header("콤보 보상")]
    private int goldPerCombo = 1;

    [Header("전투 중 떨어지는 잔해")]
    [Tooltip("켜면 전투 중 플레이어 근처에 잔해가 떨어짐 (예고 그림자 → 낙하 피해 → 잠시 장애물로 남음)")]
    public bool useDebris = true;
    [Tooltip("잔해가 떨어지는 간격(초) 최소~최대")]
    public Vector2 debrisInterval = new Vector2(2.5f, 4.5f);
    [Tooltip("플레이어 주변 이 반경 안에 떨어짐")]
    public float debrisRadius = 5f;
    [Tooltip("잔해 크기 (지름)")]
    public float debrisSize = 1.6f;
    [Tooltip("떨어지기 전 그림자 예고 시간(초). 길수록 피하기 쉬움")]
    public float debrisWarnTime = 1.0f;
    [Tooltip("떨어진 뒤 장애물로 남는 시간(초)")]
    public float debrisStayTime = 6f;
    public int debrisDamage = 1;

    private float nextDebrisTime;

    private RoomController nextRoom;
    private BoxCollider exitSensorBox;
    private Vector3 exitWorldCenter;
    private Vector3 exitWorldHalfExtents;
    private bool hasExitSensor = false;

    private Vector3 doorInitialLocalPos;
    private Vector3 doorInitialLocalScale;
    private bool hasCachedDoorTransform = false;
    private Coroutine doorAnimCoroutine;
    private bool isExitCurrentlyOpen = false;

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

        CacheDoorTransform();
    }

    private void CacheDoorTransform()
    {
        if (exitDoor != null && !hasCachedDoorTransform)
        {
            doorInitialLocalPos = exitDoor.transform.localPosition;
            doorInitialLocalScale = exitDoor.transform.localScale;
            hasCachedDoorTransform = true;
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

            CacheDoorTransform();

            if (exitDoor != null)
                CreateExitSensor();
            else
                Debug.LogWarning($"[{gameObject.name}] 출구와 연결되어야 하는데 Exit Door 오브젝트를 찾지 못했습니다!");
        }

        bool hasAliveEnemies = isCombatRoom && !AreAllEnemiesDead();
        isCleared = !hasAliveEnemies;
        SetExitOpen(!hasAliveEnemies && HasExitDestination, instant: true);
    }

    public void SetRoomActive(bool active)
    {
        if (!active && doorAnimCoroutine != null)
        {
            StopCoroutine(doorAnimCoroutine);
            doorAnimCoroutine = null;
            ResetDoorState(!isExitCurrentlyOpen);
        }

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
            SetExitOpen(!hasAliveEnemies && HasExitDestination, instant: true);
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

    public void SetExitOpen(bool open, bool instant = false)
    {
        if (!HasExitDestination) open = false;
        isExitCurrentlyOpen = open;

        if (exitSensorBox != null)
            exitSensorBox.gameObject.SetActive(open);

        if (exitDoor == null) return;
        CacheDoorTransform();

        if (doorAnimCoroutine != null)
        {
            StopCoroutine(doorAnimCoroutine);
            doorAnimCoroutine = null;
        }

        if (instant || doorOpenStyle == DoorOpenStyle.Instant || !gameObject.activeInHierarchy || doorAnimDuration <= 0f)
        {
            ResetDoorState(!open);
            return;
        }

        doorAnimCoroutine = StartCoroutine(CoAnimateDoor(open));
    }

    private void ResetDoorState(bool doorVisible)
    {
        if (exitDoor == null) return;

        if (hasCachedDoorTransform)
        {
            exitDoor.transform.localPosition = doorInitialLocalPos;
            exitDoor.transform.localScale = doorInitialLocalScale;
        }

        SetDoorCollidersEnabled(doorVisible);
        exitDoor.SetActive(doorVisible);
    }

    private void SetDoorCollidersEnabled(bool enabledState)
    {
        if (exitDoor == null) return;
        foreach (Collider col in exitDoor.GetComponentsInChildren<Collider>(true))
        {
            col.enabled = enabledState;
        }
    }

    private IEnumerator CoAnimateDoor(bool opening)
    {
        if (opening)
        {
            // 문이 열리는 동안 플레이어가 막히지 않도록 물리 콜라이더는 즉시 해제
            SetDoorCollidersEnabled(false);

            float elapsed = 0f;
            Vector3 startPos = exitDoor.transform.localPosition;
            Vector3 targetPos = doorInitialLocalPos + Vector3.down * doorSinkDistance;
            Vector3 startScale = exitDoor.transform.localScale;

            while (elapsed < doorAnimDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / doorAnimDuration));

                if (doorOpenStyle == DoorOpenStyle.SinkDown)
                {
                    Vector3 pos = Vector3.Lerp(startPos, targetPos, t);
                    // 돌문이 가라앉는 느낌의 미세 진동
                    pos.x += Mathf.Sin(elapsed * 55f) * 0.03f * (1f - t);
                    exitDoor.transform.localPosition = pos;
                }
                else if (doorOpenStyle == DoorOpenStyle.ScaleDown)
                {
                    exitDoor.transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
                }

                yield return null;
            }

            ResetDoorState(false);
        }
        else
        {
            // 전투 시작 시 문이 바닥에서 올라오며 닫힘
            exitDoor.SetActive(true);
            SetDoorCollidersEnabled(true);

            Vector3 startPos = (doorOpenStyle == DoorOpenStyle.SinkDown)
                ? doorInitialLocalPos + Vector3.down * doorSinkDistance
                : doorInitialLocalPos;
            Vector3 startScale = (doorOpenStyle == DoorOpenStyle.ScaleDown)
                ? Vector3.zero
                : doorInitialLocalScale;

            exitDoor.transform.localPosition = startPos;
            exitDoor.transform.localScale = startScale;

            float elapsed = 0f;
            while (elapsed < doorAnimDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / doorAnimDuration));

                exitDoor.transform.localPosition = Vector3.Lerp(startPos, doorInitialLocalPos, t);
                exitDoor.transform.localScale = Vector3.Lerp(startScale, doorInitialLocalScale, t);

                yield return null;
            }

            ResetDoorState(true);
        }

        doorAnimCoroutine = null;
    }

    public Vector3 GetEntryPosition()
    {
        return transform.position + entryOffset;
    }

    public Vector3 GetChestSpawnPosition()
    {
        if (exitDoor != null)
        {
            Bounds doorBounds = GetDoorWorldBounds(false);
            return new Vector3(
                doorBounds.center.x + chestOffsetFromDoor.x,
                transform.position.y + chestOffsetFromDoor.y,
                doorBounds.center.z + chestOffsetFromDoor.z
            );
        }

        return transform.position + chestOffsetFromDoor;
    }

    // force: 적이 남아 있어도 이동 (치트 F3)
    public void MovePlayerToNextRoom(GameObject playerObj, bool force = false)
    {
        if (!HasExitDestination || playerObj == null || isTransitioning) return;
        if (!force && !AreAllEnemiesDead()) return;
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
        nextDebrisTime = Time.time + debrisInterval.y;   // 들어오자마자 떨어지지 않게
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
        if (!isCombatRoom || EndingComic.IsBoss(dead)) return;   // 심장/슬라임/창자 보스 모두 (창자 보스는 이게 카메라를 플레이어에게 돌려보내 사망 연출을 끊었음)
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

            if (spawnRewardChest)
                PoolManager.Inst.Spawn<Chest>("Chest", GetChestSpawnPosition(), Quaternion.identity);
            GiveComboGold();
            FallingDebris.ClearAll();
        }

        if (useDebris && isFighting && !isCleared && player != null && Time.time >= nextDebrisTime)
        {
            nextDebrisTime = Time.time + Random.Range(debrisInterval.x, debrisInterval.y);
            TryDropDebris();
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

    // 플레이어 주변 빈 바닥을 골라 잔해를 떨어뜨림. 벽 안/벽 너머(방 밖)는 피함
    private void TryDropDebris()
    {
        int wallMask = LayerMask.GetMask("Wall");
        Vector3 from = player.position + Vector3.up * 0.5f;
        for (int i = 0; i < 6; i++)
        {
            Vector2 r = Random.insideUnitCircle * debrisRadius;
            Vector3 ground = new Vector3(player.position.x + r.x, player.position.y, player.position.z + r.y);
            Vector3 check = ground + Vector3.up * 0.5f;
            if (Physics.Linecast(from, check, wallMask)) continue;                       // 벽 너머
            if (Physics.CheckSphere(check, debrisSize * 0.5f, wallMask)) continue;       // 벽/다른 잔해와 겹침
            FallingDebris.Spawn(ground, debrisSize, debrisWarnTime, debrisStayTime, debrisDamage);
            return;
        }
    }

    private void GiveComboGold()
    {
        int combo = Ball.BestCombo;
        int gold = combo * goldPerCombo;
        if (gold <= 0) return;

        GoldManager.Inst.AddGold(gold);
        Vector3 at = player != null ? player.position + Vector3.up * 1.5f : transform.position;
        GoldRewardFx.Show(combo, gold, at);   // 룬 금화가 튀어나와 골드 표시로 날아감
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

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(GetChestSpawnPosition(), 0.5f);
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