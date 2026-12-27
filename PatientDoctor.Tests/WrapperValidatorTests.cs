using FluentAssertions;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using PatientDoctor.Application;
using PatientDoctor.Application.Contracts.Persistance.Patient;
using PatientDoctor.Application.Features.DoctorCheckUpFee.Command.AddEditDoctorCheckFees;
using PatientDoctor.Application.Features.Doctor_Availability.Commands;
using PatientDoctor.Application.Features.Identity.Commands.RegisterUser;
using PatientDoctor.Application.Features.Medicine.Commands.AddEditMedicine;
using PatientDoctor.Application.Features.Medicinetype.Commands.AddEditMedicineType;
using PatientDoctor.Application.Features.Patient.Commands.AddEditPatient;

namespace PatientDoctor.Tests;

/// <summary>
/// Controllers send add/edit commands to MediatR wrapped with the caller's UserId (e.g. AddEditPatientWithUserId).
/// MediatR looks validators up by the request type, so these tests use the REAL DI registration to prove the
/// inner validators now run, and use payloads shaped exactly like what the website / admin panel send.
/// </summary>
public class WrapperValidatorTests
{
    private readonly IPatientRepository _patientRepo = Substitute.For<IPatientRepository>();
    private readonly ServiceProvider _sp;

    public WrapperValidatorTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplicationServices();
        services.AddSingleton(_patientRepo);
        _sp = services.BuildServiceProvider();
    }

    private static readonly Guid User = Guid.NewGuid();

    // What the website and admin panel really post (CNIC is sent WITH dashes).
    private static AddEditPatientCommand UiPatient(string gender = "Male") => new()
    {
        FirstName = "Ali", LastName = "Khan", Gender = gender, DoctorId = Guid.NewGuid().ToString(), Age = 30,
        PhoneNumber = "03001110011", City = "Lahore", Cnic = "35201-0000001-1",
        AppoitmentDate = DateTime.Today.AddDays(3), TimeSlot = "09:00 AM"
    };

    [Theory]
    [InlineData("Male")] [InlineData("Female")] [InlineData("Other")]
    public async Task Real_ui_patient_payload_passes_through_the_pipeline(string gender)
    {
        _patientRepo.AddEditPatient(Arg.Any<AddEditPatientWithUserId>()).Returns(Substitute.For<BuildingBlocks.Common.Response.Response.IResponse>());

        var act = () => _sp.GetRequiredService<IMediator>().Send(new AddEditPatientWithUserId(UiPatient(gender), User));

        await act.Should().NotThrowAsync();
        await _patientRepo.Received(1).AddEditPatient(Arg.Any<AddEditPatientWithUserId>());
    }

    [Fact]
    public async Task Invalid_patient_gender_is_blocked_and_repository_is_not_called()
    {
        var act = () => _sp.GetRequiredService<IMediator>().Send(new AddEditPatientWithUserId(UiPatient("M"), User));

        var ex = await act.Should().ThrowAsync<ValidationException>();
        ex.Which.Errors.Should().Contain(e => e.ErrorMessage == "Gender must be Male, Female or Other.");
        await _patientRepo.DidNotReceiveWithAnyArgs().AddEditPatient(default!);
    }

    [Theory]
    [InlineData("35201-0000001-1", true)]
    [InlineData("3520100000011", true)]
    [InlineData("35201-0000001", false)]
    [InlineData("abcde-0000001-1", false)]
    [InlineData("352010000001111", false)]
    public async Task Cnic_accepts_13_digits_with_or_without_dashes(string cnic, bool valid)
    {
        var p = UiPatient(); p.Cnic = cnic;
        var result = await _sp.GetRequiredService<IValidator<AddEditPatientWithUserId>>()
            .ValidateAsync(new AddEditPatientWithUserId(p, User));

        result.Errors.Any(e => e.PropertyName.EndsWith("Cnic")).Should().Be(!valid);
    }

    [Fact]
    public async Task Medicine_from_admin_panel_without_starting_date_is_valid()
    {
        var m = new AddEditMedicineCommand
        {
            MedicineName = "Paracetamol", MedicineTypeId = Guid.NewGuid(), MedicineTypePotencyId = Guid.NewGuid(),
            ExpiryDate = DateTime.Today.AddYears(1)
        };
        var result = await _sp.GetRequiredService<IValidator<AddEditMedicineWithUserId>>().ValidateAsync(new AddEditMedicineWithUserId(m, User));
        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact]
    public async Task Medicine_with_blank_name_and_no_expiry_is_rejected()
    {
        var m = new AddEditMedicineCommand { MedicineTypeId = Guid.NewGuid(), MedicineTypePotencyId = Guid.NewGuid() };
        var result = await _sp.GetRequiredService<IValidator<AddEditMedicineWithUserId>>().ValidateAsync(new AddEditMedicineWithUserId(m, User));
        result.Errors.Should().Contain(e => e.PropertyName.EndsWith("MedicineName"));
        result.Errors.Should().Contain(e => e.PropertyName.EndsWith("ExpiryDate"));
    }

    [Fact]
    public async Task Medicine_type_blank_name_is_rejected_and_valid_name_passes()
    {
        var v = _sp.GetRequiredService<IValidator<AddEditMedicineTypeWithUserId>>();
        (await v.ValidateAsync(new AddEditMedicineTypeWithUserId(new AddEditMedicineTypeCommand { TypeName = "" }, User))).IsValid.Should().BeFalse();
        (await v.ValidateAsync(new AddEditMedicineTypeWithUserId(new AddEditMedicineTypeCommand { TypeName = "Eye Drops" }, User))).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task Doctor_fee_must_be_greater_than_300()
    {
        var v = _sp.GetRequiredService<IValidator<DoctorCheckUpFeeWithUserId>>();
        var low = new AddEditDoctorCheckUpFeeCommands { DoctorId = Guid.NewGuid().ToString(), DoctorFee = 100 };
        var ok = new AddEditDoctorCheckUpFeeCommands { DoctorId = Guid.NewGuid().ToString(), DoctorFee = 1500 };
        (await v.ValidateAsync(new DoctorCheckUpFeeWithUserId(low, User))).IsValid.Should().BeFalse();
        (await v.ValidateAsync(new DoctorCheckUpFeeWithUserId(ok, User))).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("09:00", "13:30", true)]      // <input type="time"> => 24-hour (real admin panel payload)
    [InlineData("09:00 AM", "01:30 PM", true) ]
    [InlineData("13:30", "09:00", false)]     // end before start
    [InlineData("25:00", "26:00", false)]
    [InlineData("", "10:00", false)]
    public async Task Doctor_availability_time_slots(string start, string end, bool valid)
    {
        var cmd = new AddEditDoctorAvailabilityCommands
        {
            DoctorId = Guid.NewGuid().ToString(), DayIds = new List<int> { 1, 2 },
            DoctorTimeSlots = new List<DoctorTimeSlot> { new() { StartTime = start, EndTime = end } }
        };
        var result = await _sp.GetRequiredService<IValidator<AddEditDoctorAvailabilityWithUserId>>()
            .ValidateAsync(new AddEditDoctorAvailabilityWithUserId(cmd, User));

        result.IsValid.Should().Be(valid, string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }

    private static AddEditUserCommands UiUser(string? id, string password) => new()
    {
        Id = id, Email = "doctor@example.com", FirstName = "Sara", LastName = "Ahmed", Password = password,
        MobileNumber = "03001234567", Cnic = "35202-1234567-3", City = "Karachi", RoleId = Guid.NewGuid().ToString()
    };

    [Fact]
    public async Task Creating_a_user_requires_a_strong_password()
    {
        var v = _sp.GetRequiredService<IValidator<AddEditUserWithCreatedOrUpdatedById>>();
        (await v.ValidateAsync(new AddEditUserWithCreatedOrUpdatedById(UiUser(null, ""), User))).Errors.Should().Contain(e => e.PropertyName.EndsWith("Password"));
        (await v.ValidateAsync(new AddEditUserWithCreatedOrUpdatedById(UiUser(null, "weakpass"), User))).Errors.Should().Contain(e => e.PropertyName.EndsWith("Password"));
        (await v.ValidateAsync(new AddEditUserWithCreatedOrUpdatedById(UiUser(null, "Str0ng!Pass"), User))).IsValid.Should().BeTrue();
    }

    [Fact] // the admin panel disables the password field when editing, so it is sent empty
    public async Task Editing_a_user_does_not_require_a_password()
    {
        var result = await _sp.GetRequiredService<IValidator<AddEditUserWithCreatedOrUpdatedById>>()
            .ValidateAsync(new AddEditUserWithCreatedOrUpdatedById(UiUser(Guid.NewGuid().ToString(), ""), User));

        result.IsValid.Should().BeTrue(string.Join("; ", result.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact] // regression guard: a new "...WithUserId" wrapper must not be added without a validator again
    public void Every_wrapper_request_has_a_validator()
    {
        var wrappers = typeof(ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false }
                        && (t.Name.EndsWith("WithUserId") || t.Name.EndsWith("WithCreatedOrUpdatedById"))
                        && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequest<>)))
            .ToList();
        wrappers.Should().NotBeEmpty();

        var missing = wrappers
            .Where(t => _sp.GetService(typeof(IValidator<>).MakeGenericType(t)) is null)
            .Select(t => t.Name).ToList();

        missing.Should().BeEmpty("these wrapper requests are sent by controllers but their inner validators would never run");
    }
}
