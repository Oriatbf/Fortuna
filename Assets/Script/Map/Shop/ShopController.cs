using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ShopController : MonoBehaviour
{
    [Header("상점 가격 설정")]
    public int potionPrice = 30;
    public int fragmentPrice = 100;

    [Header("포션 설정")]
    public GameObject potionPrefab;
    public Transform potionSpawnPoint;

    [Header("아이템 설정")]
    public Transform[] itemSpawnPoints;

    private void Start()
    {
        StartCoroutine(SpawnShopItemsRoutine());
    }

    private IEnumerator SpawnShopItemsRoutine()
    {
        // 1. 포션 소환 및 진열대 부착
        if (potionPrefab != null && potionSpawnPoint != null)
        {
            GameObject potion = Instantiate(potionPrefab, potionSpawnPoint.position, Quaternion.identity, transform);
            ShopItemStand stand = potionSpawnPoint.gameObject.AddComponent<ShopItemStand>();
            stand.Setup(potion.GetComponent<Collider2D>(), potionPrice);
        }

        // 2. 조각(Fragment) 소환 및 진열대 부착
        if (itemSpawnPoints != null && itemSpawnPoints.Length > 0)
        {
            foreach (Transform spawnPoint in itemSpawnPoints)
            {
                if (spawnPoint != null)
                {
                    // 소환하기 '전'에 씬에 이미 있던 조각들을 미리 기록해 둠
                    var existingFragments = new HashSet<FieldFragment>(FindObjectsByType<FieldFragment>(FindObjectsSortMode.None));

                    // 조각 생성
                    FragmentSpawnManager.Inst.SpawnRandomFragment(spawnPoint.position);

                    yield return null; 

                    // 소환한 '후'의 모든 조각을 뒤져서, 기존 명단에 없던 "방금 태어난 조각"만 낚아챔
                    FieldFragment[] currentFragments = FindObjectsByType<FieldFragment>(FindObjectsSortMode.None);
                    FieldFragment newlySpawned = currentFragments.FirstOrDefault(f => !existingFragments.Contains(f));

                    if (newlySpawned != null)
                    {
                        // 조각이 진열대와 살짝 다른 좌표에 스폰되었더라도, 진열대 정중앙 위치로 강제 정렬!
                        newlySpawned.transform.position = spawnPoint.position;

                        ShopItemStand stand = spawnPoint.gameObject.AddComponent<ShopItemStand>();
                        stand.Setup(newlySpawned.GetComponent<Collider2D>(), fragmentPrice);
                    }
                }
            }
        }
    }
}