using FluentValidation;
using POManager.Core.Entities;

namespace POManager.Core.Validation;

public sealed class PurchaseOrderValidator : AbstractValidator<PurchaseOrder>
{
    public PurchaseOrderValidator()
    {
        RuleFor(x => x.FormNo)
            .NotEmpty().WithMessage("Form No is required.")
            .MaximumLength(64);

        RuleFor(x => x.ToName)
            .NotEmpty().WithMessage("To is required.")
            .MaximumLength(256);

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("At least one item is required.");

        RuleForEach(x => x.Items).SetValidator(new PurchaseOrderItemValidator());
    }
}

public sealed class PurchaseOrderItemValidator : AbstractValidator<PurchaseOrderItem>
{
    public PurchaseOrderItemValidator()
    {
        RuleFor(x => x.LineNo)
            .GreaterThan(0);

        RuleFor(x => x.ItemName)
            .NotEmpty().WithMessage("Item name is required.")
            .MaximumLength(512);

        RuleFor(x => x.Qty)
            .GreaterThanOrEqualTo(1).WithMessage("Qty must be greater than or equal to 1.");

        RuleFor(x => x.Unit)
            .NotEmpty().WithMessage("Unit is required.")
            .MaximumLength(32);
    }
}
