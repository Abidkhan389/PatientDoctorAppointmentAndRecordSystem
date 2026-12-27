using BuildingBlocks.Common.Response.Response;
using BuildingBlocks.Exceptions.Exceptionmodels;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using PatientDoctor.Application.Contracts.Persistance.GoogeLogin;
using PatientDoctor.Application.Contracts.Persistance.IIdentityRepository;
using PatientDoctor.Application.Features.Identity.Commands.GoogleLogin;
using PatientDoctor.Infrastructure.Repositories.GoogleLogin;
using PatientDoctor.Tests.Helpers;

namespace PatientDoctor.Tests;

public class GoogleLoginTests
{
    private static GoogleLoginRepository CreateValidator() => new(
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["GoogleAuth:ClientId"] = "test-client-id" })
            .Build());

    [Theory] // bug 4 - must not throw, must return null (no network needed for malformed tokens)
    [InlineData("   ")]
    [InlineData("garbage.token.value")]
    [InlineData("notajwt")]
    public async Task Malformed_google_token_returns_null_instead_of_throwing(string token)
    {
        var payload = await CreateValidator().ValidateAsync(token);

        payload.Should().BeNull();
    }

    [Fact]
    public async Task Handler_throws_Unauthorized_when_token_is_invalid()
    {
        var google = Substitute.For<IGoogleTokenValidator>();
        google.ValidateAsync(Arg.Any<string>()).Returns((Google.Apis.Auth.GoogleJsonWebSignature.Payload?)null);
        var handler = new GoogleLoginCommandHandler(Substitute.For<IIdentityRepository>(), google);

        var act = () => handler.Handle(new GoogleLoginCommand { IdToken = "SECRET-TOKEN-VALUE" }, CancellationToken.None);

        await act.Should().ThrowAsync<UnauthorizedExceptionDto>().Where(e => !e.Message.Contains("SECRET-TOKEN-VALUE"));
    }

    [Fact]
    public async Task Handler_throws_NotFound_when_user_does_not_exist()
    {
        var google = Substitute.For<IGoogleTokenValidator>();
        google.ValidateAsync(Arg.Any<string>()).Returns(new Google.Apis.Auth.GoogleJsonWebSignature.Payload
            { Email = "a@b.com", Name = "A", Subject = "sub" });
        var repo = Substitute.For<IIdentityRepository>();
        var empty = Substitute.For<IResponse>();
        empty.Data.Returns((object)null!);
        repo.GoogleLoginAsync("a@b.com", "A", "sub", Arg.Any<CancellationToken>()).Returns(empty);
        var handler = new GoogleLoginCommandHandler(repo, google);

        var act = () => handler.Handle(new GoogleLoginCommand { IdToken = "SECRET-TOKEN-VALUE" }, CancellationToken.None);

        await act.Should().ThrowAsync<NotFoundException>().Where(e => !e.Message.Contains("SECRET-TOKEN-VALUE"));
    }

    [Fact] // bug 3 + 4 end to end: invalid token => HTTP 401 (was 500)
    public async Task Invalid_google_token_end_to_end_becomes_http_401()
    {
        var google = Substitute.For<IGoogleTokenValidator>();
        google.ValidateAsync(Arg.Any<string>()).Returns((Google.Apis.Auth.GoogleJsonWebSignature.Payload?)null);
        var handler = new GoogleLoginCommandHandler(Substitute.For<IIdentityRepository>(), google);
        Exception? thrown = null;
        try { await handler.Handle(new GoogleLoginCommand { IdToken = "x" }, CancellationToken.None); }
        catch (Exception e) { thrown = e; }
        var (exHandler, _) = TestHelpers.CreateHandler();

        var result = await TestHelpers.RunAsync(exHandler, thrown!, "/api/Account/GoogleLogin");

        result.StatusCode.Should().Be(401);
    }
}
