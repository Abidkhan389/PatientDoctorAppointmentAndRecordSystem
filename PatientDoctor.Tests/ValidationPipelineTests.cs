using BuildingBlocks.Common.Response.Response;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PatientDoctor.Application;
using PatientDoctor.Application.Contracts.Persistance.GoogeLogin;
using PatientDoctor.Application.Contracts.Persistance.IIdentityRepository;
using PatientDoctor.Application.Features.Identity.Commands.GoogleLogin;
using PatientDoctor.Application.Features.Identity.Commands.LoginUser;
using PatientDoctor.Tests.Helpers;

namespace PatientDoctor.Tests;

/// <summary>Uses the REAL Application DI registration (MediatR + behaviors + validators).</summary>
public class ValidationPipelineTests
{
    private readonly IIdentityRepository _identityRepo = Substitute.For<IIdentityRepository>();
    private readonly IGoogleTokenValidator _google = Substitute.For<IGoogleTokenValidator>();
    private readonly IMediator _mediator;

    public ValidationPipelineTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddSingleton(_identityRepo);
        services.AddSingleton(_google);
        _mediator = services.BuildServiceProvider().GetRequiredService<IMediator>();
    }

    [Fact] // bug 1
    public async Task Invalid_login_is_rejected_by_validator_and_handler_is_not_called()
    {
        var cmd = new LoginUserCommand { Email = "abc", Password = "abc" };

        var act = () => _mediator.Send(cmd);

        var ex = (await act.Should().ThrowAsync<FluentValidation.ValidationException>()).Which;
        ex.Errors.Select(e => e.PropertyName).Should().Contain(new[] { "Email", "Password" });
        await _identityRepo.DidNotReceiveWithAnyArgs().LoginUserAsync(default!);
    }

    [Fact]
    public async Task Valid_login_passes_validation_and_reaches_handler()
    {
        var expected = Substitute.For<IResponse>();
        _identityRepo.LoginUserAsync(Arg.Any<LoginUserCommand>()).Returns(expected);
        var cmd = new LoginUserCommand { Email = "Superadmin@gmail.com", Password = "SuperAdmin123@!" };

        var result = await _mediator.Send(cmd);

        result.Should().BeSameAs(expected);
        await _identityRepo.Received(1).LoginUserAsync(cmd);
    }

    [Theory] // bug 1
    [InlineData("")]
    [InlineData("   ")]
    public async Task Google_login_with_empty_or_whitespace_token_is_rejected_by_validator(string token)
    {
        var act = () => _mediator.Send(new GoogleLoginCommand { IdToken = token });

        await act.Should().ThrowAsync<FluentValidation.ValidationException>();
        await _google.DidNotReceiveWithAnyArgs().ValidateAsync(default!);
    }

    [Fact] // bugs 1 + 2 together: pipeline exception -> HTTP 400
    public async Task Validation_failure_from_pipeline_becomes_http_400()
    {
        var (handler, _) = TestHelpers.CreateHandler();
        Exception? thrown = null;
        try { await _mediator.Send(new LoginUserCommand { Email = "abc", Password = "abc" }); }
        catch (Exception e) { thrown = e; }

        var result = await TestHelpers.RunAsync(handler, thrown!, "/api/Account/Login");

        result.StatusCode.Should().Be(400);
        result.Body.GetProperty("errors").GetArrayLength().Should().BeGreaterThan(0);
    }
}
