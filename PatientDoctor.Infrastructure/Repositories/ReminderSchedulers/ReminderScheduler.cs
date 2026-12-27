using Microsoft.Extensions.Logging;

namespace PatientDoctor.Infrastructure.Repositories.ReminderSchedulers;

/// <summary>
/// Appointment reminders.
/// <see cref="ScheduleReminders"/> runs once a day as a Hangfire recurring job, finds the appointments that
/// are <see cref="ReminderDaysBefore"/> days away and enqueues one <see cref="SendReminderAsync"/> job for each.
/// </summary>
public class ReminderScheduler
{
    public const int ReminderDaysBefore = 2;

    private readonly DocterPatiendDbContext _context;
    private readonly IBackgroundJobClient _jobs;
    private readonly IPatientAppointmentSmsRepository _sms;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _time;
    private readonly ILogger<ReminderScheduler> _logger;

    public ReminderScheduler(
        DocterPatiendDbContext context,
        IBackgroundJobClient jobs,
        IPatientAppointmentSmsRepository sms,
        IConfiguration configuration,
        TimeProvider time,
        ILogger<ReminderScheduler> logger)
    {
        _context = context;
        _jobs = jobs;
        _sms = sms;
        _configuration = configuration;
        _time = time;
        _logger = logger;
    }

    /// <summary>Enqueues a reminder job for every appointment that is exactly 2 days away. Returns how many.</summary>
    public int ScheduleReminders()
    {
        var targetDay = LocalNow().Date.AddDays(ReminderDaysBefore);
        var nextDay = targetDay.AddDays(1);

        // AppointmentDate holds only the date (00:00), so we match the whole day instead of computing a delay.
        var appointmentIds = _context.Appointment
            .AsNoTracking()
            .Where(a => a.AppointmentDate >= targetDay && a.AppointmentDate < nextDay
                        && !a.IsNotified && !a.CheckUpStatus)
            .Select(a => a.AppointmentId)
            .ToList();

        foreach (var appointmentId in appointmentIds)
            _jobs.Enqueue<ReminderScheduler>(x => x.SendReminderAsync(appointmentId));

        _logger.LogInformation("Reminder scheduler: {Count} appointment(s) on {Day:yyyy-MM-dd} queued.",
            appointmentIds.Count, targetDay);
        return appointmentIds.Count;
    }

    /// <summary>
    /// Sends the reminder for one appointment and marks it as notified.
    /// Throws when the SMS provider rejects the message so Hangfire retries the job.
    /// </summary>
    public async Task<bool> SendReminderAsync(Guid appointmentId)
    {
        var appointment = await _context.Appointment.FirstOrDefaultAsync(a => a.AppointmentId == appointmentId);
        if (appointment == null)
        {
            _logger.LogWarning("Reminder skipped: appointment {AppointmentId} not found.", appointmentId);
            return false;
        }
        if (appointment.IsNotified || appointment.CheckUpStatus)
            return false; // already reminded, or the check-up is already done

        var phone = await _context.PatientDetails
            .Where(p => p.PatiendDetailsId == appointment.PatientDetailsId)
            .Select(p => p.PhoneNumber)
            .FirstOrDefaultAsync();
        if (string.IsNullOrWhiteSpace(phone))
        {
            _logger.LogWarning("Reminder skipped: appointment {AppointmentId} has no patient phone number.", appointmentId);
            return false;
        }

        var doctorName = await _context.Userdetail
            .Where(u => u.UserId == appointment.DoctorId)
            .Select(u => u.FirstName + " " + u.LastName)
            .FirstOrDefaultAsync() ?? "your doctor";

        // Real SMS only goes out when Reminder:SmsEnabled = true (off by default so nobody is texted by accident).
        if (!_configuration.GetValue<bool>("Reminder:SmsEnabled"))
        {
            _logger.LogInformation("Reminder SMS disabled (Reminder:SmsEnabled=false). Would send to appointment {AppointmentId}.", appointmentId);
            return false;
        }

        var sent = await _sms.SendSmsAsync(new PatientAppointmentSmsRequest
        {
            PatientMobileNumber = phone,
            DoctorName = doctorName,
            AppointmentDate = appointment.AppointmentDate,
            TimeSlot = appointment.TimeSlot,
            Message = $"Reminder: you have an appointment with Dr. {doctorName} on " +
                      $"{appointment.AppointmentDate:dddd, dd MMM yyyy} at {appointment.TimeSlot}."
        });
        if (!sent)
            throw new InvalidOperationException($"SMS provider rejected the reminder for appointment {appointmentId}.");

        appointment.IsNotified = true;
        await _context.SaveChangesAsync();
        return true;
    }

    private DateTime LocalNow() => TimeZoneInfo.ConvertTime(_time.GetUtcNow(), PakistanTimeZone).DateTime;

    public static TimeZoneInfo PakistanTimeZone { get; } = FindPakistanTimeZone();

    private static TimeZoneInfo FindPakistanTimeZone()
    {
        foreach (var id in new[] { "Pakistan Standard Time", "Asia/Karachi" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch (TimeZoneNotFoundException) { }
        }
        return TimeZoneInfo.Local;
    }
}
