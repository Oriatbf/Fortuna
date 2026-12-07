using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ShopController : MonoBehaviour
{
    [Header("상점 가격 설정")]
    public int potionPrice = 30;
    [Tooltip("조각 가격 = 이 값 × 조각 칸 수")]
    public int fragmentPricePerCell = 15;

    [Header("진열대 감지 반경 (3D 월드 단위)")]
    public float interactRadius = 1.5f;

    [Header("포션 설정")]
    public GameObject potionPrefab;
    public Transform potionSpawnPoint;
    public Vector3 potionSpawnRotation = new Vector3(90f, 0f, 0f);

    [Header("아이템 설정")]
    public Transform[] itemSpawnPoints;

    private bool hasSpawned = false;

    private void OnEnable()
    {
        if (!hasSpawned)
        {
            hasSpawned = true;
            StartCoroutine(SpawnShopItemsRoutine());
        }
    }

    private IEnumerator SpawnShopItemsRoutine()
    {
        // 1. 포션 소환 (X축 90도 회전 적용) 및 진열대 부착
        if (potionPrefab != null && potionSpawnPoint != null)
        {
            GameObject potion = Instantiate(
                potionPrefab,
                potionSpawnPoint.position,
                Quaternion.Euler(potionSpawnRotation),
                transform
            );

            ShopItemStand stand = potionSpawnPoint.GetComponent<ShopItemStand>();
            if (stand == null) stand = potionSpawnPoint.gameObject.AddComponent<ShopItemStand>();

            stand.Setup(potion, potionPrice, interactRadius);
        }

        // 2. 조각(Fragment) 소환 및 진열대 부착
        if (itemSpawnPoints != null && itemSpawnPoints.Length > 0 && FragmentSpawnManager.Inst != null)
        {
            foreach (Transform spawnPoint in itemSpawnPoints)
            {
                if (spawnPoint == null) continue;

                var existingFragments = new HashSet<FieldFragment>(FindObjectsByType<FieldFragment>(FindObjectsSortMode.None));

                FragmentSpawnManager.Inst.SpawnRandomFragment(spawnPoint.position);

                FieldFragment newlySpawned = FindObjectsByType<FieldFragment>(FindObjectsSortMode.None)
                    .FirstOrDefault(f => !existingFragments.Contains(f));

                if (newlySpawned == null)
                {
                    yield return null;
                    newlySpawned = FindObjectsByType<FieldFragment>(FindObjectsSortMode.None)
                        .FirstOrDefault(f => !existingFragments.Contains(f));
                }

                if (newlySpawned != null)
                {
                    newlySpawned.transform.SetParent(transform, true);
                    newlySpawned.transform.position = spawnPoint.position;

                    ShopItemStand stand = spawnPoint.GetComponent<ShopItemStand>();
                    if (stand == null) stand = spawnPoint.gameObject.AddComponent<ShopItemStand>();

                    int cells = newlySpawned.data != null && newlySpawned.data.cells != null ? newlySpawned.data.cells.Length : 1;
                    stand.Setup(newlySpawned.gameObject, fragmentPricePerCell * Mathf.Max(1, cells), interactRadius);
                }
            }
        }
    }
}