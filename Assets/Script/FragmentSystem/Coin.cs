using System;
using UnityEngine;

public class Coin : MonoBehaviour
{
    private int value;

    public void Init(int value)
    {
        this.value = value;
    }

    private void OnTriggerEnter(Collider other)
    {
        if(other.transform.TryGetComponent(out PlayerHealth playerHealth))
            Destroy(gameObject);
    }
}
