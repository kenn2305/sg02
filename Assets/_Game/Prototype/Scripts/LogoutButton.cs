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

    static SaiAuth Auth => SaiServer.Instance != null ? SaiServer.Instance.SaiAuth : null;

    void OnGUI()
    {
        var auth = Auth;
        if (auth == null || (!leaving && string.IsNullOrEmpty(auth.RefreshToken))) return;

        float k = Mathf.Max(1f, Screen.height / 720f);
        bool confirming = Time.unscaledTime < confirmUntil;
        float width = (confirming ? 210f : 132f) * k;
        var area = new Rect(Screen.width - width - 10f * k, Screen.height - 40f * k, width, 30f * k);
        string label = leaving ? "LOGGING OUT..." : confirming ? "CLICK TO CONFIRM" : "LOG OUT";
        if (ToyFont.Button(area, label, confirming ? new Color(1f, 0.45f, 0.35f) : Color.white) && !leaving)
        {
            if (confirming) StartCoroutine(Leave(auth));
            else confirmUntil = Time.unscaledTime + confirmTime;
        }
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
