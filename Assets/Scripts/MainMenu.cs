using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    void OnGUI()
    {
        var title = new GUIStyle(GUI.skin.label) { fontSize = 70, alignment = TextAnchor.MiddleCenter };
        var button = new GUIStyle(GUI.skin.button) { fontSize = 40 };
        float x = Screen.width / 2f, y = Screen.height / 2f;

        GUI.Label(new Rect(0, y - 200, Screen.width, 100), "Cube Jumper", title);
        if (GUI.Button(new Rect(x - 150, y - 40, 300, 80), "Play", button))
            SceneManager.LoadScene("Level1");
        if (GUI.Button(new Rect(x - 150, y + 60, 300, 80), "Quit", button))
            Application.Quit();
    }
}