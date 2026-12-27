using BuildingBlocks.Exceptions.Handler.ExceptionLogger;
using BuildingBlocks.Exceptions.Exceptionmodels;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;

namespace BuildingBlocks.Exceptions.Handler;
public sealed class CustomExceptionHandler : IExceptionHandler
{
    private readonly ILogger<CustomExceptionHandler> _logger;
    private readonly IExceptionLogger _exceptionLogger;
    private readonly IWebHostEnvironment _env;

    public CustomExceptionHandler(
        ILogger<CustomExceptionHandler> logger,
        IExceptionLogger exceptionLogger,
        IWebHostEnvironment env)
    {
        _logger = logger;
        _exceptionLogger = exceptionLogger;
        _env = env;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext context,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // Ignore client disconnected
        if (exception is OperationCanceledException)
            return false;

        var (statusCode, title, detail, errors) = MapException(exception);

        // Only server faults (5xx) are errors worth a stack trace and a database row.
        // Client faults (400/401/404 ...) are expected traffic: log them as warnings only.
        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception,
                "Unhandled exception occurred. TraceId: {TraceId}",
                context.TraceIdentifier);

            // A failing log store (e.g. DB down) must never hide the real response from the client.
            try
            {
                await _exceptionLogger.LogAsync(context, exception, statusCode);
            }
            catch (Exception logEx)
            {
                _logger.LogError(logEx,
                    "Failed to save exception to the database. TraceId: {TraceId}",
                    context.TraceIdentifier);
            }
        }
        else
        {
            _logger.LogWarning(
                "Request failed with {StatusCode} {ExceptionType}: {Message}. TraceId: {TraceId}",
                statusCode, exception.GetType().Name, exception.Message, context.TraceIdentifier);
        }

        // Decide message for client (dev vs prod)
        var clientDetail = _env.IsDevelopment()
            ? detail
            : (statusCode == StatusCodes.Status500InternalServerError
                ? "An unexpected error occurred."
                : detail);

        // Build ProblemDetails response
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = clientDetail,
            Instance = context.Request.Path
        };

        if (errors is not null)
            problemDetails.Extensions["errors"] = errors;

        problemDetails.Extensions["traceId"] = context.TraceIdentifier;

        await context.Response.WriteAsJsonAsync(problemDetails, cancellationToken);
        return true;
    }

    private static (int StatusCode, string Title, string Detail, object? Errors) MapException(Exception exception)
    {
        return exception switch
        {
            // Thrown by ValidationBehavior (FluentValidation validators)
            FluentValidation.ValidationException ex => (
                StatusCodes.Status400BadRequest,
                "Validation Error",
                "One or more validation errors occurred.",
                ex.Errors
                    .Select(e => new
                    {
                        PropertyName = e.PropertyName,
                        ErrorMessage = e.ErrorMessage
                    })
                    .ToArray()
            ),

            // DataAnnotations validation
            ValidationException ex => (
                StatusCodes.Status400BadRequest,
                "Validation Error",
                "One or more validation errors occurred.",
                new[]
                {
                    new
                    {
                        PropertyName = ex.ValidationAttribute?.GetType().Name ?? "Unknown",
                        ErrorMessage = ex.Message
                    }
                }
            ),

            UnauthorizedExceptionDto ex => (
                StatusCodes.Status401Unauthorized,
                ex.GetType().Name,
                ex.Message,
                null
            ),

            BusinessException ex => (
                StatusCodes.Status400BadRequest,
                ex.GetType().Name,
                ex.Message,
                null
            ),

            BadRequestException ex => (
                StatusCodes.Status400BadRequest,
                ex.GetType().Name,
                ex.Message,
                null
            ),

            NotFoundException ex => (
                StatusCodes.Status404NotFound,
                ex.GetType().Name,
                ex.Message,
                null
            ),

            InternalServerException ex => (
                StatusCodes.Status500InternalServerError,
                ex.GetType().Name,
                ex.Message,
                null
            ),

            _ => (
                StatusCodes.Status500InternalServerError,
                exception.GetType().Name,
                exception.Message,
                null
            )
        };
    }
}

