using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.ApiResponse
{
    public class ApiResponse<T>
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("data")]
        public T Data { get; set; }

        public static ApiResponse<T> CreateSuccess(T data, string message = "Başarılı")
        {
            return new ApiResponse<T> { Success = true, Message = message, Data = data };
        }

        public static ApiResponse<T> CreateError(string message, T data = default(T))
        {
            return new ApiResponse<T> { Success = false, Message = message, Data = data };
        }
    }
}
