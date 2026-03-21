using System;

namespace Api.Dtos
{
    /// <summary>
    /// Request body for DELETE /auth/account.
    /// Field names must match the camelCase JSON keys expected by the backend.
    /// Identity is established via the Bearer token in the Authorization header.
    /// </summary>
    [Serializable]
    public class DeleteAccountRequestDto
    {
        public string currentPassword = string.Empty;
    }
}
