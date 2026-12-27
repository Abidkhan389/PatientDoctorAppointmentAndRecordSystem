using FluentValidation;
using PatientDoctor.Application.Features.DoctorCheckUpFee.Command.AddEditDoctorCheckFees;
using PatientDoctor.Application.Features.Doctor_Availability.Commands;
using PatientDoctor.Application.Features.Identity.Commands.RegisterUser;
using PatientDoctor.Application.Features.Medicine.Commands.AddEditMedicine;
using PatientDoctor.Application.Features.Medicinetype.Commands.AddEditMedicineType;
using PatientDoctor.Application.Features.Patient.Commands.AddEditPatient;

namespace PatientDoctor.Application.Features;

// Controllers send most add/edit commands to MediatR wrapped together with the caller's UserId
// (e.g. AddEditPatientWithUserId). MediatR resolves validators by the *request type*, so the
// validators written for the inner commands never ran. Each class below registers a validator
// for the wrapper type that simply delegates to the inner command's validator.

public class AddEditPatientWithUserIdValidator : AbstractValidator<AddEditPatientWithUserId>
{
    public AddEditPatientWithUserIdValidator() =>
        RuleFor(x => x.AddEditPatientObj).NotNull().SetValidator(new AddEditPatiendValidation());
}

public class AddEditMedicineWithUserIdValidator : AbstractValidator<AddEditMedicineWithUserId>
{
    public AddEditMedicineWithUserIdValidator() =>
        RuleFor(x => x.addEditMedicineObj).NotNull().SetValidator(new AddEditMedicineValidation());
}

public class AddEditMedicineTypeWithUserIdValidator : AbstractValidator<AddEditMedicineTypeWithUserId>
{
    public AddEditMedicineTypeWithUserIdValidator() =>
        RuleFor(x => x.addEditMedicineTypeObj).NotNull().SetValidator(new AddEditMedicineTypeValidation());
}

public class DoctorCheckUpFeeWithUserIdValidator : AbstractValidator<DoctorCheckUpFeeWithUserId>
{
    public DoctorCheckUpFeeWithUserIdValidator() =>
        RuleFor(x => x.addEditDoctorCheckUpFee).NotNull().SetValidator(new AddEditDoctorCheckUpFeeValidation());
}

public class AddEditDoctorAvailabilityWithUserIdValidator : AbstractValidator<AddEditDoctorAvailabilityWithUserId>
{
    public AddEditDoctorAvailabilityWithUserIdValidator() =>
        RuleFor(x => x.AddEditDoctorAvailabilityObj).NotNull().SetValidator(new AddEditDoctorAvailabilityValidation());
}

public class AddEditUserWithCreatedOrUpdatedByIdValidator : AbstractValidator<AddEditUserWithCreatedOrUpdatedById>
{
    public AddEditUserWithCreatedOrUpdatedByIdValidator() =>
        RuleFor(x => x.addEditUsermodel).NotNull().SetValidator(new RegisterUserValidation());
}
