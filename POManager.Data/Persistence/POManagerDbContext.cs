using Microsoft.EntityFrameworkCore;
using POManager.Core.Constants;
using POManager.Core.Entities;

namespace POManager.Data.Persistence;

public sealed class POManagerDbContext(DbContextOptions<POManagerDbContext> options) : DbContext(options)
{
    public DbSet<CompanySettings> CompaniesSettings => Set<CompanySettings>();

    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();

    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CompanySettings>(entity =>
        {
            entity.ToTable("companies_settings");

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.CompanyName).HasColumnName("company_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address1).HasColumnName("address1").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address2).HasColumnName("address2").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address3).HasColumnName("address3").HasMaxLength(256).IsRequired();
            entity.Property(x => x.PostalCode).HasColumnName("postal_code").HasMaxLength(64).IsRequired();
            entity.Property(x => x.LogoPath).HasColumnName("logo_path").HasMaxLength(1024);
            entity.Property(x => x.UnitsCsv).HasColumnName("units_csv").HasMaxLength(512).IsRequired();
            entity.Property(x => x.ManagersCsv).HasColumnName("managers_csv").HasMaxLength(1024).IsRequired();
            entity.Property(x => x.DefaultFormCreator).HasColumnName("default_form_creator").HasMaxLength(256).IsRequired();
            entity.Property(x => x.DefaultProductionManager).HasColumnName("default_production_manager").HasMaxLength(256).IsRequired();
            entity.Property(x => x.DefaultManager).HasColumnName("default_manager").HasMaxLength(256).IsRequired();
            entity.Property(x => x.AdminPinHash).HasColumnName("admin_pin_hash").HasMaxLength(256);
            entity.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();
        });

        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable(
                "purchase_orders",
                table =>
                {
                    table.HasCheckConstraint("ck_purchase_orders_form_no_not_empty", "length(trim(form_no)) > 0");
                    table.HasCheckConstraint("ck_purchase_orders_to_name_not_empty", "length(trim(to_name)) > 0");
                    table.HasCheckConstraint("ck_purchase_orders_form_status_valid", "form_status in ('In Progress', 'Completed')");
                });

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.FormNo).HasColumnName("form_no").HasMaxLength(64).IsRequired();
            entity.Property(x => x.PoDate).HasColumnName("po_date").HasColumnType("date").IsRequired();
            entity.Property(x => x.ToName).HasColumnName("to_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.CompanyName).HasColumnName("company_name").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address1).HasColumnName("address1").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address2).HasColumnName("address2").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address3).HasColumnName("address3").HasMaxLength(256).IsRequired();
            entity.Property(x => x.PostalCode).HasColumnName("postal_code").HasMaxLength(64).IsRequired();
            entity.Property(x => x.FormCreator).HasColumnName("form_creator").HasMaxLength(256).IsRequired();
            entity.Property(x => x.ProductionManager).HasColumnName("production_manager").HasMaxLength(256).IsRequired();
            entity.Property(x => x.SecondProductionManager).HasColumnName("second_production_manager").HasMaxLength(256).IsRequired();
            entity.Property(x => x.Manager).HasColumnName("manager").HasMaxLength(256).IsRequired();
            entity.Property(x => x.FormStatus)
                .HasColumnName("form_status")
                .HasMaxLength(32)
                .HasDefaultValue(PurchaseOrderStatuses.InProgress)
                .IsRequired();
            entity.Property(x => x.CreatedAtUtc).HasColumnName("created_at").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property(x => x.UpdatedAtUtc).HasColumnName("updated_at").HasColumnType("timestamp with time zone").IsRequired();

            entity.HasIndex(x => x.FormNo).HasDatabaseName("ix_purchase_orders_form_no");
            entity.HasIndex(x => x.FormNo).IsUnique().HasDatabaseName("ux_purchase_orders_form_no");

            entity.HasMany(x => x.Items)
                .WithOne(x => x.PurchaseOrder)
                .HasForeignKey(x => x.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseOrderItem>(entity =>
        {
            entity.ToTable(
                "purchase_order_items",
                table =>
                {
                    table.HasCheckConstraint("ck_purchase_order_items_item_name_not_empty", "length(trim(item_name)) > 0");
                    table.HasCheckConstraint("ck_purchase_order_items_unit_not_empty", "length(trim(unit)) > 0");
                    table.HasCheckConstraint("ck_purchase_order_items_qty_positive", "qty >= 1");
                });

            entity.HasKey(x => x.Id);

            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.PurchaseOrderId).HasColumnName("po_id").IsRequired();
            entity.Property(x => x.LineNo).HasColumnName("line_no").IsRequired();
            entity.Property(x => x.ModelNo).HasColumnName("model_no").HasMaxLength(256);
            entity.Property(x => x.ItemName).HasColumnName("item_name").HasMaxLength(512).IsRequired();
            entity.Property(x => x.Qty).HasColumnName("qty").IsRequired();
            entity.Property(x => x.Unit).HasColumnName("unit").HasMaxLength(32).IsRequired();
            entity.Property(x => x.PlanNumber).HasColumnName("plan_number").HasMaxLength(256);

            entity.HasIndex(x => x.PurchaseOrderId).HasDatabaseName("ix_purchase_order_items_po_id");
            entity.HasIndex(x => new { x.PurchaseOrderId, x.LineNo }).IsUnique().HasDatabaseName("ux_purchase_order_items_po_line_no");
        });
    }
}
