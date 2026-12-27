
namespace PatientDoctor.Application.Features.Identity.Commands.RegisterUser
{
    public class RegisterUserValidation : AbstractValidator<AddEditUserCommands>
    {
        public RegisterUserValidation()
        {
            RuleFor(c => c.FirstName)
                .NotEmpty().WithMessage("{PropertyName} is Required.")
                .NotNull()
                .MaximumLength(30).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters");

            RuleFor(c => c.LastName)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .MaximumLength(30).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters");

            RuleFor(c => c.Password)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .MaximumLength(60).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(4).WithMessage("{PropertyName} must be at least {MinLength} characters")
                .Matches(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*\W).+$")
                .WithMessage("{PropertyName} must contain at least one lowercase letter, one uppercase letter, one digit, and one special character.")
                // The admin panel disables the password field on edit, so only validate it when creating a user (no Id).
                .When(c => string.IsNullOrEmpty(c.Id));
            RuleFor(c => c.RoleId)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .WithMessage("{PropertyName} must contain at least one role.");

            //RuleFor(c => c.Email)
            //    .NotEmpty().WithMessage("{PropertyName} is Required")
            //    .NotNull()
            //    .MaximumLength(100).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
            //    .MinimumLength(10).WithMessage("{PropertyName} must be at least {MinLength} characters.")
            //    .Matches(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,4}$")
            //    .WithMessage("{PropertyName} is not in a valid email format.");

            RuleFor(c => c.Cnic)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .Matches(@"^\d{5}-?\d{7}-?\d$").WithMessage("{PropertyName} must be 13 digits (dashes allowed, e.g. 35201-1234567-1).");

            RuleFor(c => c.MobileNumber)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .Length(11).WithMessage("{PropertyName} must be exactly {MaxLength} characters.");

            RuleFor(c => c.City)
                .NotEmpty().WithMessage("{PropertyName} is Required")
                .NotNull()
                .MaximumLength(50).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters.");
            // DoctorId (string) — optional, but must be valid if provided
            RuleFor(x => x.DoctorId)
                .Must(x => string.IsNullOrWhiteSpace(x) == false)
                .When(x => x.DoctorId != null) // Only check if value is provided
                .WithMessage("DoctorId cannot be empty or whitespace.");
        }

    }

}
