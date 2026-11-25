using UnityEngine;
using TMPro;

public class ShopItemStand : MonoBehaviour
{
    private int price;
    private Collider2D itemCollider;
    private bool isPlayerInRange = false;
    private Transform playerTransform;

    private TextMeshProUGUI priceUI;
    private GameObject canvasObj;

    public void Setup(Collider2D spawnedItemCollider, int itemPrice)
    {
        itemCollider = spawnedItemCollider;
        price = itemPrice;

        if (itemCollider != null)
        {
            itemCollider.enabled = false;
        }

        // 플레이어 감지용 센서
        CircleCollider2D standTrigger = gameObject.AddComponent<CircleCollider2D>();
        standTrigger.isTrigger = true;
        standTrigger.radius = 0.3f; 
        
        CreatePriceUI();
    }

    private void CreatePriceUI()
    {
        // 1. 월드 캔버스 오브젝트 생성
        canvasObj = new GameObject("PriceCanvas"); 
        canvasObj.transform.SetParent(transform);
        canvasObj.transform.localPosition = new Vector3(0, 0.7f, 0); 

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvasObj.transform.localScale = Vector3.one * 0.01f; 
        canvas.sortingOrder = 4;

        // 2. 텍스트 오브젝트 생성
        GameObject textObj = new GameObject("PriceText");
        textObj.transform.SetParent(canvasObj.transform);
        textObj.transform.localPosition = Vector3.zero;
        textObj.transform.localScale = Vector3.one;

        priceUI = textObj.AddComponent<TextMeshProUGUI>();
        priceUI.text = $"{price}G";
        priceUI.fontSize = 36;
        priceUI.alignment = TextAlignmentOptions.Center;
        priceUI.color = UITheme.Gold;
     
        canvasObj.SetActive(false); 
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            isPlayerInRange = true;
            playerTransform = collision.transform;

            if (priceUI != null) priceUI.transform.parent.gameObject.SetActive(true);
            Debug.Log($"상점 물건 접근! 가격: {price}G (E키로 구매)");
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            isPlayerInRange = false;
            playerTransform = null;

            if (priceUI != null) priceUI.transform.parent.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (isPlayerInRange && !SettingUI.IsOpen && Input.GetKeyDown(KeyCode.E))
        {
            if (itemCollider != null && !itemCollider.enabled)
            {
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

                if (GoldManager.Inst.UseGold(price))
                {
                    Debug.Log($"{price}G 결제 완료! 아이템 획득!");

                    itemCollider.transform.position = playerTransform.position;
                    itemCollider.enabled = true;
                    
                
                    if (canvasObj != null)
                    {
                        Destroy(canvasObj);
                    }
                    
                    Destroy(this); 
                }
                else
                {
                    Debug.Log("골드가 부족해서 살 수 없습니다.");
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (canvasObj != null)
        {
            Destroy(canvasObj);
        }
    }
}