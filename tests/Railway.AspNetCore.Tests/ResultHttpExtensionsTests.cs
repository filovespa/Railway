using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Railway.AspNetCore;
using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.AspNetCore.Tests;

public class ResultHttpExtensionsTests
{
    [Fact]
    public void Success_MapsTo_Ok()
    {
        var result = Result<int>.Success(42).ToHttpResult();

        var ok = Assert.IsType<Ok<int>>(result);
        Assert.Equal(42, ok.Value);
    }

    [Fact]
    public void NotFoundError_MapsTo_404()
    {
        var result = Result<int>.Failure(Error.NotFound("Item.NotFound", "not found")).ToHttpResult();

        var problem = Assert.IsType<ProblemHttpResult>(result);
        Assert.Equal(404, problem.StatusCode);
    }

    [Fact]
    public void ValidationFailure_WithDefaultError_MapsTo_400()
    {
        Assert.Equal(400, StatusOf(default(ValidationResult<int>)));
        Assert.Equal(400, StatusOf(ValidationResult<int>.Failure(default(Error))));

        static int? StatusOf(ValidationResult<int> result) =>
            Assert.IsAssignableFrom<IStatusCodeHttpResult>(result.ToHttpResult()).StatusCode;
    }

    [Fact]
    public void ToActionResult_MapsSuccessAndErrors()
    {
        Assert.Equal(200, StatusOf(c => Result<int>.Success(42).ToActionResult(c)));
        Assert.Equal(404, StatusOf(c => Result<int>.Failure(Error.NotFound("X", "x")).ToActionResult(c)));
        Assert.Equal(200, StatusOf(c => ValidationResult<int>.Success(42).ToActionResult(c)));
        Assert.Equal(400, StatusOf(c => ValidationResult<int>.Failure(Error.Validation("X", "x")).ToActionResult(c)));
        Assert.Equal(400, StatusOf(c => default(ValidationResult<int>).ToActionResult(c)));

        static int? StatusOf(Func<ControllerBase, IActionResult> act)
        {
            var services = new ServiceCollection().AddLogging();
            services.AddControllers();
            var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
            var controller = new TestController { ControllerContext = new ControllerContext { HttpContext = http } };
            return Assert.IsAssignableFrom<ObjectResult>(act(controller)).StatusCode;
        }
    }

    private sealed class TestController : ControllerBase;
}
