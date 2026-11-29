using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class ShopItemStand : MonoBehaviour
{
    private int price;
    private GameObject itemObject;
    private Collider[] itemColliders;
    private bool isPurchased = false;
    private bool isPlayerInRange = false;
    private Transform playerTransform;

    private TextMeshProUGUI priceUI;
    private GameObject canvasObj;
    private SphereCollider standTrigger;

    public void Setup(GameObject spawnedItem, int itemPrice, float triggerRadius = 1.5f)
    {
        itemObject = spawnedItem;
        price = itemPrice;

        if (itemObject != null)
        {
            itemColliders = itemObject.GetComponentsInChildren<Collider>(true);
            SetItemCollidersEnabled(false);
        }

        // 3D 플레이어 감지용 트리거 센서
        standTrigger = GetComponent<SphereCollider>();
        if (standTrigger == null)
            standTrigger = gameObject.AddComponent<SphereCollider>();

        standTrigger.isTrigger = true;
        standTrigger.radius = triggerRadius;

        CreatePriceUI();
    }

    private void SetItemCollidersEnabled(bool enabledState)
    {
        if (itemColliders == null) return;
        for (int i = 0; i < itemColliders.Length; i++)
        {
            if (itemColliders[i] != null)
                itemColliders[i].enabled = enabledState;
        }
    }

    private void CreatePriceUI()
    {
        if (canvasObj != null) Destroy(canvasObj);

        canvasObj = new GameObject("PriceCanvas");
        canvasObj.transform.SetParent(transform, false);
        canvasObj.transform.localPosition = new Vector3(0f, 1.5f, 0f);

        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 10;

        RectTransform canvasRect = canvasObj.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(200f, 60f);
        canvasObj.transform.localScale = Vector3.one * 0.015f;

        GameObject textObj = new GameObject("PriceText");
        textObj.transform.SetParent(canvasObj.transform, false);

        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        priceUI = textObj.AddComponent<TextMeshProUGUI>();
        priceUI.text = $"{price}G";
        priceUI.fontSize = 36;
        priceUI.alignment = TextAlignmentOptions.Center;
        priceUI.color = UITheme.Gold;

        canvasObj.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger || isPurchased) return;

        GameObject playerObj = RoomController.ResolvePlayerObject(other);
        if (playerObj != null)
        {
            isPlayerInRange = true;
            playerTransform = playerObj.transform;

            if (canvasObj != null) canvasObj.SetActive(true);
            Debug.Log($"상점 물건 접근! 가격: {price}G (E키로 구매)");
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.isTrigger) return;

        GameObject playerObj = RoomController.ResolvePlayerObject(other);
        if (playerObj != null && playerObj.transform == playerTransform)
        {
            isPlayerInRange = false;
            playerTransform = null;

            if (canvasObj != null) canvasObj.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        // 3D 카메라 각도에 맞춰 가격 UI가 항상 정면을 보도록 회전
        if (canvasObj != null && canvasObj.activeSelf && Camera.main != null)
        {
            canvasObj.transform.rotation = Camera.main.transform.rotation;
        }
    }

    private void Update()
    {
        if (!isPlayerInRange || isPurchased || SettingUI.IsOpen) return;
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame) return;
        if (itemObject == null || playerTransform == null) return;

        HealthPotion potion = itemObject.GetComponentInChildren<HealthPotion>(true);
        if (potion != null)
        {
            PlayerHealth pHealth = playerTransform.GetComponentInChildren<PlayerHealth>();
            if (pHealth != null && pHealth.CurrentHealth >= pHealth.MaxHealth)
            {
                Debug.Log("체력이 이미 가득 차서 포션을 구매할 필요가 없습니다!");
                return;
            }
        }

        if (GoldManager.Inst != null && GoldManager.Inst.UseGold(price))
        {
            isPurchased = true;
            Debug.Log($"{price}G 결제 완료! 아이템 획득!");

            itemObject.transform.SetParent(null);
            itemObject.transform.position = playerTransform.position;
            SetItemCollidersEnabled(true);
            Physics.SyncTransforms();

            if (standTrigger != null)
                Destroy(standTrigger);

            if (canvasObj != null)
                Destroy(canvasObj);

            Destroy(this);
        }
        else
        {
            Debug.Log("골드가 부족해서 살 수 없습니다.");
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