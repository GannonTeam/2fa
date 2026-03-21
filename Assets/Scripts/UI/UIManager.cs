using UnityEngine;

namespace UI
{
    /// <summary>
    /// Singleton that owns all panel references and handles navigation between them.
    /// Attach to an empty GameObject named "UIManager" in AuthScene.
    /// Wire all panel references in the Inspector.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        // The email entered during login is stored here so TwoFactorController
        // can pass it to VerifyTwoFactorAsync without a second user input.
        public static string LastLoggedInEmail { get; set; } = string.Empty;

        [SerializeField] private GameObject signUpPanel;
        [SerializeField] private GameObject loginPanel;
        [SerializeField] private GameObject twoFactorPanel;
        [SerializeField] private GameObject forgotPasswordPanel;
        [SerializeField] private GameObject failedLoginPanel;
        [SerializeField] private GameObject accountPanel;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            // Default starting panel is Login.
            ShowLogin();
        }

        public void ShowSignUp()         => ActivatePanel(signUpPanel);
        public void ShowLogin()          => ActivatePanel(loginPanel);
        public void ShowTwoFactor()      => ActivatePanel(twoFactorPanel);
        public void ShowForgotPassword() => ActivatePanel(forgotPasswordPanel);
        public void ShowFailedLogin()    => ActivatePanel(failedLoginPanel);
        public void ShowAccount()        => ActivatePanel(accountPanel);

        private void ActivatePanel(GameObject target)
        {
            signUpPanel.SetActive(false);
            loginPanel.SetActive(false);
            twoFactorPanel.SetActive(false);
            forgotPasswordPanel.SetActive(false);
            failedLoginPanel.SetActive(false);
            accountPanel.SetActive(false);

            if (target != null)
                target.SetActive(true);
        }
    }
}
