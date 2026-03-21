using UnityEngine;

namespace Api
{
    [CreateAssetMenu(fileName = "ApiConfig", menuName = "Config/ApiConfig")]
    public class ApiConfig : ScriptableObject
    {
        public string backendBaseUrl;
    }
}
