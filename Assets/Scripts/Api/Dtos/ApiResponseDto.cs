using System;

namespace Api.Dtos
{
    // Field names must be lowercase to match ASP.NET Core's camelCase JSON output
    // and to work correctly with Unity's JsonUtility deserialization.
    [Serializable]
    public class ApiResponseDto
    {
        public string message;
        public string error;
    }
}
