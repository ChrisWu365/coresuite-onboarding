using CoreSuite.SharedKernel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.UnitTests;

/// <summary>The single Result to HTTP mapping every controller shares, one case per <see cref="ErrorKind"/>.</summary>
[Trait("AC", "AC-01.27")]
public class ErrorMappingTests
{
    private sealed class Probe : AdminControllerBase
    {
        public Probe()
        {
            var services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = services } };
        }

        public ActionResult<int> Map(Result<int> result) => ToActionResult(result);

        public ActionResult<int> Create(Result<int> result) => ToCreatedResult(result);
    }

    private static ObjectResult Failed(Error error) =>
        Assert.IsAssignableFrom<ObjectResult>(new Probe().Map(Result.Failure<int>(error)).Result);

    private static string SingleError(ObjectResult result, string key) =>
        Assert.Single(Assert.IsType<ValidationProblemDetails>(result.Value).Errors[key]);

    [Fact]
    public void Success_is_the_value()
    {
        var mapped = new Probe().Map(Result.Success(7));

        Assert.Equal(7, mapped.Value);
    }

    [Fact]
    public void Success_of_the_created_variant_is_201_with_the_value()
    {
        var created = Assert.IsType<ObjectResult>(new Probe().Create(Result.Success(7)).Result);

        Assert.Equal(StatusCodes.Status201Created, created.StatusCode);
        Assert.Equal(7, created.Value);
    }

    [Fact]
    public void A_failure_of_the_created_variant_uses_the_same_mapping()
    {
        var failed = Assert.IsAssignableFrom<ObjectResult>(
            new Probe().Create(Result.Failure<int>(new Error(ErrorKind.NotFound, "x", "Gone."))).Result);

        Assert.Equal(StatusCodes.Status404NotFound, failed.StatusCode);
    }

    [Fact]
    public void NotFound_is_404_with_the_message_as_detail()
    {
        var result = Failed(new Error(ErrorKind.NotFound, "site_not_found", "Site not found."));

        Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
        Assert.Equal("Site not found.", Assert.IsType<ProblemDetails>(result.Value).Detail);
    }

    [Fact]
    public void NotFound_carries_its_code_in_the_reason_extension_like_a_403()
    {
        var result = Failed(new Error(ErrorKind.NotFound, "link_not_found", "This link is not valid."));

        Assert.Equal("link_not_found", Assert.IsType<ProblemDetails>(result.Value).Extensions["reason"]);
    }

    [Fact]
    public void BadGateway_is_502_with_the_message_as_detail()
    {
        var result = Failed(new Error(ErrorKind.BadGateway, "mail_down", "The email could not be sent."));

        Assert.Equal(StatusCodes.Status502BadGateway, result.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal("The email could not be sent.", problem.Detail);
        Assert.Equal("mail_down", problem.Extensions["reason"]);
    }

    [Fact]
    public void ServiceUnavailable_is_503_with_the_message_as_detail()
    {
        var result = Failed(new Error(ErrorKind.ServiceUnavailable, "email_unavailable", "Try again later."));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, result.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal("Try again later.", problem.Detail);
        Assert.Equal("email_unavailable", problem.Extensions["reason"]);
    }

    [Fact]
    public void Conflict_with_a_field_is_409_under_that_field()
    {
        var result = Failed(new Error(ErrorKind.Conflict, "dup", "Name taken.", "name"));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("Name taken.", SingleError(result, "name"));
    }

    [Fact]
    public void Conflict_without_a_field_is_409_under_status()
    {
        var result = Failed(new Error(ErrorKind.Conflict, "state", "Wrong state."));

        Assert.Equal(StatusCodes.Status409Conflict, result.StatusCode);
        Assert.Equal("Wrong state.", SingleError(result, "status"));
    }

    [Fact]
    public void Validation_is_400_under_its_field()
    {
        var result = Failed(new Error(ErrorKind.Validation, "end", "Too early.", "endDate"));

        Assert.Equal(StatusCodes.Status400BadRequest, result.StatusCode);
        Assert.Equal("Too early.", SingleError(result, "endDate"));
    }

    [Fact]
    public void Forbidden_is_403_with_the_code_as_reason()
    {
        var result = Failed(new Error(ErrorKind.Forbidden, "expired", "Link expired."));

        Assert.Equal(StatusCodes.Status403Forbidden, result.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal("Link expired.", problem.Detail);
        Assert.Equal("expired", problem.Extensions["reason"]);
    }
}
