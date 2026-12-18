using UnityEngine;

public class Colors : MonoBehaviour
{
    void Start()
    {
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            var o = r.gameObject;
            if (o.GetComponent<Coin>()) r.material.color = Color.yellow;
            else if (o.GetComponent<Finish>()) r.material.color = Color.green;
            else if (o.GetComponent<MovingPlatform>()) r.material.color = new Color(1f, 0.5f, 0f);
            else if (o.name == "Player") r.material.color = Color.red;
            else r.material.color = new Color(0.3f, 0.5f, 0.9f);
        }
    }
}