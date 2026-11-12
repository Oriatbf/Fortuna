using UnityEngine;

public class ShopController : MonoBehaviour
{
    [Header("포션 설정")]
    public GameObject potionPrefab;       
    public Transform potionSpawnPoint;   

    [Header("아이템 설정")]
    public Transform[] itemSpawnPoints;   

    private void Start()
    {
        SpawnShopItems();
    }

    private void SpawnShopItems()
    {
        
        if (potionPrefab != null && potionSpawnPoint != null)
        {
            Instantiate(potionPrefab, potionSpawnPoint.position, Quaternion.identity, transform);
        }
        else
        {
            Debug.LogWarning("상점에 포션 프리팹이나 스폰 위치가 설정되지 않았습니다!");
        }

        
        if (itemSpawnPoints != null && itemSpawnPoints.Length > 0)
        {
            foreach (Transform spawnPoint in itemSpawnPoints)
            {
                if (spawnPoint != null)
                {
                    FragmentSpawnManager.Inst.SpawnRandomFragment(spawnPoint.position);
                }
            }
        }
    }
}