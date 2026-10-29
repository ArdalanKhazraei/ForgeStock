namespace ForgeStock.Application.Common;

public enum UseCaseStatus
{
    Success,
    NotFound,
    Conflict,
    Invalid
}

public sealed record UseCaseResult<T>(
    UseCaseStatus Status,
    T? Value = default,
    string? Error = null)
{
    public bool IsSuccess => Status == UseCaseStatus.Success;

    public static UseCaseResult<T> Success(T value) =>
        new(UseCaseStatus.Success, value);

    public static UseCaseResult<T> NotFound(string error) =>
        new(UseCaseStatus.NotFound, Error: error);

    public static UseCaseResult<T> Conflict(string error) =>
        new(UseCaseStatus.Conflict, Error: error);

    public static UseCaseResult<T> Invalid(string error) =>
        new(UseCaseStatus.Invalid, Error: error);
}
