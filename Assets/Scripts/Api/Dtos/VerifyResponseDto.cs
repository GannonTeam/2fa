using System;

namespace Api.Dtos
{
    /// <summary>
    /// Response body for POST /auth/verify-2fa.
    /// Contains the JWT session token issued on successful 2FA verification.
    /// </summary>
    [Serializable]
    public class VerifyResponseDto
    {
        public string token = string.Empty;
    }
}
