using FluentValidation;
using POManager.Core.Constants;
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

        RuleFor(x => x.FormCreator)
            .NotEmpty().WithMessage("Form Creator is required.")
            .MaximumLength(256);

        RuleFor(x => x.ProductionManager)
            .NotEmpty().WithMessage("Production Manager is required.")
            .MaximumLength(256);

        RuleFor(x => x.Manager)
            .NotEmpty().WithMessage("Manager is required.")
            .MaximumLength(256);

        RuleFor(x => x.FormStatus)
            .NotEmpty().WithMessage("Form status is required.")
            .MaximumLength(32)
            .Must(PurchaseOrderStatuses.IsValid)
            .WithMessage("Form status must be either 'In Progress' or 'Completed'.");

        RuleFor(x => x.Items)
            .NotNull();

        RuleFor(x => x.Items)
            .Must(HaveUniqueItemNames)
            .WithMessage("Item name must be unique within the form.");

        RuleForEach(x => x.Items).SetValidator(new PurchaseOrderItemValidator());
    }

    private static bool HaveUniqueItemNames(IReadOnlyCollection<PurchaseOrderItem>? items)
    {
        if (items is null || items.Count <= 1)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var key = item.ItemName?.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            if (!seen.Add(key))
            {
                return false;
            }
        }

        return true;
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
