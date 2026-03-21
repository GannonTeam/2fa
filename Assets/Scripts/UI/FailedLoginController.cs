using UI;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Controls the FailedLoginPanel (account lockout notice).
    /// Attach to the FailedLoginPanel GameObject. Wire backToLoginButton in the Inspector.
    /// </summary>
    public class FailedLoginController : MonoBehaviour
    {
        [SerializeField] private Button backToLoginButton;

        private void Start()
        {
            backToLoginButton.onClick.AddListener(() => UIManager.Instance.ShowLogin());
        }
    }
}
