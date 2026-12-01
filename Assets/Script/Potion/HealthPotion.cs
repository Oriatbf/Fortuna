using UnityEngine;

public class HealthPotion : MonoBehaviour
{
    [Header("포션 설정")]
    public int healAmount = 2;

    private bool isConsumed = false;

    private void Awake()
    {
        // 프리팹에 3D Collider가 없을 경우 임시 감지용 SphereCollider 자동 생성
        Collider col = GetComponentInChildren<Collider>(true);
        if (col == null)
        {
            SphereCollider sphere = gameObject.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.6f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryHeal(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryHeal(other);
    }

    private void TryHeal(Collider other)
    {
        if (isConsumed || other == null) return;

        GameObject playerObj = RoomController.ResolvePlayerObject(other);
        if (playerObj == null) return;

        PlayerHealth playerHealth = playerObj.GetComponentInChildren<PlayerHealth>();
        if (playerHealth == null)
            playerHealth = playerObj.GetComponentInParent<PlayerHealth>();

        if (playerHealth != null)
        {
            if (playerHealth.CurrentHealth < playerHealth.MaxHealth)
            {
                isConsumed = true;
                playerHealth.IncreaseHealth(healAmount);
                Destroy(gameObject);
            }
            else
            {
                Debug.Log("체력이 이미 가득 차서 포션을 먹을 수 없습니다!");
            }
        }
    }
}