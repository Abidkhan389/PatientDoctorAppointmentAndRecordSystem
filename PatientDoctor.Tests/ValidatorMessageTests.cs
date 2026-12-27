using System.Text.RegularExpressions;
using FluentAssertions;
using FluentValidation;
using PatientDoctor.Application.Features.Identity.Commands.LoginUser;
using PatientDoctor.Application.Features.Medicine.Commands.AddEditMedicine;
using PatientDoctor.Application.Features.Patient.Commands.AddEditPatient;

namespace PatientDoctor.Tests;

public class ValidatorMessageTests
{
    // Placeholders FluentValidation itself knows how to fill in.
    private static readonly HashSet<string> KnownPlaceholders = new()
    {
        "PropertyName", "PropertyValue", "PropertyPath", "MaxLength", "MinLength", "TotalLength",
        "ComparisonValue", "ComparisonProperty", "From", "To", "CollectionIndex", "ExpectedPrecision",
        "ExpectedScale", "Digits", "ActualDigits", "RegularExpression", "ComparisonProperty"
    };

    private static IEnumerable<IValidator> AllApplicationValidators() =>
        typeof(PatientDoctor.Application.ApplicationServiceRegistration).Assembly.GetTypes()
            .Where(t => !t.IsAbstract && typeof(IValidator).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => (IValidator)Activator.CreateInstance(t)!);

    [Fact]
    public void Every_validator_message_only_uses_placeholders_FluentValidation_can_fill_in()
    {
        var validators = AllApplicationValidators().ToList();
        validators.Should().HaveCountGreaterThan(10, "validators must be discovered for this test to mean anything");

        var offenders = new List<string>();
        foreach (var validator in validators)
        {
            var descriptor = validator.CreateDescriptor();
            foreach (var member in descriptor.GetMembersWithValidators())
                foreach (var (_, options) in descriptor.GetValidatorsForMember(member.Key))
                {
                    var message = options.GetUnformattedErrorMessage();
                    if (string.IsNullOrEmpty(message)) continue;
                    foreach (Match m in Regex.Matches(message, @"\{([^}:]+)(?::[^}]*)?\}"))
                        if (!KnownPlaceholders.Contains(m.Groups[1].Value))
                            offenders.Add($"{validator.GetType().Name}.{member.Key}: \"{message}\"");
                }
        }

        offenders.Should().BeEmpty("unknown placeholders like {Email} are shown to the client as literal text");
    }

    [Fact]
    public async Task Login_errors_name_the_right_field_use_real_numbers_and_have_no_braces()
    {
        var result = await new LoginUserValidation().ValidateAsync(new LoginUserCommand { Email = "abc", Password = "abc" });

        result.Errors.Should().NotBeEmpty();
        result.Errors.Select(e => e.ErrorMessage).Should().OnlyContain(m => !m.Contains('{') && !m.Contains('}'));
        result.Errors.Single(e => e.PropertyName == "Email" && e.ErrorMessage.Contains("at least"))
            .ErrorMessage.Should().Be("Email must be at least 10 characters.");
        result.Errors.Single(e => e.PropertyName == "Password" && e.ErrorMessage.Contains("at least 4"))
            .ErrorMessage.Should().Be("Password must be at least 4 characters");
    }

    [Fact] // the "required" message of the Password rule used to say "{Email} is Required"
    public async Task Empty_password_message_talks_about_password_not_email()
    {
        var result = await new LoginUserValidation().ValidateAsync(
            new LoginUserCommand { Email = "someone@example.com", Password = "" });

        result.Errors.Where(e => e.PropertyName == "Password")
            .Should().Contain(e => e.ErrorMessage == "Password is Required.");
        result.Errors.Should().NotContain(e => e.ErrorMessage.Contains("Email"));
    }

    [Fact]
    public async Task Too_long_password_message_shows_the_real_limit()
    {
        var result = await new LoginUserValidation().ValidateAsync(
            new LoginUserCommand { Email = "someone@example.com", Password = new string('a', 61) + "A1!" });

        result.Errors.Should().Contain(e => e.ErrorMessage == "Password must not exceed 60 characters.");
    }

    [Theory] // the DB holds "Male" (4 chars) and the UI sends Male/Female/Other; old rule demanded exactly 6 chars
    [InlineData("Male")]
    [InlineData("Female")]
    [InlineData("Other")]
    public async Task Patient_gender_values_sent_by_the_UI_are_accepted(string gender)
    {
        var result = await new AddEditPatiendValidation().ValidateAsync(new AddEditPatientCommand { Gender = gender });

        result.Errors.Should().NotContain(e => e.PropertyName == "Gender");
    }

    [Theory]
    [InlineData("M")]
    [InlineData("unknown")]
    [InlineData("")]
    public async Task Invalid_patient_gender_is_rejected_with_a_readable_message(string gender)
    {
        var result = await new AddEditPatiendValidation().ValidateAsync(new AddEditPatientCommand { Gender = gender });

        var errors = result.Errors.Where(e => e.PropertyName == "Gender").ToList();
        errors.Should().NotBeEmpty();
        errors.Select(e => e.ErrorMessage).Should().OnlyContain(m => m.StartsWith("Gender") && !m.Contains('{'));
    }

    [Fact] // old message said "must not exceed 100 characters" while the rule is MaximumLength(30)
    public async Task Medicine_name_message_matches_the_actual_limit()
    {
        var result = await new AddEditMedicineValidation().ValidateAsync(
            new AddEditMedicineCommand { MedicineName = new string('a', 31) });

        result.Errors.Should().Contain(e => e.ErrorMessage == "Medicine Name must not exceed 30 characters.");
    }

    [Fact] // old message said "FirstName ... 30" on the City rule which is MaximumLength(50)
    public async Task Patient_city_message_matches_the_actual_limit_and_field()
    {
        var result = await new AddEditPatiendValidation().ValidateAsync(
            new AddEditPatientCommand { City = new string('a', 51) });

        result.Errors.Should().Contain(e => e.PropertyName == "City"
                                            && e.ErrorMessage == "City must not exceed 50 characters.");
    }
}
