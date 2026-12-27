
namespace PatientDoctor.Application.Features.Doctor_Availability.Commands;
public class AddEditDoctorAvailabilityValidation : AbstractValidator<AddEditDoctorAvailabilityCommands>
{
    public AddEditDoctorAvailabilityValidation()
    {
        RuleFor(x => x.DoctorId)
            .NotEmpty().WithMessage("Doctor ID is required.");

        RuleFor(x => x.DayIds)
            .Must(day => day != null && day.Count > 0)
            .WithMessage("At least one Day time slot must be provided");

        RuleFor(x => x.DoctorTimeSlots)
            .NotNull().WithMessage("Doctor time slots are required.")
            .Must(slots => slots != null && slots.Count > 0)
            .WithMessage("At least one doctor time slot must be provided.");

        RuleForEach(x => x.DoctorTimeSlots).SetValidator(new DoctorTimeSlotValidator());
    }
}

public class DoctorTimeSlotValidator : AbstractValidator<DoctorTimeSlot>
{
    // The admin panel's <input type="time"> sends 24-hour "HH:mm" (the repository stores it as-is);
    // the original 12-hour "hh:mm AM/PM" form is still accepted.
    private const string TimePattern = @"^(([01]?[0-9]|2[0-3]):[0-5][0-9]|(0?[1-9]|1[0-2]):[0-5][0-9] ?[APap][Mm])$";

    public DoctorTimeSlotValidator()
    {
        RuleFor(x => x.StartTime)
            .NotEmpty().WithMessage("Start time is required.")
            .Matches(TimePattern)
            .WithMessage("Start time must be in the format 'HH:mm' or 'hh:mm AM/PM'.");

        RuleFor(x => x.EndTime)
            .NotEmpty().WithMessage("End time is required.")
            .Matches(TimePattern)
            .WithMessage("End time must be in the format 'HH:mm' or 'hh:mm AM/PM'.");

        RuleFor(x => x)
            .Must(slot => IsValidTimeRange(slot.StartTime, slot.EndTime))
            .WithMessage("End time must be after start time.");
    }

    private bool IsValidTimeRange(string startTime, string endTime)
    {
        if (DateTime.TryParse(startTime, out DateTime start) && DateTime.TryParse(endTime, out DateTime end))
        {
            return end > start;
        }
        return false;
    }
}