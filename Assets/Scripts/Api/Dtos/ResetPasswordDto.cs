using System;

namespace Api.Dtos
{
    // newPassword is camelCase to match ASP.NET Core's default JSON serialization
    // of the C# property NewPassword on the backend ResetPasswordRequest DTO.
    [Serializable]
    public class ResetPasswordDto
    {
        public string token;
        public string newPassword;
    }
}
