using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Proyecto_Final.Controllers;
using Proyecto_Final.Models;
using Proyecto_Final.Services;
using System.Reflection;

namespace Proyecto_Final.Tests;

public class ShopErrorHandlingTests
{
    [Fact]
    public void UnexpectedShopErrorReturnsGeneric500WithTraceId()
    {
        var (context, result) = RunErrorAction(new InvalidOperationException("Internal detail"));

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<ErrorViewModel>(result.Model).RequestId));
    }

    // Base dormida o reiniciándose en Azure (40613), tiempo agotado (-2) y servicio ocupado (40501):
    // son pasajeros y deben responder 503 para que el navegador o el balanceador reintenten.
    [Theory]
    [InlineData(40613)]
    [InlineData(-2)]
    [InlineData(40501)]
    [InlineData(4060)]
    public void TransientSqlFailureReturns503(int number)
    {
        var (context, result) = RunErrorAction(CreateSqlException(number));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(Assert.IsType<ErrorViewModel>(result.Model).RequestId));
    }

    [Fact]
    public void TransientSqlFailureWrappedInAnotherExceptionReturns503()
    {
        var (context, _) = RunErrorAction(new InvalidOperationException("Envoltura", CreateSqlException(40613)));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Fact]
    public void TimeoutReturns503()
    {
        var (context, _) = RunErrorAction(new TimeoutException("Sin respuesta"));

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    // 2812: no existe el procedimiento almacenado. Es un defecto, no algo pasajero: debe ser 500.
    [Theory]
    [InlineData(2812)]
    [InlineData(547)]
    [InlineData(50000)]
    public void PermanentSqlFailureReturns500(int number)
    {
        var (context, _) = RunErrorAction(CreateSqlException(number));

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
    }

    // Documenta por qué no se usa SqlException.IsTransient: en esta versión de SqlClient siempre es false.
    [Fact]
    public void ClassifierRecognizesTransientFailuresByErrorNumber()
    {
        var sleepingDatabase = CreateSqlException(40613);

        Assert.True(TransientDatabaseFailures.IsTransient(sleepingDatabase));
        Assert.False(TransientDatabaseFailures.IsTransient(null));
        Assert.False(TransientDatabaseFailures.IsTransient(new InvalidOperationException()));
    }

    private static (DefaultHttpContext Context, ViewResult Result) RunErrorAction(Exception error)
    {
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "shop-request-123";
        context.Request.Path = "/Home/Error";
        context.Features.Set<IExceptionHandlerPathFeature>(new ExceptionHandlerFeature
        {
            Error = error,
            Path = "/Home/Shop"
        });
        var controller = new HomeController(null!, null!, null!, null!, NullLogger<HomeController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };

        var result = Assert.IsType<ViewResult>(controller.Error());
        return (context, result);
    }

    // SqlException no tiene constructores públicos; se arma como lo hace SqlClient por dentro.
    private static SqlException CreateSqlException(int number)
    {
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        var errorConstructor = typeof(SqlError).GetConstructors(Flags)
            .OrderByDescending(c => c.GetParameters().Length)
            .First();
        var arguments = errorConstructor.GetParameters().Select(parameter => parameter.ParameterType switch
        {
            var t when t == typeof(int) && parameter.Name == "infoNumber" => (object?)number,
            var t when t == typeof(int) => 0,
            var t when t == typeof(byte) => (byte)0,
            var t when t == typeof(uint) => 0u,
            var t when t == typeof(string) => "prueba",
            _ => null
        }).ToArray();
        var error = (SqlError)errorConstructor.Invoke(arguments);

        var errors = (SqlErrorCollection)typeof(SqlErrorCollection).GetConstructors(Flags).First().Invoke(null);
        typeof(SqlErrorCollection).GetMethod("Add", Flags)!.Invoke(errors, new object[] { error });

        var create = typeof(SqlException).GetMethods(Flags)
            .First(m => m.Name == "CreateException" && m.GetParameters().Length == 2
                && m.GetParameters()[0].ParameterType == typeof(SqlErrorCollection));
        var exception = (SqlException)create.Invoke(null, new object[] { errors, "16.0" })!;
        Assert.Equal(number, exception.Number);
        return exception;
    }
}
