using Microsoft.Extensions.Configuration;

namespace PatientDoctor.Infrastructure.Repositories.ReminderSchedulers;

/// <summary>
/// Reminder SMS is switched on with <c>Reminder:SmsEnabled</c>, but it can only work once the real
/// JazzSms credentials are configured. The committed appsettings.json holds placeholders
/// ("your-api-key-here"), so a server that enables SMS without supplying real values would fail every
/// reminder at 09:00. This reports that at startup instead.
/// </summary>
public static class ReminderSmsConfigCheck
{
    // The settings PatientAppointmentSmsRepository actually reads.
    private static readonly string[] RequiredKeys = ["ApiUrl", "ApiKey", "SenderId"];

    /// <returns>A message describing what is missing, or null when SMS is off or fully configured.</returns>
    public static string? FindProblem(IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("Reminder:SmsEnabled"))
            return null;

        var missing = RequiredKeys
            .Where(key => IsMissingOrPlaceholder(configuration[$"JazzSms:{key}"]))
            .Select(key => $"JazzSms:{key}")
            .ToList();

        return missing.Count == 0
            ? null
            : $"Reminder:SmsEnabled is true but {string.Join(", ", missing)} " +
              "is missing or still a placeholder. Reminder SMS will fail until real values are set " +
              "(for example the environment variables JazzSms__ApiKey and JazzSms__SenderId).";
    }

    private static bool IsMissingOrPlaceholder(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.StartsWith("your-", StringComparison.OrdinalIgnoreCase);
}
