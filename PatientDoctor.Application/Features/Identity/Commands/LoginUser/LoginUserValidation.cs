namespace PatientDoctor.Application.Features.Identity.Commands.LoginUser
{
    public class LoginUserValidation : AbstractValidator<LoginUserCommand>
    {
        public LoginUserValidation()
        {
            RuleFor(c => c.Email)
                .NotEmpty().WithMessage("{PropertyName} is Required.")
                .NotNull()
                .MaximumLength(100).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(10).WithMessage("{PropertyName} must be at least {MinLength} characters.")
                .Matches(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,4}$")
                .WithMessage("{PropertyName} is not in a valid email format.");
            RuleFor(c => c.Password)
                .NotEmpty().WithMessage("{PropertyName} is Required.")
                .NotNull()
                .MaximumLength(60).WithMessage("{PropertyName} must not exceed {MaxLength} characters.")
                .MinimumLength(4).WithMessage("{PropertyName} must be at least {MinLength} characters")
                .Matches(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*\W).+$")
                .WithMessage("{PropertyName} must contain at least one lowercase letter, one uppercase letter, one digit, and one special character.");

        }
    }
}
