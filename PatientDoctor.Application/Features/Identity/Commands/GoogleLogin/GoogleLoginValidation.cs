
namespace PatientDoctor.Application.Features.Identity.Commands.GoogleLogin;
public class GoogleLoginValidation : AbstractValidator<GoogleLoginCommand>
{
    public GoogleLoginValidation()
    {
        RuleFor(c => c.IdToken)
            .NotEmpty().WithMessage("{PropertyName} is Required")
            .NotNull().WithMessage("{PropertyName} is Required")
            .Must(x=> !string.IsNullOrWhiteSpace(x))
            .WithMessage("IdToken cannot be empty or whitespace");
    }
}

