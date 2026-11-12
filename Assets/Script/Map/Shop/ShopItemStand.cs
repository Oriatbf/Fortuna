using UnityEngine;

public class ShopItemStand : MonoBehaviour
{
    private int price;
    private Collider2D itemCollider;
    private bool isPlayerInRange = false;
    private Transform playerTransform;

    public void Setup(Collider2D spawnedItemCollider, int itemPrice)
    {
        itemCollider = spawnedItemCollider;
        price = itemPrice;

        if (itemCollider != null)
        {
            itemCollider.enabled = false;
        }

        CircleCollider2D standTrigger = gameObject.AddComponent<CircleCollider2D>();
        standTrigger.isTrigger = true;
        standTrigger.radius = 0.3f; 
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            isPlayerInRange = true;
            playerTransform = collision.transform;
            Debug.Log($"상점 물건 접근! 가격: {price}G (E키로 구매)");
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            isPlayerInRange = false;
            playerTransform = null;
        }
    }

    private void Update()
    {
        if (isPlayerInRange && Input.GetKeyDown(KeyCode.E))
        {
            if (itemCollider != null && !itemCollider.enabled)
            {
                // 포션일 경우 체력 꽉 찼으면 결제 멈춤
                HealthPotion potion = itemCollider.GetComponent<HealthPotion>();
                if (potion != null)
                {
                    PlayerHealth pHealth = playerTransform.GetComponent<PlayerHealth>();
                    if (pHealth != null && pHealth.CurrentHealth >= pHealth.MaxHealth)
                    {
                        Debug.Log("체력이 이미 가득 차서 포션을 구매할 필요가 없습니다!");
                        return; 
                    }
                }

                // 골드 확인 후 차감
                if (GoldManager.Inst.UseGold(price))
                {
                    Debug.Log($"{price}G 결제 완료! 아이템 획득!");

                    itemCollider.transform.position = playerTransform.position;
                    itemCollider.enabled = true;
                    
                    Destroy(this);
                }
                else
                {
                    Debug.Log("골드가 부족해서 살 수 없습니다.");
                }
            }
        }
    }
}