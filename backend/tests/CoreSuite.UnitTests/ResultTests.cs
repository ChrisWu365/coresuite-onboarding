using CoreSuite.SharedKernel;

namespace CoreSuite.UnitTests;

public class ResultTests
{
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
        var result = Result.Failure("Site name already exists.");

        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal("Site name already exists.", result.Error);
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
        var result = Result.Failure<int>("Not found.");

        Assert.True(result.IsFailure);
        Assert.Equal("Not found.", result.Error);
    }

    [Fact]
    public void Reading_the_value_of_a_failure_throws()
    {
        var result = Result.Failure<string>("Not found.");

        var exception = Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Contains("Not found.", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Failure_requires_a_non_blank_error(string error)
    {
        Assert.Throws<ArgumentException>(() => Result.Failure(error));
        Assert.Throws<ArgumentException>(() => Result.Failure<int>(error));
    }

    [Fact]
    public void Generic_result_is_usable_as_a_non_generic_result()
    {
        Result result = Result.Failure<int>("Duplicate.");

        Assert.True(result.IsFailure);
        Assert.Equal("Duplicate.", result.Error);
    }
}
