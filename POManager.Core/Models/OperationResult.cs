namespace POManager.Core.Models;

public record OperationResult(bool IsSuccess, string Message)
{
    public static OperationResult Success(string message = "Success") => new(true, message);

    public static OperationResult Failure(string message) => new(false, message);
}

public record OperationResult<T>(bool IsSuccess, T? Value, string Message)
{
    public static OperationResult<T> Success(T value, string message = "Success") => new(true, value, message);

    public static OperationResult<T> Failure(string message) => new(false, default, message);
}
