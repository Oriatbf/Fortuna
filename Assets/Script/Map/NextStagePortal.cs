using UnityEngine;

public class NextStagePortal : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;

        GameObject playerObj = RoomController.ResolvePlayerObject(other);
        if (playerObj != null)
        {
            MapGenerator mapGen = FindAnyObjectByType<MapGenerator>();
            if (mapGen != null)
            {
                mapGen.GoToNextStage();
            }
        }
    }
}