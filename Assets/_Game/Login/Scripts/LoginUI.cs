using SaiGame.Services;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class LoginUI : MonoBehaviour
{
    [SerializeField] private string gameScene = "Prototype";

    private VisualElement loginPanel, registerPanel;
    private TextField loginUsername, loginPassword, regEmail, regUsername, regPassword;
    private Button loginButton, registerButton, googleButton;
    private Label message;

    private SaiAuth Auth => SaiServer.Instance.SaiAuth;

    private void Awake()
    {
        //Disable Auto login
        SaiServer.Instance.SaiAuth.SetAutoLogin(false);
    }

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        loginPanel = root.Q("login-panel");
        registerPanel = root.Q("register-panel");
        loginUsername = root.Q<TextField>("login-username");
        loginPassword = root.Q<TextField>("login-password");
        regEmail = root.Q<TextField>("reg-email");
        regUsername = root.Q<TextField>("reg-username");
        regPassword = root.Q<TextField>("reg-password");
        loginButton = root.Q<Button>("login-button");
        registerButton = root.Q<Button>("register-button");
        googleButton = root.Q<Button>("google-button");
        message = root.Q<Label>("message");

        loginButton.clicked += OnLoginClicked;
        registerButton.clicked += OnRegisterClicked;
        googleButton.clicked += OnGoogleClicked;
        root.Q<Button>("go-register").clicked += () => ShowRegister(true);
        root.Q<Button>("go-login").clicked += () => ShowRegister(false);
    }

    //Resume the saved session: log in once, skip the form next time
    private System.Collections.IEnumerator Start()
    {
        yield return null; // let SaiAuth load the saved tokens first

        if (string.IsNullOrEmpty(Auth.RefreshToken) || !Auth.HasValidRefreshToken) yield break;

        SetBusy("Đang đăng nhập lại...");
        Auth.RefreshAuthToken(
            _ => Auth.GetMyProfile(user => OnLogginIn(), ResumeFailed),
            ResumeFailed);
    }

    private void ResumeFailed(string error)
    {
        ShowError(error);
        message.text = "Không khôi phục được phiên, vui lòng đăng nhập lại.";
    }

    private void ShowRegister(bool show)
    {
        registerPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        loginPanel.style.display = show ? DisplayStyle.None : DisplayStyle.Flex;
        message.text = "";
    }


    //Login
    private void OnLoginClicked()
    {
        string user = loginUsername.value.Trim();
        string pass = loginPassword.value;

        if (user == "" || pass == "")
        {
            message.text = "Please enter your username and password";
            return;
        }

        SetBusy("Logging in...");
        Auth.Login(user, pass, response => OnLogginIn(), ShowError);
    }

    //Register
    private void OnRegisterClicked()
    {
        string email = regEmail.value.Trim();
        string user = regUsername.value.Trim();
        string pass = regPassword.value;

        if (email == "" || user == "" || pass == "")
        {
            message.text = "Please enter all required fields";
            return;
        }
        SetBusy("Register");
        Auth.Register(email, user, pass, registered => Auth.Login(user, pass, response => OnLogginIn(), ShowError), ShowError);
    }

    //Google
    private void OnGoogleClicked()
    {
        SetBusy("Please complete signing in in the newly opened browser...");
        SaiServer.Instance.GoogleBackendLogin.StartLogin(response => OnLogginIn(), ShowError);
    }

    //After loggin

    private void OnLogginIn()
    {
        message.text = "Loading";
        GamerProgress progress = SaiServer.Instance.GamerProgress;

        progress.GetProgress(data => EnterGame(), getError => progress.CreateProgress(created => EnterGame(), ShowError));
    }

    private void SetBusy(string text)
    {
        message.text = text;
        loginButton.SetEnabled(false);
        registerButton.SetEnabled(false);
        googleButton.SetEnabled(false);
    }

    private void ShowError(string error)
    {
        loginButton.SetEnabled(true);
        registerButton.SetEnabled(true);
        googleButton.SetEnabled(true);

        if (error.Contains("Response Code: 401")) message.text = "Sai tài khoản hoặc mật khẩu.";
        else if (error.Contains("Response Code: 409")) message.text = "Email hoặc tài khoản đã tồn tại.";
        else if (error.Contains("Response Code: 0")) message.text = "Không kết nối được máy chủ.";
        else message.text = "Có lỗi xảy ra, vui lòng thử lại.";

        Debug.LogWarning("[LoginUI] " + error);  // log lỗi gốc để dev xem
    }

    private void EnterGame()
    {
        SceneManager.LoadScene(gameScene);
    }
}