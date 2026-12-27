
namespace PatientDoctor.Application.Features.Patient.Commands.AddEditPatient;
    public class AddEditPatiendValidation : AbstractValidator<AddEditPatientCommand>
    {
        public AddEditPatiendValidation()
        {
            RuleFor(c => c.FirstName)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                .MaximumLength(30).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters long.");

            RuleFor(c => c.LastName)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                .MaximumLength(30).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters long.");

            RuleFor(c => c.Gender)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                .Must(g => g is "Male" or "Female" or "Other")
                .WithMessage("{PropertyName} must be Male, Female or Other.");

            RuleFor(c => c.DoctorId)
                .NotEmpty().WithMessage("{PropertyName} is required.");

            RuleFor(c => c.Age)
                .NotEmpty().WithMessage("{PropertyName} is required.");

            RuleFor(c => c.PhoneNumber)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                .Length(11).WithMessage("{PropertyName} must be exactly {MaxLength} characters long.");

            RuleFor(c => c.City)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                 .MaximumLength(50).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(3).WithMessage("{PropertyName} must be at least {MinLength} characters long.");
            RuleFor(c => c.Cnic)
                .NotEmpty().WithMessage("{PropertyName} is required.")
                .Matches(@"^\d{5}-?\d{7}-?\d$").WithMessage("{PropertyName} must be 13 digits (dashes allowed, e.g. 35201-1234567-1).");

        }
    }

