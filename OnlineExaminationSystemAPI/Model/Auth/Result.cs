//namespace OnlineExaminationSystem.Server.Model.Auth
//{
//    public class Result
//    {
//    }
//}

namespace OnlineExaminationSystem.Server.Model.Auth;

// Standard response wrapper so every API response has a consistent shape,
// whether it succeeded or failed - the frontend can rely on this envelope always.
public class Result<T>
{
    public bool Success { get; init; }
    public T? Data { get; init; }
    public string? ErrorMessage { get; init; }

    public static Result<T> Ok(T data) => new() { Success = true, Data = data };

    public static Result<T> Fail(string errorMessage) =>
        new() { Success = false, ErrorMessage = errorMessage };
}