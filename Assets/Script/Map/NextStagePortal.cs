using UnityEngine;

public class NextStagePortal : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            MapGenerator mapGen = FindAnyObjectByType<MapGenerator>();
            if (mapGen != null)
            {
                mapGen.GoToNextStage();
            }
        }
    }
}