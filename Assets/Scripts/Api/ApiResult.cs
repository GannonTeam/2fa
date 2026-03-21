using System;

namespace Api
{
    [Serializable]
    public class ApiResult
    {
        public bool Success;
        public string Message;
        public int StatusCode;
        public string Token { get; set; } = string.Empty;
    }
}
