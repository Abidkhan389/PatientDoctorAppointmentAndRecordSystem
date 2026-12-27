using FluentAssertions;
using Microsoft.Extensions.Configuration;
using PatientDoctor.Infrastructure.Repositories.ReminderSchedulers;
using Xunit;

namespace PatientDoctor.Tests;

public class ReminderSmsConfigTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(v => v.Key, v => v.Value))
            .Build();

    private static readonly (string, string?)[] RealCredentials =
    [
        ("JazzSms:ApiUrl", "https://api.jazzcmt.com/v1/messages"),
        ("JazzSms:ApiKey", "k-123"),
        ("JazzSms:SenderId", "EyeCare"),
    ];

    [Fact]
    public void Nothing_to_report_when_sms_is_off()
    {
        // Placeholders are fine while SMS is off.
        ReminderSmsConfigCheck.FindProblem(Config(("Reminder:SmsEnabled", "false"), ("JazzSms:ApiKey", "your-api-key-here")))
            .Should().BeNull();
    }

    [Fact]
    public void Nothing_to_report_when_sms_is_on_with_real_credentials()
    {
        ReminderSmsConfigCheck.FindProblem(Config(RealCredentials.Append(("Reminder:SmsEnabled", "true")).ToArray()))
            .Should().BeNull();
    }

    [Fact]
    public void Placeholder_credentials_are_reported_by_name_when_sms_is_on()
    {
        var problem = ReminderSmsConfigCheck.FindProblem(Config(
            ("Reminder:SmsEnabled", "true"),
            ("JazzSms:ApiUrl", "https://api.jazzcmt.com/v1/messages"),
            ("JazzSms:ApiKey", "your-api-key-here"),
            ("JazzSms:SenderId", "your-jazz-number-or-sender-id")));

        problem.Should().NotBeNull();
        problem.Should().Contain("JazzSms:ApiKey").And.Contain("JazzSms:SenderId").And.NotContain("JazzSms:ApiUrl");
    }

    [Fact]
    public void Missing_credentials_are_reported_when_sms_is_on()
    {
        ReminderSmsConfigCheck.FindProblem(Config(("Reminder:SmsEnabled", "true")))
            .Should().Contain("JazzSms:ApiUrl").And.Contain("JazzSms:ApiKey").And.Contain("JazzSms:SenderId");
    }

    // The shipped files: SMS must stay off by default and be on only in Production.
    private static string ApiProjectFile(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "PatientDoctor.API", name);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException($"PatientDoctor.API/{name} not found above {AppContext.BaseDirectory}");
    }

    [Theory]
    [InlineData(false, false)] // default / Development
    [InlineData(true, true)]   // Production override
    public void Shipped_appsettings_turn_sms_on_only_in_production(bool withProductionFile, bool expectedEnabled)
    {
        var builder = new ConfigurationBuilder().AddJsonFile(ApiProjectFile("appsettings.json"));
        if (withProductionFile) builder.AddJsonFile(ApiProjectFile("appsettings.Production.json"));

        builder.Build().GetValue<bool>("Reminder:SmsEnabled").Should().Be(expectedEnabled);
    }
}
