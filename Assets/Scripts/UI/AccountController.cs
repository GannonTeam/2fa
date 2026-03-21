using Api;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controller for the AccountPanel — handles email/password updates and
    /// account deletion with a confirmation prompt.
    ///
    /// Attach to the AccountPanel GameObject in AuthScene.
    /// Wire all [SerializeField] references in the Inspector.
    /// </summary>
    public class AccountController : MonoBehaviour
    {
        // ── Main form ─────────────────────────────────────────────────────────

        [SerializeField] private TMP_InputField currentPasswordField;
        [SerializeField] private TMP_InputField newEmailField;
        [SerializeField] private TMP_InputField newPasswordField;
        [SerializeField] private Button updateButton;
        [SerializeField] private Button deleteButton;
        [SerializeField] private TMP_Text statusLabel;

        // ── Confirmation prompt (initially hidden) ────────────────────────────

        [SerializeField] private GameObject confirmationGroup;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button cancelButton;

        // ─────────────────────────────────────────────────────────────────────

        private void Awake()
        {
            updateButton.onClick.AddListener(OnUpdate);
            deleteButton.onClick.AddListener(OnDeleteClicked);
            confirmButton.onClick.AddListener(OnConfirmDelete);
            cancelButton.onClick.AddListener(OnCancelDelete);

            // The confirmation group starts hidden.
            confirmationGroup.SetActive(false);
        }

        private void OnEnable()
        {
            // Reset state when the panel becomes visible.
            ClearStatus();
            currentPasswordField.text = string.Empty;
            newEmailField.text        = string.Empty;
            newPasswordField.text     = string.Empty;
            SetMainFormVisible(true);
            confirmationGroup.SetActive(false);
        }

        // ── Update Account ────────────────────────────────────────────────────

        private void OnUpdate()
        {
            string newEmail    = newEmailField.text.Trim();
            string newPassword = newPasswordField.text;

            if (string.IsNullOrWhiteSpace(newEmail) && string.IsNullOrWhiteSpace(newPassword))
            {
                SetStatus("Please enter a new email, a new password, or both.", isError: true);
                return;
            }

            SetStatus("Updating...", isError: false);
            SetMainFormInteractable(false);

            ApiClient.Instance.UpdateAccountAsync(
                currentPassword: currentPasswordField.text,
                newEmail:        newEmail,
                newPassword:     newPassword,
                callback: result =>
                {
                    SetMainFormInteractable(true);
                    SetStatus(result.Message, isError: !result.Success);

                    if (result.Success && !string.IsNullOrWhiteSpace(newEmail))
                    {
                        // Keep LastLoggedInEmail in sync so it reflects the current
                        // email in UI display contexts.
                        UIManager.LastLoggedInEmail = newEmail;
                    }
                });
        }

        // ── Delete Account ────────────────────────────────────────────────────

        private void OnDeleteClicked()
        {
            // Show the confirmation prompt; hide the main form controls.
            SetMainFormVisible(false);
            confirmationGroup.SetActive(true);
            SetStatus("Are you sure? This cannot be undone.", isError: true);
        }

        private void OnConfirmDelete()
        {
            SetStatus("Deleting account...", isError: false);
            confirmButton.interactable = false;
            cancelButton.interactable  = false;

            ApiClient.Instance.DeleteAccountAsync(
                currentPassword: currentPasswordField.text,
                callback: result =>
                {
                    if (result.Success)
                    {
                        UIManager.LastLoggedInEmail = string.Empty;
                        UIManager.Instance.ShowLogin();
                    }
                    else
                    {
                        confirmButton.interactable = true;
                        cancelButton.interactable  = true;
                        SetMainFormVisible(true);
                        confirmationGroup.SetActive(false);
                        SetStatus(result.Message, isError: true);
                    }
                });
        }

        private void OnCancelDelete()
        {
            confirmationGroup.SetActive(false);
            SetMainFormVisible(true);
            ClearStatus();
        }

        // ── Helpers ───────────────────────────────────────────────────────────

        private void SetStatus(string message, bool isError)
        {
            statusLabel.text  = message;
            statusLabel.color = isError ? UnityEngine.Color.red : UnityEngine.Color.green;
        }

        private void ClearStatus()
        {
            statusLabel.text = string.Empty;
        }

        private void SetMainFormInteractable(bool interactable)
        {
            currentPasswordField.interactable = interactable;
            newEmailField.interactable         = interactable;
            newPasswordField.interactable      = interactable;
            updateButton.interactable          = interactable;
            deleteButton.interactable          = interactable;
        }

        private void SetMainFormVisible(bool visible)
        {
            currentPasswordField.gameObject.SetActive(visible);
            newEmailField.gameObject.SetActive(visible);
            newPasswordField.gameObject.SetActive(visible);
            updateButton.gameObject.SetActive(visible);
            deleteButton.gameObject.SetActive(visible);
        }
    }
}
