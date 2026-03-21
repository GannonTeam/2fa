using Api;
using TMPro;
using UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controls the SignUpPanel.
    /// Attach to the SignUpPanel GameObject. Wire all fields in the Inspector.
    /// </summary>
    public class SignUpController : MonoBehaviour
    {
        [SerializeField] private TMP_InputField emailField;
        [SerializeField] private TMP_InputField passwordField;
        [SerializeField] private Button submitButton;
        [SerializeField] private TMP_Text errorLabel;
        [SerializeField] private GameObject spinner;
        [SerializeField] private Button loginLinkButton;

        private void Start()
        {
            if (errorLabel != null)
                errorLabel.gameObject.SetActive(false);

            if (spinner != null)
                spinner.SetActive(false);

            submitButton.onClick.AddListener(OnSubmit);
            loginLinkButton.onClick.AddListener(() => UIManager.Instance.ShowLogin());
        }

        private void OnSubmit()
        {
            SetLoading(true);
            ClearError();

            ApiClient.Instance.SignUpAsync(
                emailField.text.Trim(),
                passwordField.text,
                result =>
                {
                    SetLoading(false);
                    if (result.Success)
                    {
                        UIManager.Instance.ShowLogin();
                    }
                    else
                    {
                        ShowError(result.Message);
                    }
                });
        }

        private void SetLoading(bool loading)
        {
            submitButton.interactable = !loading;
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
