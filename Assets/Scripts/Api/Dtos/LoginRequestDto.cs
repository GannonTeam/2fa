using System;

namespace Api.Dtos
{
    [Serializable]
    public class LoginRequestDto
    {
        public string email;
        public string password;
    }
}
