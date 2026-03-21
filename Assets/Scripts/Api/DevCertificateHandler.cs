#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.Networking;

namespace Api
{
    /// <summary>
    /// Development-only certificate handler. Accepts any certificate, including
    /// self-signed dev certs. Do NOT use in production builds.
    /// </summary>
    public class DevCertificateHandler : CertificateHandler
    {
        protected override bool ValidateCertificate(byte[] certificateData)
        {
            return true;
        }
    }
}
#endif
