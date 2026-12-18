using UnityEngine;

public class Hazard : MonoBehaviour
{
    Vector3 start;

    void Start() => start = transform.position;

    void Update()
    {
        transform.position = start + Vector3.right * Mathf.Sin(Time.time * 2f) * 2f;
        GetComponent<Renderer>().material.color = Color.black;
    }

    void OnTriggerEnter(Collider other)
    {
        var body = other.GetComponent<CharacterController>();
        if (body == null) return;
        body.enabled = false;
        body.transform.position = new Vector3(0, 2, 0);
        body.enabled = true;
    }
}