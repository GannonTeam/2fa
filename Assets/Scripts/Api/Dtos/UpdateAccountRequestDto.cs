using System;

namespace Api.Dtos
{
    /// <summary>
    /// Request body for PUT /auth/account.
    /// Field names must match the camelCase JSON keys expected by the backend.
    /// Identity is established via the Bearer token in the Authorization header.
    /// </summary>
    [Serializable]
    public class UpdateAccountRequestDto
    {
        public string currentPassword = string.Empty;
        public string newEmail = string.Empty;
        public string newPassword = string.Empty;
    }
}
