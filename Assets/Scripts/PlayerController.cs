using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    public float speed = 6f, jumpHeight = 2f, gravity = -20f;
    CharacterController body;
    Vector3 start;
    float fall;

    void Start()
    {
        body = GetComponent<CharacterController>();
        start = transform.position;
    }

    void Update()
    {
        var k = Keyboard.current;
        if (k == null) return;

        float x = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
        float z = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
        Vector3 move = new Vector3(x, 0, z).normalized * speed;

        if (body.isGrounded)
        {
            fall = -2f;
            if (k.spaceKey.wasPressedThisFrame)
                fall = Mathf.Sqrt(-2f * gravity * jumpHeight);
        }
        fall += gravity * Time.deltaTime;
        move.y = fall;
        body.Move(move * Time.deltaTime);

        if (transform.position.y < -10f)
        {
            body.enabled = false;
            transform.position = start;
            body.enabled = true;
            fall = 0f;
        }
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        cam.transform.position = transform.position + new Vector3(0, 4, -8);
        cam.transform.LookAt(transform.position);
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 64 };
        style.normal.textColor = Color.black;
        GUI.Label(new Rect(20, 20, 300, 50), "Coins: " + Coin.count + " / 5", style);
    }
}