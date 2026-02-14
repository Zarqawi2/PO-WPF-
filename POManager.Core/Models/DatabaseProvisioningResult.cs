namespace POManager.Core.Models;

public enum ProvisioningState
{
    Ready,
    NeedsSetup,
    Failed
}

public sealed record DatabaseProvisioningResult(
    ProvisioningState State,
    string Message,
    Exception? Exception = null)
{
    public static DatabaseProvisioningResult Ready(string message = "Database is ready.") =>
        new(ProvisioningState.Ready, message);

    public static DatabaseProvisioningResult NeedsSetup(string message) =>
        new(ProvisioningState.NeedsSetup, message);

    public static DatabaseProvisioningResult Failed(string message, Exception? exception = null) =>
        new(ProvisioningState.Failed, message, exception);
}
