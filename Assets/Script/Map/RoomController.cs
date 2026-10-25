using UnityEngine;

public class RoomController : MonoBehaviour
{
    [Header("Doors (옆방이 있으면 켜짐)")]
    public GameObject topDoor;
    public GameObject bottomDoor;
    public GameObject leftDoor;
    public GameObject rightDoor;

    [Header("Walls (옆방이 없으면 켜지는 벽)")]
    public GameObject topWall;
    public GameObject bottomWall;
    public GameObject leftWall;
    public GameObject rightWall;

    public void SetupDoors(bool hasTop, bool hasBottom, bool hasLeft, bool hasRight)
    {
        if (topDoor != null) topDoor.SetActive(hasTop);
        if (topWall != null) topWall.SetActive(!hasTop);

        if (bottomDoor != null) bottomDoor.SetActive(hasBottom);
        if (bottomWall != null) bottomWall.SetActive(!hasBottom);

        if (leftDoor != null) leftDoor.SetActive(hasLeft);
        if (leftWall != null) leftWall.SetActive(!hasLeft);

        if (rightDoor != null) rightDoor.SetActive(hasRight);
        if (rightWall != null) rightWall.SetActive(!hasRight);
    }
}