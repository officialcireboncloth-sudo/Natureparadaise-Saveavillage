namespace NatureParadise.Api.Infrastructure;

/// <summary>
/// Errors use RFC 7807 problem details plus a stable machine-readable <c>code</c>, so the game and
/// web client branch on the code and show <c>detail</c> (Indonesian) to the player.
/// </summary>
public static class ApiErrors
{
    public static IResult Problem(int status, string code, string message, IDictionary<string, object?>? extra = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (extra != null) foreach (var (key, value) in extra) extensions[key] = value;
        return Results.Problem(detail: message, statusCode: status, extensions: extensions);
    }

    public static IResult Validation(IDictionary<string, string[]> errors) =>
        Results.ValidationProblem(errors, detail: "Data yang dikirim tidak valid.", extensions: new Dictionary<string, object?> { ["code"] = "validation_failed" });
}

/// <summary>Outcome of a service call: a value, or an error that maps directly to an HTTP problem.</summary>
public sealed class ServiceResult<T>
{
    public T? Value { get; private init; }
    public int Status { get; private init; } = StatusCodes.Status200OK;
    public string? Code { get; private init; }
    public string? Message { get; private init; }
    public IDictionary<string, string[]>? FieldErrors { get; private init; }
    public IDictionary<string, object?>? Extra { get; private init; }
    public bool Succeeded => Code == null;

    public static ServiceResult<T> Ok(T value) => new() { Value = value };
    public static ServiceResult<T> Fail(int status, string code, string message, IDictionary<string, object?>? extra = null) =>
        new() { Status = status, Code = code, Message = message, Extra = extra };
    public static ServiceResult<T> Invalid(IDictionary<string, string[]> errors) =>
        new() { Status = StatusCodes.Status400BadRequest, Code = "validation_failed", FieldErrors = errors };

    public IResult ToHttp(int successStatus = StatusCodes.Status200OK)
    {
        if (FieldErrors != null) return ApiErrors.Validation(FieldErrors);
        if (!Succeeded) return ApiErrors.Problem(Status, Code!, Message!, Extra);
        return successStatus == StatusCodes.Status201Created ? Results.Json(Value, statusCode: 201) : Results.Ok(Value);
    }
}
