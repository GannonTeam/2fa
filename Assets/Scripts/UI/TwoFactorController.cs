using Api;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controls the TwoFactorPanel.
    /// Attach to the TwoFactorPanel GameObject. Wire all fields in the Inspector.
    /// </summary>
    public class TwoFactorController : MonoBehaviour
    {
        [SerializeField] private TMP_InputField codeField;   // character limit 6, keyboard type Number Pad
        [SerializeField] private Button verifyButton;
        [SerializeField] private TMP_Text errorLabel;
        [SerializeField] private GameObject spinner;
        [SerializeField] private Button backToLoginButton;
        [SerializeField] private Button manageAccountButton;

        private void Start()
        {
            if (errorLabel != null)
                errorLabel.gameObject.SetActive(false);

            if (spinner != null)
                spinner.SetActive(false);

            verifyButton.onClick.AddListener(OnVerify);
            backToLoginButton.onClick.AddListener(() => UIManager.Instance.ShowLogin());

            if (manageAccountButton != null)
                manageAccountButton.onClick.AddListener(() => UIManager.Instance.ShowAccount());
        }

        private void OnVerify()
        {
            SetLoading(true);
            ClearError();

            ApiClient.Instance.VerifyTwoFactorAsync(
                UIManager.LastLoggedInEmail,
                codeField.text.Trim(),
                result =>
                {
                    SetLoading(false);

                    if (result.Success)
                    {
                        // Store the JWT session token for all subsequent authenticated calls.
                        ApiClient.SetAuthToken(result.Token);

                        // Placeholder: authentication complete.
                        // Replace with navigation to the main application scene.
                        Debug.Log("Authentication successful. Navigate to main scene here.");
                    }
                    else
                    {
                        ShowError(result.Message);
                    }
                });
        }

        private void SetLoading(bool loading)
        {
            verifyButton.interactable = !loading;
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
