using UnityEngine;

public class Coin : MonoBehaviour
{
    public static int count;

    void Update() => transform.Rotate(0, 120 * Time.deltaTime, 0, Space.World);

    void OnTriggerEnter(Collider other)
    {
        if (!other.GetComponent<CharacterController>()) return;
        count++;
        Debug.Log("Coins: " + count);
        Destroy(gameObject);
    }
}