using Api;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controls the LoginPanel.
    /// Attach to the LoginPanel GameObject. Wire all fields in the Inspector.
    /// </summary>
    public class LoginController : MonoBehaviour
    {
        [SerializeField] private TMP_InputField emailField;
        [SerializeField] private TMP_InputField passwordField;
        [SerializeField] private Button loginButton;
        [SerializeField] private TMP_Text errorLabel;
        [SerializeField] private GameObject spinner;
        [SerializeField] private Button forgotPasswordButton;

        private void Start()
        {
            if (errorLabel != null)
                errorLabel.gameObject.SetActive(false);

            if (spinner != null)
                spinner.SetActive(false);

            loginButton.onClick.AddListener(OnLogin);
            forgotPasswordButton.onClick.AddListener(() => UIManager.Instance.ShowForgotPassword());
        }

        private void OnLogin()
        {
            SetLoading(true);
            ClearError();

            string email = emailField.text.Trim();

            ApiClient.Instance.LoginAsync(
                email,
                passwordField.text,
                result =>
                {
                    SetLoading(false);

                    if (result.StatusCode == 429)
                    {
                        // Rate-limited — navigate to lockout panel.
                        UIManager.Instance.ShowFailedLogin();
                        return;
                    }

                    if (result.Success)
                    {
                        // Store email so TwoFactorController can pass it to VerifyTwoFactorAsync.
                        UIManager.LastLoggedInEmail = email;
                        UIManager.Instance.ShowTwoFactor();
                    }
                    else
                    {
                        ShowError(result.Message);
                    }
                });
        }

        private void SetLoading(bool loading)
        {
            loginButton.interactable = !loading;
            if (spinner != null)
                spinner.SetActive(loading);
        }

        private void ShowError(string message)
        {
            if (errorLabel != null)
            {
                errorLabel.text = message;
                errorLabel.gameObject.SetActive(true);
            }
        }

        private void ClearError()
        {
            if (errorLabel != null)
                errorLabel.gameObject.SetActive(false);
        }
    }
}
