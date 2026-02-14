using POManager.Core.Constants;
using POManager.Core.Utilities;

namespace POManager.Core.Entities;

public sealed class CompanySettings
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string CompanyName { get; set; } = DefaultValues.CompanyName;

    public string Address1 { get; set; } = DefaultValues.Address1;

    public string Address2 { get; set; } = DefaultValues.Address2;

    public string Address3 { get; set; } = DefaultValues.Address3;

    public string PostalCode { get; set; } = DefaultValues.PostalCode;

    public string? LogoPath { get; set; }

    public string UnitsCsv { get; set; } = string.Join(',', DefaultValues.DefaultUnits);

    public string ManagersCsv { get; set; } = string.Join(',', DefaultValues.DefaultManagers);

    public string DefaultFormCreator { get; set; } = DefaultValues.DefaultManagers[0];

    public string DefaultProductionManager { get; set; } = DefaultValues.DefaultManagers[1];

    public string DefaultManager { get; set; } = DefaultValues.DefaultManagers[2];

    public string? AdminPinHash { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public IReadOnlyList<string> GetUnits() => CsvParser.ToList(UnitsCsv, DefaultValues.DefaultUnits);

    public IReadOnlyList<string> GetManagers() => CsvParser.ToList(ManagersCsv, DefaultValues.DefaultManagers);
}
