using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Proyecto_Final.Controllers;
using Proyecto_Final.Models;

namespace Proyecto_Final.Tests;

public class ShopErrorHandlingTests
{
    [Fact]
    public void UnexpectedShopErrorReturnsGeneric500WithTraceId()
    {
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "shop-request-123";
        context.Request.Path = "/Home/Error";
        context.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature
        {
            Error = new InvalidOperationException("Internal detail"),
            Path = "/Home/Shop"
        });
        var controller = new HomeController(null!, null!, null!, null!, NullLogger<HomeController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };

        var result = Assert.IsType<ViewResult>(controller.Error());

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<ErrorViewModel>(result.Model).RequestId));
    }
}
