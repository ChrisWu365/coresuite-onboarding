using System.Diagnostics.CodeAnalysis;

namespace CoreSuite.SharedKernel;

/// <summary>Outcome of an operation that can fail for an expected business reason.</summary>
public class Result
{
    protected Result(bool isSuccess, Error? error)
    {
        // Invariant: a success never carries an error and a failure always does.
        if (isSuccess != (error is null))
        {
            throw new ArgumentException("A successful result has no error; a failed result requires one.", nameof(error));
        }

        IsSuccess = isSuccess;
        Error = error;
    }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess { get; }

    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => !IsSuccess;

    public Error? Error { get; }

    public static Result Success() => new(true, null);

    public static Result Failure(Error error) => new(false, Require(error));

    public static Result<T> Success<T>(T value) => new(value);

    public static Result<T> Failure<T>(Error error) => new(Require(error));

    private static Error Require(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentException.ThrowIfNullOrWhiteSpace(error.Code);
        ArgumentException.ThrowIfNullOrWhiteSpace(error.Message);
        // A 400 without a field could not be shown next to the input that caused it.
        if (error.Kind == ErrorKind.Validation && string.IsNullOrWhiteSpace(error.Field))
        {
            throw new ArgumentException("A validation error must name the field it belongs to.", nameof(error));
        }

        return error;
    }
}

public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T value)
        : base(true, null)
    {
        _value = value;
    }

    internal Result(Error error)
        : base(false, error)
    {
    }

    /// <summary>The value of a successful result. Reading it on a failure is a programming error.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"Cannot read the value of a failed result: {Error!.Message}");
}
