using System.Collections;
using UnityEngine;

public class ShopController : MonoBehaviour
{
    [Header("상점 가격 설정")]
    public int potionPrice = 30;     // 여기서 포션 가격 설정
    public int fragmentPrice = 100;  // 여기서 조각 가격 설정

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
        // 1. 포션 소환 및 진열대(가격표) 부착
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
                    // 조각 생성
                    FragmentSpawnManager.Inst.SpawnRandomFragment(spawnPoint.position);

                    // 딱 1프레임 대기 (게임 세상에 태어날 시간 벌기)
                    yield return null; 

                    // ★ 물리 센서 대신 무조건 찾아내는 100% 확실한 방법
                    FieldFragment[] allFragments = FindObjectsOfType<FieldFragment>();
                    FieldFragment targetFragment = null;
                    float closestDist = Mathf.Infinity;

                    foreach (var frag in allFragments)
                    {
                        Collider2D col = frag.GetComponent<Collider2D>();
                        // 아직 가격표가 안 붙은(충돌체가 켜져 있는) 조각들 중에서
                        if (col != null && col.enabled)
                        {
                            // 내 진열대(spawnPoint)와 가장 가까운 조각을 찾음
                            float dist = Vector2.Distance(frag.transform.position, spawnPoint.position);
                            if (dist < 1.0f && dist < closestDist)
                            {
                                closestDist = dist;
                                targetFragment = frag;
                            }
                        }
                    }

                    // 찾은 조각에 가격표 부착
                    if (targetFragment != null)
                    {
                        ShopItemStand stand = spawnPoint.gameObject.AddComponent<ShopItemStand>();
                        stand.Setup(targetFragment.GetComponent<Collider2D>(), fragmentPrice);
                    }
                }
            }
        }
    }
}