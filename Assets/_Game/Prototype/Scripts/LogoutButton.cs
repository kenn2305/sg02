using System.Collections;
using SaiGame.Services;
using UnityEngine;
using UnityEngine.SceneManagement;

// Plain "Log out" button in the bottom right corner. Shown only while logged in.
// Needs a second click to confirm, then clears the saved session and returns to the login screen.
public class LogoutButton : MonoBehaviour
{
    [SerializeField] string loginScene = "Login";
    [Tooltip("Seconds the confirm step stays up")]
    [SerializeField] float confirmTime = 3f;

    float confirmUntil;
    bool leaving;
    GUIStyle style;

    static SaiAuth Auth => SaiServer.Instance != null ? SaiServer.Instance.SaiAuth : null;

    void OnGUI()
    {
        var auth = Auth;
        if (auth == null || (!leaving && string.IsNullOrEmpty(auth.RefreshToken))) return;

        // keep the button readable on large screens
        float k = Mathf.Max(1f, Screen.height / 720f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
        if (style == null) style = new GUIStyle(GUI.skin.button) { fontSize = 14 };

        bool confirming = Time.unscaledTime < confirmUntil;
        var area = new Rect(Screen.width / k - 142f, Screen.height / k - 40f, 132f, 30f);
        GUI.enabled = !leaving;
        if (GUI.Button(area, leaving ? "Logging out..." : confirming ? "Click to confirm" : "Log out", style))
        {
            if (confirming) StartCoroutine(Leave(auth));
            else confirmUntil = Time.unscaledTime + confirmTime;
        }
        GUI.enabled = true;
        GUI.matrix = old;
    }

    IEnumerator Leave(SaiAuth auth)
    {
        leaving = true;
        auth.Logout();

        // the tokens are cleared whether or not the server answers
        float giveUp = Time.unscaledTime + 10f;
        while (!string.IsNullOrEmpty(auth.RefreshToken) && Time.unscaledTime < giveUp) yield return null;

        SceneManager.LoadScene(loginScene);
    }
}
