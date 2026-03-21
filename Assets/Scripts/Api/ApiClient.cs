using System;
using System.Collections;
using System.Text;
using Api.Dtos;
using UnityEngine;
using UnityEngine.Networking;

namespace Api
{
    /// <summary>
    /// Singleton MonoBehaviour that wraps UnityWebRequest for all backend API calls.
    /// All HTTP calls are coroutine-based so they never block the Unity main thread.
    /// </summary>
    public class ApiClient : MonoBehaviour
    {
        // Environment-specific configuration:
        // Create one ApiConfig asset per environment via Assets > Create > Config > ApiConfig.
        // Naming convention: ApiConfig-Dev.asset, ApiConfig-Staging.asset, ApiConfig-Prod.asset.
        // In the scene (AuthScene.unity), drag the desired asset onto this field before building.
        // The default committed asset (Resources/ApiConfig.asset) points to http://localhost:5000.
        // Do NOT commit staging or production assets containing real hostnames to version control
        // unless those hostnames are already publicly known.
        [SerializeField] private ApiConfig apiConfig;

        public static ApiClient Instance { get; private set; }

        private static string _authToken = string.Empty;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (apiConfig == null)
                Debug.LogError("[ApiClient] ApiConfig asset is not assigned. Drag the ApiConfig asset onto the ApiClient component in the Inspector.");
        }

        /// <summary>
        /// Stores the JWT session token returned by /auth/verify-2fa.
        /// All subsequent requests that require authentication will send this
        /// token as a Bearer header automatically.
        /// </summary>
        public static void SetAuthToken(string token) => _authToken = token;

        // ── Public API ────────────────────────────────────────────────────────

        public void SignUpAsync(string email, string password, Action<ApiResult> callback)
        {
            var dto = new SignupRequestDto { email = email, password = password };
            StartCoroutine(PostCoroutine(apiConfig.backendBaseUrl + "/auth/signup", JsonUtility.ToJson(dto), callback));
        }

        public void LoginAsync(string email, string password, Action<ApiResult> callback)
        {
            var dto = new LoginRequestDto { email = email, password = password };
            StartCoroutine(PostCoroutine(apiConfig.backendBaseUrl + "/auth/login", JsonUtility.ToJson(dto), callback));
        }

        public void VerifyTwoFactorAsync(string email, string code, Action<ApiResult> callback)
        {
            var dto = new VerifyRequestDto { email = email, code = code };
            StartCoroutine(PostCoroutine(apiConfig.backendBaseUrl + "/auth/verify-2fa", JsonUtility.ToJson(dto), callback));
        }

        public void ForgotPasswordAsync(string email, Action<ApiResult> callback)
        {
            var dto = new ForgotPasswordDto { email = email };
            StartCoroutine(PostCoroutine(apiConfig.backendBaseUrl + "/auth/forgot-password", JsonUtility.ToJson(dto), callback));
        }

        public void ResetPasswordAsync(string token, string newPassword, Action<ApiResult> callback)
        {
            var dto = new ResetPasswordDto { token = token, newPassword = newPassword };
            StartCoroutine(PostCoroutine(apiConfig.backendBaseUrl + "/auth/reset-password", JsonUtility.ToJson(dto), callback));
        }

        /// <summary>
        /// Updates the caller's email and/or password. At least one of newEmail or
        /// newPassword must be non-empty. Pass an empty string for fields that should
        /// not change. Identity is established via the stored Bearer token.
        /// </summary>
        public void UpdateAccountAsync(string currentPassword,
            string newEmail, string newPassword, Action<ApiResult> callback)
        {
            var dto = new UpdateAccountRequestDto
            {
                currentPassword = currentPassword,
                newEmail        = newEmail,
                newPassword     = newPassword
            };
            StartCoroutine(SendCoroutine(apiConfig.backendBaseUrl + "/auth/account", "PUT",
                JsonUtility.ToJson(dto), callback));
        }

        /// <summary>
        /// Permanently deletes the caller's account after re-authenticating with
        /// currentPassword. Cascade delete removes all child rows automatically.
        /// Identity is established via the stored Bearer token.
        /// </summary>
        public void DeleteAccountAsync(string currentPassword,
            Action<ApiResult> callback)
        {
            var dto = new DeleteAccountRequestDto
            {
                currentPassword = currentPassword
            };
            StartCoroutine(SendCoroutine(apiConfig.backendBaseUrl + "/auth/account", "DELETE",
                JsonUtility.ToJson(dto), callback));
        }

        // TODO: GH-26 Unity passkey bridge — see handoff.md Option A
        // (Browser Bridge: open system browser to /auth/passkey/webview, intercept
        //  digitaltwins://passkey-complete deep link via Application.deepLinkActivated)

        // ── Shared POST coroutine (kept for backwards compatibility) ──────────

        private IEnumerator PostCoroutine(string url, string json, Action<ApiResult> callback)
            => SendCoroutine(url, "POST", json, callback);

        // ── Verb-parameterised request coroutine ──────────────────────────────

        /// <summary>
        /// Sends an HTTP request with a JSON body using the specified HTTP method.
        /// Supports POST, PUT, DELETE (and any other verb that allows a body).
        /// Injects a Bearer token header automatically when one has been stored via SetAuthToken.
        /// </summary>
        private IEnumerator SendCoroutine(string url, string method, string json,
            Action<ApiResult> callback)
        {
            using var req = new UnityWebRequest(url, method);
            req.uploadHandler   = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            if (!string.IsNullOrEmpty(_authToken))
                req.SetRequestHeader("Authorization", "Bearer " + _authToken);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            req.certificateHandler = new DevCertificateHandler();
#endif

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.ConnectionError ||
                req.result == UnityWebRequest.Result.DataProcessingError)
            {
                callback(new ApiResult
                {
                    Success    = false,
                    Message    = "Network error. Please check your connection.",
                    StatusCode = 0
                });
                yield break;
            }

            // Always attempt to parse the body — even on ProtocolError (non-2xx),
            // the body contains the "error" field we need to surface to the UI.
            var dto = JsonUtility.FromJson<ApiResponseDto>(req.downloadHandler.text);
            bool ok = req.responseCode >= 200 && req.responseCode < 300;

            // Attempt to extract a JWT token from the response body.
            // For endpoints that do not return a token field this will be
            // null or empty, which is harmless.
            var verifyDto = JsonUtility.FromJson<VerifyResponseDto>(req.downloadHandler.text);
            string authToken = verifyDto?.token ?? string.Empty;

            callback(new ApiResult
            {
                Success    = ok,
                Message    = ok ? (dto?.message ?? string.Empty) : (dto?.error ?? string.Empty),
                StatusCode = (int)req.responseCode,
                Token      = authToken
            });
        }
    }
}
