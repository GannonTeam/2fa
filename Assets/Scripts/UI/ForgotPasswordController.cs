using Api;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controls the ForgotPasswordPanel.
    /// Operates in two steps:
    ///   Step 1 — Enter email and request a reset token.
    ///   Step 2 — Enter the received token and a new password.
    /// Attach to the ForgotPasswordPanel GameObject. Wire all fields in the Inspector.
    /// </summary>
    public class ForgotPasswordController : MonoBehaviour
    {
        // Step 1
        [SerializeField] private TMP_InputField emailField;
        [SerializeField] private Button sendTokenButton;
        [SerializeField] private GameObject step1Container;

        // Step 2
        [SerializeField] private TMP_InputField tokenField;
        [SerializeField] private TMP_InputField newPasswordField;
        [SerializeField] private Button resetPasswordButton;
        [SerializeField] private GameObject step2Container;

        // Shared
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private GameObject spinner;

        private void Start()
        {
            if (statusLabel != null)
                statusLabel.gameObject.SetActive(false);

            if (spinner != null)
                spinner.SetActive(false);

            // Start at step 1.
            ShowStep(1);

            sendTokenButton.onClick.AddListener(OnSendToken);
            resetPasswordButton.onClick.AddListener(OnResetPassword);
        }

        private void OnSendToken()
        {
            SetLoading(true);
            ClearStatus();

            ApiClient.Instance.ForgotPasswordAsync(
                emailField.text.Trim(),
                result =>
                {
                    SetLoading(false);

                    // The server always returns 200 for forgot-password regardless of
                    // whether the email exists — show the message and move to step 2.
                    ShowStatus(result.Message);
                    ShowStep(2);
                });
        }

        private void OnResetPassword()
        {
            SetLoading(true);
            ClearStatus();

            ApiClient.Instance.ResetPasswordAsync(
                tokenField.text.Trim(),
                newPasswordField.text,
                result =>
                {
                    SetLoading(false);

                    if (result.Success)
                    {
                        ShowStatus(result.Message);
                        UIManager.Instance.ShowLogin();
                    }
                    else
                    {
                        ShowStatus(result.Message);
                    }
                });
        }

        private void ShowStep(int step)
        {
            step1Container.SetActive(step == 1);
            step2Container.SetActive(step == 2);
        }

        private void SetLoading(bool loading)
        {
            sendTokenButton.interactable    = !loading;
            resetPasswordButton.interactable = !loading;
            if (spinner != null)
                spinner.SetActive(loading);
        }

        private void ShowStatus(string message)
        {
            if (statusLabel != null)
            {
                statusLabel.text = message;
                statusLabel.gameObject.SetActive(true);
            }
        }

        private void ClearStatus()
        {
            if (statusLabel != null)
                statusLabel.gameObject.SetActive(false);
        }
    }
}
