namespace POManager.Core.Constants;

public static class PurchaseOrderStatuses
{
    public const string InProgress = "In Progress";

    public const string Completed = "Completed";

    public static readonly string[] All = [InProgress, Completed];

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return value.Trim().Equals(InProgress, StringComparison.OrdinalIgnoreCase) ||
               value.Trim().Equals(Completed, StringComparison.OrdinalIgnoreCase);
    }

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return InProgress;
        }

        if (value.Trim().Equals(Completed, StringComparison.OrdinalIgnoreCase))
        {
            return Completed;
        }

        return InProgress;
    }
}
