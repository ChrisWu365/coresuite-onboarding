using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

[Trait("AC", "AC-01.27")]
public class ResultTests
{
    private static readonly Error Duplicate = new(ErrorKind.Conflict, "duplicate", "Site name already exists.", "name");

    private static readonly Error Missing = new(ErrorKind.NotFound, "missing", "Not found.");

    [Fact]
    public void Success_has_no_error()
    {
        var result = Result.Success();

        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Null(result.Error);
    }

    [Fact]
    public void Failure_carries_the_error()
    {
        var result = Result.Failure(Duplicate);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(Duplicate, result.Error);
        Assert.Equal("name", result.Error.Field);
    }

    [Fact]
    public void Generic_success_exposes_the_value()
    {
        var result = Result.Success(42);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Error);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Generic_failure_carries_the_error()
    {
        var result = Result.Failure<int>(Missing);

        Assert.True(result.IsFailure);
        Assert.Equal(Missing, result.Error);
    }

    [Fact]
    public void Reading_the_value_of_a_failure_throws()
    {
        var result = Result.Failure<string>(Missing);

        var exception = Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Contains("Not found.", exception.Message);
    }

    [Theory]
    [InlineData("", "Message")]
    [InlineData("   ", "Message")]
    [InlineData("code", "")]
    [InlineData("code", "   ")]
    public void Failure_requires_a_non_blank_code_and_message(string code, string message)
    {
        var error = new Error(ErrorKind.Conflict, code, message);

        Assert.Throws<ArgumentException>(() => Result.Failure(error));
        Assert.Throws<ArgumentException>(() => Result.Failure<int>(error));
    }

    [Fact]
    public void Failure_requires_an_error()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Failure(null!));
        Assert.Throws<ArgumentNullException>(() => Result.Failure<int>(null!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_validation_error_requires_a_field(string? field)
    {
        var error = new Error(ErrorKind.Validation, "invalid", "Invalid.", field);

        Assert.Throws<ArgumentException>(() => Result.Failure(error));
        Assert.Throws<ArgumentException>(() => Result.Failure<int>(error));
    }

    [Theory]
    [InlineData(ErrorKind.NotFound)]
    [InlineData(ErrorKind.Conflict)]
    [InlineData(ErrorKind.Forbidden)]
    public void The_other_kinds_do_not_need_a_field(ErrorKind kind)
    {
        Assert.True(Result.Failure(new Error(kind, "code", "Message.")).IsFailure);
    }

    [Fact]
    public void Generic_result_is_usable_as_a_non_generic_result()
    {
        Result result = Result.Failure<int>(Duplicate);

        Assert.True(result.IsFailure);
        Assert.Equal(Duplicate, result.Error);
    }
}
