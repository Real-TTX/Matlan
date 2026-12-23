namespace MatLan.Services;

public enum OutcomeStatus
{
    Ok,

    /// <summary>It does not exist, or the person may not see it (the answer is the same: 404).</summary>
    Denied,

    /// <summary>The input is not right; <see cref="Outcome{T}.Error"/> says why.</summary>
    Failed,
}

/// <summary>What a function of the business layer answers: the value, or why there is none (with the field of the form it is about).</summary>
public sealed record Outcome<T>(T? Value, OutcomeStatus Status, string? Error = null, string? Field = null)
{
    public bool Ok => Status == OutcomeStatus.Ok;

    public static Outcome<T> Success(T value) => new(value, OutcomeStatus.Ok);

    public static Outcome<T> Fail(string error, string? field = null) => new(default, OutcomeStatus.Failed, error, field);

    public static Outcome<T> Denied() => new(default, OutcomeStatus.Denied);
}
