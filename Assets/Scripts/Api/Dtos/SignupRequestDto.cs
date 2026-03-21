using System;

namespace Api.Dtos
{
    [Serializable]
    public class SignupRequestDto
    {
        public string email;
        public string password;
    }
}
