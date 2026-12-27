using FluentAssertions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PatientDoctor.Application.Contracts.Persistance.ISmsRepository;
using PatientDoctor.Application.Helpers.AppointmentSms;
using PatientDoctor.domain.Entities;
using PatientDoctor.Infrastructure.Persistance;
using PatientDoctor.Infrastructure.Repositories.ReminderSchedulers;

namespace PatientDoctor.Tests;

public class ReminderSchedulerTests
{
    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private readonly DocterPatiendDbContext _db;
    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly IPatientAppointmentSmsRepository _sms = Substitute.For<IPatientAppointmentSmsRepository>();
    private readonly string _doctorId = Guid.NewGuid().ToString();

    public ReminderSchedulerTests()
    {
        _db = new DocterPatiendDbContext(new DbContextOptionsBuilder<DocterPatiendDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        _db.Userdetail.Add(new Userdetail { UserId = _doctorId, FirstName = "Ali", LastName = "Khan", Cnic = "1", City = "Multan" });
        _db.SaveChanges();
    }

    // "Now" = 27 Dec 2026, 10:00 UTC = 15:00 in Pakistan -> reminders target 29 Dec 2026
    private ReminderScheduler Create(bool smsEnabled = false, DateTimeOffset? utcNow = null) => new(
        _db, _jobs, _sms,
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Reminder:SmsEnabled"] = smsEnabled.ToString() }).Build(),
        new FixedTimeProvider(utcNow ?? new DateTimeOffset(2026, 12, 27, 10, 0, 0, TimeSpan.Zero)),
        NullLogger<ReminderScheduler>.Instance);

    private Appointment AddAppointment(DateTime date, bool notified = false, bool done = false, string? phone = "03001234567")
    {
        var details = new PatientDetails { PatiendDetailsId = Guid.NewGuid(), PhoneNumber = phone!, City = "Multan" };
        var appointment = new Appointment
        {
            AppointmentId = Guid.NewGuid(), PatientId = Guid.NewGuid(), DoctorId = _doctorId,
            AppointmentDate = date, TimeSlot = "10:00 AM", PatientDetailsId = details.PatiendDetailsId,
            IsNotified = notified, CheckUpStatus = done
        };
        _db.PatientDetails.Add(details);
        _db.Appointment.Add(appointment);
        _db.SaveChanges();
        return appointment;
    }

    private void AssertQueued(Guid appointmentId, int times) =>
        _jobs.Received(times).Create(
            Arg.Is<Job>(j => j.Type == typeof(ReminderScheduler)
                             && j.Method.Name == nameof(ReminderScheduler.SendReminderAsync)
                             && (Guid)j.Args[0] == appointmentId),
            Arg.Any<IState>());

    [Fact] // old code computed a negative delay for date-only appointments and queued NOTHING
    public void Appointment_two_days_ahead_is_queued_even_though_date_has_no_time_part()
    {
        var target = AddAppointment(new DateTime(2026, 12, 29));

        var queued = Create().ScheduleReminders();

        queued.Should().Be(1);
        AssertQueued(target.AppointmentId, 1);
    }

    [Fact]
    public void Only_appointments_exactly_two_days_ahead_are_queued()
    {
        var yesterday = AddAppointment(new DateTime(2026, 12, 26));
        var today = AddAppointment(new DateTime(2026, 12, 27));
        var tomorrow = AddAppointment(new DateTime(2026, 12, 28));
        var target = AddAppointment(new DateTime(2026, 12, 29));
        var targetAfternoon = AddAppointment(new DateTime(2026, 12, 29, 15, 30, 0));
        var later = AddAppointment(new DateTime(2026, 12, 30));

        var queued = Create().ScheduleReminders();

        queued.Should().Be(2);
        AssertQueued(target.AppointmentId, 1);
        AssertQueued(targetAfternoon.AppointmentId, 1);
        foreach (var other in new[] { yesterday, today, tomorrow, later })
            AssertQueued(other.AppointmentId, 0);
    }

    [Fact]
    public void Already_notified_or_completed_appointments_are_not_queued()
    {
        var notified = AddAppointment(new DateTime(2026, 12, 29), notified: true);
        var done = AddAppointment(new DateTime(2026, 12, 29), done: true);

        var queued = Create().ScheduleReminders();

        queued.Should().Be(0);
        AssertQueued(notified.AppointmentId, 0);
        AssertQueued(done.AppointmentId, 0);
    }

    [Fact] // 20:00 UTC on the 27th is already 01:00 on the 28th in Pakistan -> target is the 30th
    public void Pakistan_local_date_is_used_not_UTC()
    {
        var utcTarget = AddAppointment(new DateTime(2026, 12, 29));
        var pktTarget = AddAppointment(new DateTime(2026, 12, 30));

        Create(utcNow: new DateTimeOffset(2026, 12, 27, 20, 0, 0, TimeSpan.Zero)).ScheduleReminders();

        AssertQueued(pktTarget.AppointmentId, 1);
        AssertQueued(utcTarget.AppointmentId, 0);
    }

    [Fact]
    public async Task Sms_disabled_by_default_sends_nothing_and_does_not_mark_notified()
    {
        var a = AddAppointment(new DateTime(2026, 12, 29));

        var sent = await Create(smsEnabled: false).SendReminderAsync(a.AppointmentId);

        sent.Should().BeFalse();
        await _sms.DidNotReceiveWithAnyArgs().SendSmsAsync(default!);
        (await _db.Appointment.FindAsync(a.AppointmentId))!.IsNotified.Should().BeFalse();
    }

    [Fact]
    public async Task Enabled_sms_is_sent_with_reminder_text_and_appointment_is_marked_notified()
    {
        var a = AddAppointment(new DateTime(2026, 12, 29));
        _sms.SendSmsAsync(Arg.Any<PatientAppointmentSmsRequest>()).Returns(true);

        var sent = await Create(smsEnabled: true).SendReminderAsync(a.AppointmentId);

        sent.Should().BeTrue();
        await _sms.Received(1).SendSmsAsync(Arg.Is<PatientAppointmentSmsRequest>(r =>
            r.PatientMobileNumber == "03001234567"
            && r.Message!.Contains("Reminder") && r.Message.Contains("Ali Khan")
            && r.Message.Contains("29 Dec 2026") && r.Message.Contains("10:00 AM")));
        (await _db.Appointment.FindAsync(a.AppointmentId))!.IsNotified.Should().BeTrue();
    }

    [Fact] // throwing makes Hangfire retry the job
    public async Task Provider_failure_throws_and_leaves_appointment_unnotified()
    {
        var a = AddAppointment(new DateTime(2026, 12, 29));
        _sms.SendSmsAsync(Arg.Any<PatientAppointmentSmsRequest>()).Returns(false);

        var act = () => Create(smsEnabled: true).SendReminderAsync(a.AppointmentId);

        await act.Should().ThrowAsync<InvalidOperationException>();
        (await _db.Appointment.FindAsync(a.AppointmentId))!.IsNotified.Should().BeFalse();
    }

    [Fact]
    public async Task Already_notified_appointment_is_not_sent_twice()
    {
        var a = AddAppointment(new DateTime(2026, 12, 29), notified: true);

        var sent = await Create(smsEnabled: true).SendReminderAsync(a.AppointmentId);

        sent.Should().BeFalse();
        await _sms.DidNotReceiveWithAnyArgs().SendSmsAsync(default!);
    }

    [Fact]
    public async Task Missing_phone_number_or_missing_appointment_sends_nothing()
    {
        var noPhone = AddAppointment(new DateTime(2026, 12, 29), phone: "");
        var scheduler = Create(smsEnabled: true);

        (await scheduler.SendReminderAsync(noPhone.AppointmentId)).Should().BeFalse();
        (await scheduler.SendReminderAsync(Guid.NewGuid())).Should().BeFalse();
        await _sms.DidNotReceiveWithAnyArgs().SendSmsAsync(default!);
    }
}
