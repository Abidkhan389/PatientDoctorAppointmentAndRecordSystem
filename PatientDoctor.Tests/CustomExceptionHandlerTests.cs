using BuildingBlocks.Exceptions.Exceptionmodels;
using FluentAssertions;
using FluentValidation.Results;
using NSubstitute;
using PatientDoctor.Tests.Helpers;

namespace PatientDoctor.Tests;

public class CustomExceptionHandlerTests
{
    public static IEnumerable<object[]> StatusMappings => new[]
    {
        new object[] { new BadRequestException("bad"), 400 },
        new object[] { new NotFoundException("missing"), 404 },
        new object[] { new InternalServerException("boom"), 500 },
        new object[] { new UnauthorizedExceptionDto("no"), 401 },     // bug 3
        new object[] { new BusinessException("rule broken"), 400 },   // bug 3
        new object[] { new InvalidOperationException("unknown"), 500 },
    };

    [Theory]
    [MemberData(nameof(StatusMappings))]
    public async Task Exception_is_mapped_to_expected_status_code(Exception ex, int expected)
    {
        var (handler, _) = TestHelpers.CreateHandler();

        var result = await TestHelpers.RunAsync(handler, ex);

        result.Handled.Should().BeTrue();
        result.StatusCode.Should().Be(expected);
        result.Body.GetProperty("status").GetInt32().Should().Be(expected);
    }

    [Fact]
    public async Task FluentValidation_exception_returns_400_with_field_errors() // bug 2
    {
        var (handler, _) = TestHelpers.CreateHandler();
        var ex = new FluentValidation.ValidationException(new[]
        {
            new ValidationFailure("Email", "Email is not valid"),
            new ValidationFailure("Password", "Password too short"),
        });

        var result = await TestHelpers.RunAsync(handler, ex);

        result.StatusCode.Should().Be(400);
        result.Body.GetProperty("title").GetString().Should().Be("Validation Error");
        var errors = result.Body.GetProperty("errors").EnumerateArray().ToList();
        errors.Should().HaveCount(2);
        errors.Select(e => e.GetProperty("propertyName").GetString()).Should().BeEquivalentTo("Email", "Password");
        errors.Select(e => e.GetProperty("errorMessage").GetString())
              .Should().BeEquivalentTo("Email is not valid", "Password too short");
    }

    [Fact]
    public async Task DataAnnotations_validation_exception_still_returns_400()
    {
        var (handler, _) = TestHelpers.CreateHandler();
        var ex = new System.ComponentModel.DataAnnotations.ValidationException("bad data");

        var result = await TestHelpers.RunAsync(handler, ex);

        result.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task Response_contains_traceId_and_request_path()
    {
        var (handler, _) = TestHelpers.CreateHandler();

        var result = await TestHelpers.RunAsync(handler, new NotFoundException("x"), "/api/Account/GetUserById");

        result.Body.GetProperty("instance").GetString().Should().Be("/api/Account/GetUserById");
        result.Body.TryGetProperty("traceId", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Server_error_is_saved_to_database_logger_with_status_code()
    {
        var (handler, dbLogger) = TestHelpers.CreateHandler();
        var ex = new InvalidOperationException("boom");

        await TestHelpers.RunAsync(handler, ex);

        await dbLogger.Received(1).LogAsync(Arg.Any<Microsoft.AspNetCore.Http.HttpContext>(), ex, 500);
    }

    [Theory]
    [MemberData(nameof(ClientErrors))]
    public async Task Client_errors_are_not_saved_to_the_database_log(Exception ex, int expectedStatus)
    {
        var (handler, dbLogger) = TestHelpers.CreateHandler();

        var result = await TestHelpers.RunAsync(handler, ex);

        result.StatusCode.Should().Be(expectedStatus);
        await dbLogger.DidNotReceiveWithAnyArgs().LogAsync(default!, default!, default);
    }

    public static IEnumerable<object[]> ClientErrors => new[]
    {
        new object[] { new UnauthorizedExceptionDto("no"), 401 },
        new object[] { new NotFoundException("missing"), 404 },
        new object[] { new BadRequestException("bad"), 400 },
        new object[] { new BusinessException("rule"), 400 },
    };

    [Fact]
    public async Task Failing_database_logger_does_not_hide_the_real_error_response()
    {
        var (handler, dbLogger) = TestHelpers.CreateHandler();
        dbLogger.LogAsync(default!, default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("DB is down")));

        var result = await TestHelpers.RunAsync(handler, new InvalidOperationException("original failure"));

        result.Handled.Should().BeTrue();
        result.StatusCode.Should().Be(500);
        result.Body.GetProperty("detail").GetString().Should().Contain("original failure");
    }

    [Fact]
    public async Task Production_hides_message_of_500_errors()
    {
        var (handler, _) = TestHelpers.CreateHandler("Production");

        var result = await TestHelpers.RunAsync(handler, new InvalidOperationException("secret SQL detail"));

        result.StatusCode.Should().Be(500);
        result.Body.GetProperty("detail").GetString().Should().Be("An unexpected error occurred.");
    }

    [Fact]
    public async Task Production_still_shows_message_of_client_errors()
    {
        var (handler, _) = TestHelpers.CreateHandler("Production");

        var result = await TestHelpers.RunAsync(handler, new NotFoundException("User not found"));

        result.Body.GetProperty("detail").GetString().Should().Be("User not found");
    }

    [Fact]
    public async Task Development_shows_real_message_of_500_errors()
    {
        var (handler, _) = TestHelpers.CreateHandler("Development");

        var result = await TestHelpers.RunAsync(handler, new InvalidOperationException("real detail"));

        result.Body.GetProperty("detail").GetString().Should().Be("real detail");
    }

    [Fact]
    public async Task Client_disconnect_is_ignored_and_not_logged()
    {
        var (handler, dbLogger) = TestHelpers.CreateHandler();

        var result = await TestHelpers.RunAsync(handler, new OperationCanceledException());

        result.Handled.Should().BeFalse();
        await dbLogger.DidNotReceiveWithAnyArgs().LogAsync(default!, default!, default);
    }
}
