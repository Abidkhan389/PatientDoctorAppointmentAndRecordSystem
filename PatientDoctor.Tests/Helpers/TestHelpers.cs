using System.Text.Json;
using BuildingBlocks.Exceptions.Handler;
using BuildingBlocks.Exceptions.Handler.ExceptionLogger;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace PatientDoctor.Tests.Helpers;

public sealed record HandlerResult(bool Handled, int StatusCode, JsonElement Body);

public static class TestHelpers
{
    public static (CustomExceptionHandler Handler, IExceptionLogger DbLogger) CreateHandler(string environment = "Development")
    {
        var dbLogger = Substitute.For<IExceptionLogger>();
        var env = Substitute.For<IWebHostEnvironment>();
        env.EnvironmentName.Returns(environment);
        var handler = new CustomExceptionHandler(NullLogger<CustomExceptionHandler>.Instance, dbLogger, env);
        return (handler, dbLogger);
    }

    public static DefaultHttpContext CreateHttpContext(string path = "/api/test")
    {
        var ctx = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection().AddOptions().BuildServiceProvider()
        };
        ctx.Request.Path = path;
        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    public static async Task<HandlerResult> RunAsync(CustomExceptionHandler handler, Exception ex, string path = "/api/test")
    {
        var ctx = CreateHttpContext(path);
        var handled = await handler.TryHandleAsync(ctx, ex, CancellationToken.None);
        ctx.Response.Body.Position = 0;
        JsonElement body = default;
        if (ctx.Response.Body.Length > 0)
            body = JsonDocument.Parse(ctx.Response.Body).RootElement.Clone();
        return new HandlerResult(handled, ctx.Response.StatusCode, body);
    }
}
