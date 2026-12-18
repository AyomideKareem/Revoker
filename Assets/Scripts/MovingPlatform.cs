using UnityEngine;

public class MovingPlatform : MonoBehaviour
{
    public float distance = 3f, speed = 1.5f;
    Vector3 start;

    void Start() => start = transform.position;

    void Update()
    {
        Vector3 next = start + Vector3.right * Mathf.Sin(Time.time * speed) * distance;
        Vector3 step = next - transform.position;

        var player = FindAnyObjectByType<CharacterController>();
        bool riding = player != null
            && Physics.Raycast(player.transform.position, Vector3.down, out var hit, 1.3f)
            && hit.transform == transform;

        transform.position = next;
        if (riding) player.Move(step + Vector3.down * 0.02f);
    }
}