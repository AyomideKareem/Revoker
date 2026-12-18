using UnityEngine;
using UnityEngine.SceneManagement;

public class Finish : MonoBehaviour
{
    bool won;

void OnTriggerEnter(Collider other)
{
    if (!other.GetComponent<CharacterController>()) return;
    int next = SceneManager.GetActiveScene().buildIndex + 1;
    if (next < SceneManager.sceneCountInBuildSettings) SceneManager.LoadScene(next);
    else won = true;
}

    void OnGUI()
    {
        if (!won) return;
        var style = new GUIStyle(GUI.skin.label) { fontSize = 80, alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "You win!", style);
    }
}