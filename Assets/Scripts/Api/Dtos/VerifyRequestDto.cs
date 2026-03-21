using System;

namespace Api.Dtos
{
    [Serializable]
    public class VerifyRequestDto
    {
        public string email;
        public string code;
    }
}
