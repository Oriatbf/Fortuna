using UnityEngine;

public class HealthPotion : MonoBehaviour
{
    [Header("포션 설정")]
    public int healAmount = 2; 

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
           
            PlayerHealth playerHealth = collision.GetComponent<PlayerHealth>();
            
            if (playerHealth != null)
            {
                
                if (playerHealth.CurrentHealth < playerHealth.MaxHealth)
                {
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
}