using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using POManager.Core.Abstractions;
using POManager.Core.Constants;
using POManager.Core.Entities;
using POManager.Core.Models;
using POManager.Data.Persistence;

namespace POManager.Data.Services;

public sealed class PurchaseOrderService(
    IDbContextFactory<POManagerDbContext> dbContextFactory,
    IValidator<PurchaseOrder> validator,
    ILogger<PurchaseOrderService> logger) : IPurchaseOrderService
{
    public async Task<string> GenerateNextFormNoAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var yearToken = date.ToString("yy");
        var suffix = "/" + yearToken;

        var existingForYear = await db.PurchaseOrders
            .AsNoTracking()
            .Where(x => x.FormNo.EndsWith(suffix))
            .Select(x => x.FormNo)
            .ToListAsync(cancellationToken);

        var maxCounter = 0;
        foreach (var formNo in existingForYear)
        {
            if (TryParseAnnualFormNo(formNo, yearToken, out var counter))
            {
                maxCounter = Math.Max(maxCounter, counter);
            }
        }

        return $"A{maxCounter + 1:00}/{yearToken}";
    }

    public async Task<string?> GetMostRecentFormNoAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.PurchaseOrders
            .AsNoTracking()
            .OrderByDescending(x => x.UpdatedAtUtc)
            .Select(x => x.FormNo)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<PurchaseOrder?> GetMostRecentAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var recentOrder = await db.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Items)
            .OrderByDescending(x => x.UpdatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (recentOrder is null)
        {
            return null;
        }

        recentOrder.Items = recentOrder.Items
            .OrderBy(x => x.LineNo)
            .ToList();

        return recentOrder;
    }

    public async Task<IReadOnlyList<PurchaseOrderListItem>> SearchAsync(string? query, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var orders = db.PurchaseOrders.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = $"%{query.Trim()}%";
            orders = orders.Where(x =>
                EF.Functions.ILike(x.FormNo, term) ||
                EF.Functions.ILike(x.FormStatus, term) ||
                EF.Functions.ILike(x.ToName, term) ||
                EF.Functions.ILike(x.CompanyName, term));
        }

        return await orders
            .OrderByDescending(x => x.UpdatedAtUtc)
            .Select(x => new PurchaseOrderListItem(
                x.Id,
                x.FormNo,
                x.FormStatus,
                x.ToName,
                x.PoDate,
                x.CompanyName,
                x.Items.Count,
                x.UpdatedAtUtc))
            .Take(300)
            .ToListAsync(cancellationToken);
    }

    public async Task<PurchaseOrder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var order = await db.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (order is null)
        {
            return null;
        }

        order.Items = order.Items.OrderBy(x => x.LineNo).ToList();
        return order;
    }

    public async Task<PurchaseOrder?> GetByFormNoAsync(string formNo, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(formNo))
        {
            return null;
        }

        var normalized = formNo.Trim().ToUpperInvariant();

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var order = await db.PurchaseOrders
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.FormNo.ToUpper() == normalized, cancellationToken);

        if (order is null)
        {
            return null;
        }

        order.Items = order.Items.OrderBy(x => x.LineNo).ToList();
        return order;
    }

    public async Task<OperationResult<PurchaseOrder>> SaveAsync(
        PurchaseOrder order,
        bool saveAsNew,
        CancellationToken cancellationToken = default)
    {
        Normalize(order, saveAsNew);

        var validation = await validator.ValidateAsync(order, cancellationToken);
        if (!validation.IsValid)
        {
            var message = string.Join(Environment.NewLine, validation.Errors.Select(x => x.ErrorMessage));
            return OperationResult<PurchaseOrder>.Failure(message);
        }

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var orderIdToExclude = saveAsNew ? Guid.Empty : order.Id;
        var duplicateFormNoExists = await IsFormNoAlreadyUsedAsync(db, order.FormNo, orderIdToExclude, cancellationToken);
        if (duplicateFormNoExists)
        {
            return OperationResult<PurchaseOrder>.Failure("Form No already exists. Please use a unique form number.");
        }

        try
        {
            if (saveAsNew)
            {
                order.Id = Guid.NewGuid();
                order.CreatedAtUtc = DateTime.UtcNow;
                order.UpdatedAtUtc = order.CreatedAtUtc;
                var newItems = order.Items.ToList();
                order.Items = [];
                db.PurchaseOrders.Add(order);
                AddItems(db, order.Id, newItems);
            }
            else
            {
                var existing = await db.PurchaseOrders
                    .FirstOrDefaultAsync(x => x.Id == order.Id, cancellationToken);

                if (existing is null)
                {
                    order.CreatedAtUtc = DateTime.UtcNow;
                    order.UpdatedAtUtc = order.CreatedAtUtc;
                    var newItems = order.Items.ToList();
                    order.Items = [];
                    db.PurchaseOrders.Add(order);
                    AddItems(db, order.Id, newItems);
                }
                else
                {
                    ApplyExisting(existing, order);
                    await db.PurchaseOrderItems
                        .Where(x => x.PurchaseOrderId == existing.Id)
                        .ExecuteDeleteAsync(cancellationToken);

                    AddItems(db, existing.Id, order.Items);
                }
            }

            await db.SaveChangesAsync(cancellationToken);

            var saved = await db.PurchaseOrders
                .AsNoTracking()
                .Include(x => x.Items)
                .FirstAsync(x => x.Id == order.Id, cancellationToken);

            saved.Items = saved.Items.OrderBy(x => x.LineNo).ToList();

            return OperationResult<PurchaseOrder>.Success(saved, "Purchase order saved.");
        }
        catch (DbUpdateException ex) when (TryIsFormNoUniqueViolation(ex))
        {
            return OperationResult<PurchaseOrder>.Failure("Form No already exists. Please use a unique form number.");
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(ex, "Save concurrency conflict for purchase order {FormNo} ({Id})", order.FormNo, order.Id);
            return OperationResult<PurchaseOrder>.Failure("Save conflict detected. Please reopen this PO from Saved POs and save again.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to save purchase order {FormNo}", order.FormNo);
            return OperationResult<PurchaseOrder>.Failure("Unable to save purchase order. Check logs for details.");
        }
    }

    public async Task<OperationResult> UpdateFormStatusAsync(
        Guid id,
        string formStatus,
        CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
        {
            return OperationResult.Failure("Invalid purchase order id.");
        }

        var normalizedStatus = PurchaseOrderStatuses.Normalize(formStatus);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var updatedRows = await db.PurchaseOrders
            .Where(x => x.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(x => x.FormStatus, normalizedStatus)
                    .SetProperty(x => x.UpdatedAtUtc, DateTime.UtcNow),
                cancellationToken);

        return updatedRows == 0
            ? OperationResult.Failure("Purchase order not found.")
            : OperationResult.Success("Form status updated.");
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var existing = await db.PurchaseOrders.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (existing is null)
        {
            return OperationResult.Failure("Purchase order not found.");
        }

        db.PurchaseOrders.Remove(existing);
        await db.SaveChangesAsync(cancellationToken);

        return OperationResult.Success("Purchase order deleted.");
    }

    private static void Normalize(PurchaseOrder order, bool saveAsNew)
    {
        order.FormNo = order.FormNo.Trim();
        order.ToName = order.ToName.Trim();
        order.CompanyName = order.CompanyName.Trim();
        order.Address1 = order.Address1.Trim();
        order.Address2 = order.Address2.Trim();
        order.Address3 = order.Address3.Trim();
        order.PostalCode = order.PostalCode.Trim();
        order.FormCreator = order.FormCreator.Trim();
        order.ProductionManager = order.ProductionManager.Trim();
        order.SecondProductionManager = order.SecondProductionManager.Trim();
        order.Manager = order.Manager.Trim();
        order.FormStatus = PurchaseOrderStatuses.Normalize(order.FormStatus);
        if (string.IsNullOrWhiteSpace(order.SecondProductionManager))
        {
            order.SecondProductionManager = order.ProductionManager;
        }

        if (order.Id == Guid.Empty || saveAsNew)
        {
            order.Id = Guid.NewGuid();
        }

        var now = DateTime.UtcNow;
        order.UpdatedAtUtc = now;
        if (order.CreatedAtUtc == default)
        {
            order.CreatedAtUtc = now;
        }

        var normalizedItems = order.Items
            .OrderBy(x => x.LineNo)
            .ThenBy(x => x.Id)
            .ToList();

        for (var i = 0; i < normalizedItems.Count; i++)
        {
            var item = normalizedItems[i];
            item.LineNo = i + 1;
            item.ItemName = item.ItemName.Trim();
            item.ModelNo = string.IsNullOrWhiteSpace(item.ModelNo) ? null : item.ModelNo.Trim();
            item.PlanNumber = string.IsNullOrWhiteSpace(item.PlanNumber) ? null : item.PlanNumber.Trim();
            item.Unit = item.Unit.Trim().ToUpperInvariant();

            if (item.Id == Guid.Empty || saveAsNew)
            {
                item.Id = Guid.NewGuid();
            }

            item.PurchaseOrderId = order.Id;
        }

        order.Items = normalizedItems;
    }

    private static void ApplyExisting(PurchaseOrder existing, PurchaseOrder incoming)
    {
        existing.FormNo = incoming.FormNo;
        existing.PoDate = incoming.PoDate;
        existing.ToName = incoming.ToName;
        existing.CompanyName = incoming.CompanyName;
        existing.Address1 = incoming.Address1;
        existing.Address2 = incoming.Address2;
        existing.Address3 = incoming.Address3;
        existing.PostalCode = incoming.PostalCode;
        existing.FormCreator = incoming.FormCreator;
        existing.ProductionManager = incoming.ProductionManager;
        existing.SecondProductionManager = incoming.SecondProductionManager;
        existing.Manager = incoming.Manager;
        existing.FormStatus = PurchaseOrderStatuses.Normalize(incoming.FormStatus);
        existing.UpdatedAtUtc = DateTime.UtcNow;
    }

    private static bool TryIsFormNoUniqueViolation(DbUpdateException exception)
    {
        if (exception.InnerException is not PostgresException postgresException)
        {
            return false;
        }

        return postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
               string.Equals(postgresException.ConstraintName, "ux_purchase_orders_form_no", StringComparison.OrdinalIgnoreCase);
    }

    private static Task<bool> IsFormNoAlreadyUsedAsync(
        POManagerDbContext db,
        string formNo,
        Guid orderIdToExclude,
        CancellationToken cancellationToken)
    {
        var normalizedFormNo = formNo.Trim().ToUpperInvariant();

        var query = db.PurchaseOrders
            .AsNoTracking()
            .Where(x => x.FormNo.ToUpper() == normalizedFormNo);

        if (orderIdToExclude != Guid.Empty)
        {
            query = query.Where(x => x.Id != orderIdToExclude);
        }

        return query.AnyAsync(cancellationToken);
    }

    private static void AddItems(POManagerDbContext db, Guid purchaseOrderId, IEnumerable<PurchaseOrderItem> items)
    {
        var orderedItems = items
            .OrderBy(x => x.LineNo)
            .ThenBy(x => x.Id)
            .ToList();

        for (var i = 0; i < orderedItems.Count; i++)
        {
            var source = orderedItems[i];
            db.PurchaseOrderItems.Add(new PurchaseOrderItem
            {
                Id = Guid.NewGuid(),
                PurchaseOrderId = purchaseOrderId,
                LineNo = i + 1,
                ModelNo = source.ModelNo,
                ItemName = source.ItemName,
                Qty = source.Qty,
                Unit = source.Unit,
                PlanNumber = source.PlanNumber
            });
        }
    }

    private static bool TryParseAnnualFormNo(string? formNo, string yearToken, out int counter)
    {
        counter = 0;
        if (string.IsNullOrWhiteSpace(formNo))
        {
            return false;
        }

        var normalized = formNo.Trim().ToUpperInvariant();
        var expectedSuffix = "/" + yearToken;
        if (!normalized.EndsWith(expectedSuffix, StringComparison.Ordinal))
        {
            return false;
        }

        var slashIndex = normalized.LastIndexOf('/');
        if (slashIndex <= 1)
        {
            return false;
        }

        var prefix = normalized[..slashIndex];
        if (!prefix.StartsWith('A'))
        {
            return false;
        }

        var numberPart = prefix[1..];
        if (numberPart.Length == 0 || numberPart.Any(ch => !char.IsDigit(ch)))
        {
            return false;
        }

        if (!int.TryParse(numberPart, out counter))
        {
            return false;
        }

        return counter > 0;
    }
}
