using Core.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Infrastructure.Data
{
    public class DataContext : DbContext
    {
        public DataContext(DbContextOptions<DataContext> options)
       : base(options)
        {
        }

        // Organization & Security
        public DbSet<Division> Divisions { get; set; }
        public DbSet<Depot> Depots { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<UserOrganizationMapping> UserOrganizationMappings { get; set; }
        public DbSet<UserPhoto> UserPhotos { get; set; }
        public DbSet<UserPreferences> UserPreferences { get; set; }

        // Inventory
        public DbSet<PartCategory> PartCategories { get; set; }
        public DbSet<Part> Parts { get; set; }

        // Purchase Request
        public DbSet<PurchaseRequest> PurchaseRequests { get; set; }
        public DbSet<PurchaseRequestItem> PurchaseRequestItems { get; set; }

        // Purchase Order
        public DbSet<PurchaseOrder> PurchaseOrders { get; set; }
        public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; }

        // GRN (Goods Receipt)
        public DbSet<GoodsReceiptNote> GoodsReceiptNotes { get; set; }
        public DbSet<GoodsReceiptItem> GoodsReceiptItems { get; set; }

        // Stock
        public DbSet<StockLedger> StockLedgers { get; set; }
        public DbSet<StockLedgerHistory> StockLedgerHistories { get; set; }

        // Tyre
        public DbSet<Tyre> Tyres { get; set; }
        public DbSet<TyreInstallation> TyreInstallations { get; set; }

        // Authentication
        public DbSet<RefreshToken> RefreshTokens { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            foreach (var property in modelBuilder.Model
                .GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => p.ClrType == typeof(decimal)))
                {
                    property.SetPrecision(18);
                    property.SetScale(2);
                }

            base.OnModelCreating(modelBuilder);

            // Document numbers come from these. Declared on the model so a
            // migration creates them; read with nextval rather than used as a
            // column default, because the number is wanted before the row is
            // written.
            //
            // Guarded by provider for the same reason the xmin token below is:
            // SQLite has no sequences and does not quietly ignore them — it throws
            // from EnsureCreated, which would take out every test fixture. The
            // generator falls back to the date-and-random scheme there.
            if (Database.IsNpgsql())
            {
                modelBuilder.HasSequence<long>("purchase_request_number_seq").StartsAt(1);
                modelBuilder.HasSequence<long>("purchase_order_number_seq").StartsAt(1);
                modelBuilder.HasSequence<long>("goods_receipt_number_seq").StartsAt(1);
            }

            ConfigureOrganization(modelBuilder);
            ConfigureInventory(modelBuilder);
            ConfigurePurchase(modelBuilder);
            ConfigureStock(modelBuilder);
            ConfigureTyre(modelBuilder);
            ConfigureAuth(modelBuilder);
        }

        private void ConfigureOrganization(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Division>(entity =>
            {
                entity.ToTable("Divisions");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Code).IsRequired().HasMaxLength(20);
                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);

                entity.HasIndex(x => x.Code).IsUnique();
            });

            modelBuilder.Entity<Depot>(entity =>
            {
                entity.ToTable("Depots");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Code).IsRequired().HasMaxLength(20);
                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);

                entity.HasOne(x => x.Division)
                      .WithMany(x => x.Depots)
                      .HasForeignKey(x => x.DivisionId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.DivisionId, x.Code }).IsUnique();
            });

            modelBuilder.Entity<Role>(entity =>
            {
                entity.ToTable("Roles");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Name).IsRequired().HasMaxLength(50);

                entity.HasIndex(x => x.Name).IsUnique();
            });

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.UserName).IsRequired().HasMaxLength(100);
                entity.Property(x => x.Email).IsRequired().HasMaxLength(150);
                entity.Property(x => x.PhoneNumber).HasMaxLength(30);

                entity.HasIndex(x => x.Email).IsUnique();
            });

            modelBuilder.Entity<UserPhoto>(entity =>
            {
                entity.ToTable("UserPhotos");

                // The foreign key is the primary key: at most one photo per user,
                // stated by the schema rather than by a rule somewhere in a service.
                entity.HasKey(x => x.UserId);

                entity.HasOne(x => x.User)
                      .WithOne(x => x.Photo)
                      .HasForeignKey<UserPhoto>(x => x.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.Property(x => x.Content).IsRequired();
                entity.Property(x => x.ContentType).IsRequired().HasMaxLength(50);
            });

            modelBuilder.Entity<UserPreferences>(entity =>
            {
                entity.ToTable("UserPreferences");

                entity.HasKey(x => x.UserId);

                entity.HasOne(x => x.User)
                      .WithOne(x => x.Preferences)
                      .HasForeignKey<UserPreferences>(x => x.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.Property(x => x.Theme).IsRequired().HasMaxLength(20);

                // Restrict, not Cascade: deleting a depot must not quietly delete
                // somebody's settings, and the preference is only a default anyway.
                entity.HasOne<Depot>()
                      .WithMany()
                      .HasForeignKey(x => x.DefaultDepotId)
                      .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<UserOrganizationMapping>(entity =>
            {
                entity.ToTable("UserOrganizationMappings");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.User)
                      .WithMany(x => x.OrganizationMappings)
                      .HasForeignKey(x => x.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Role)
                      .WithMany(x => x.UserMappings)
                      .HasForeignKey(x => x.RoleId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Division)
                      .WithMany(x => x.UserMappings)
                      .HasForeignKey(x => x.DivisionId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Depot)
                      .WithMany(x => x.UserMappings)
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.UserId, x.RoleId, x.DivisionId, x.DepotId })
                      .IsUnique();
            });
        }

        private void ConfigureInventory(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PartCategory>(entity =>
            {
                entity.ToTable("PartCategories");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.Name).IsRequired().HasMaxLength(100);

                entity.HasOne(x => x.ParentCategory)
                      .WithMany(x => x.ChildCategories)
                      .HasForeignKey(x => x.ParentCategoryId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.ParentCategoryId, x.Name }).IsUnique();
            });

            modelBuilder.Entity<Part>(entity =>
            {
                entity.ToTable("Parts");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.PartCode).IsRequired().HasMaxLength(50);
                entity.Property(x => x.PartName).IsRequired().HasMaxLength(150);
                entity.Property(x => x.Unit).IsRequired().HasMaxLength(20);

                entity.HasOne(x => x.Category)
                      .WithMany(x => x.Parts)
                      .HasForeignKey(x => x.CategoryId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.PartCode).IsUnique();
                entity.HasIndex(x => x.CategoryId);

                // The parts list sorts by name, and the low-stock dashboard tile
                // filters on a reorder level being set.
                entity.HasIndex(x => x.PartName);
                entity.HasIndex(x => x.ReorderLevel);
            });
        }

        private void ConfigurePurchase(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PurchaseRequest>(entity =>
            {
                entity.ToTable("PurchaseRequests");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.RequestNumber).IsRequired().HasMaxLength(50);

                // Status is the PurchaseRequestStatus enum, stored as int. The
                // HasMaxLength(30) that used to sit here was a leftover from when
                // this was a string, and left the model claiming a length for an
                // integer column — which is what made the schema drift invisible.
                entity.Property(x => x.Status).IsRequired();

                // Worklist queries filter by depot and status together.
                entity.HasIndex(x => new { x.DepotId, x.Status });

                entity.HasOne(x => x.Depot)
                      .WithMany()
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.RequestedByUser)
                      .WithMany()
                      .HasForeignKey(x => x.RequestedByUserId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.ApprovedByUser)
                      .WithMany()
                      .HasForeignKey(x => x.ApprovedByUserId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.RejectionReason).HasMaxLength(500);

                entity.HasIndex(x => x.RequestNumber).IsUnique();

                // Every list screen orders by CreatedAt descending.
                entity.HasIndex(x => x.CreatedAt);
            });

            modelBuilder.Entity<PurchaseRequestItem>(entity =>
            {
                entity.ToTable("PurchaseRequestItems");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.PurchaseRequest)
                      .WithMany(x => x.Items)
                      .HasForeignKey(x => x.PurchaseRequestId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Part)
                      .WithMany(x => x.PurchaseRequestItems)
                      .HasForeignKey(x => x.PartId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.PurchaseRequestId, x.PartId }).IsUnique();
            });

            ConfigurePurchaseOrderAndReceipt(modelBuilder);
        }

        /// <summary>
        /// PurchaseOrder, GoodsReceiptNote and their lines had no configuration at
        /// all — they fell back to conventions, so the document numbers were not
        /// unique, no lengths were constrained, and delete behaviour was whatever
        /// EF inferred. Two of the most important tables in the system were the
        /// least constrained.
        /// </summary>
        private void ConfigurePurchaseOrderAndReceipt(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<PurchaseOrder>(entity =>
            {
                entity.ToTable("PurchaseOrders");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.OrderNumber).IsRequired().HasMaxLength(50);

                entity.HasOne(x => x.PurchaseRequest)
                      .WithMany()
                      .HasForeignKey(x => x.PurchaseRequestId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.OrderNumber).IsUnique();
                entity.HasIndex(x => x.PurchaseRequestId);
                entity.HasIndex(x => x.CreatedAt);
            });

            modelBuilder.Entity<PurchaseOrderItem>(entity =>
            {
                entity.ToTable("PurchaseOrderItems");
                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.PurchaseOrder)
                      .WithMany(x => x.Items)
                      .HasForeignKey(x => x.PurchaseOrderId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Part)
                      .WithMany(x => x.PurchaseOrderItems)
                      .HasForeignKey(x => x.PartId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.PurchaseOrderId, x.PartId }).IsUnique();
            });

            modelBuilder.Entity<GoodsReceiptNote>(entity =>
            {
                entity.ToTable("GoodsReceiptNotes");
                entity.HasKey(x => x.Id);

                entity.Property(x => x.GrnNumber).IsRequired().HasMaxLength(50);
                entity.Property(x => x.IdempotencyKey).HasMaxLength(64);

                entity.HasOne(x => x.PurchaseOrder)
                      .WithMany(x => x.GoodsReceipts)
                      .HasForeignKey(x => x.PurchaseOrderId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Depot)
                      .WithMany()
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.GrnNumber).IsUnique();
                entity.HasIndex(x => x.PurchaseOrderId);

                // Backs the "receipts this week" dashboard counter.
                entity.HasIndex(x => x.ReceivedDate);

                // Filtered unique index: only rows that opted into idempotency are
                // constrained, so the many nulls do not collide with one another.
                entity.HasIndex(x => x.IdempotencyKey)
                      .IsUnique()
                      .HasFilter("\"IdempotencyKey\" IS NOT NULL");
            });

            modelBuilder.Entity<GoodsReceiptItem>(entity =>
            {
                entity.ToTable("GoodsReceiptItems");
                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.GoodsReceiptNote)
                      .WithMany(x => x.Items)
                      .HasForeignKey(x => x.GoodsReceiptNoteId)
                      .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(x => x.Part)
                      .WithMany(x => x.GoodsReceiptItems)
                      .HasForeignKey(x => x.PartId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.GoodsReceiptNoteId, x.PartId }).IsUnique();

                // Drives the received-versus-ordered check on every receipt.
                entity.HasIndex(x => x.PartId);
            });
        }

        private void ConfigureStock(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StockLedger>(entity =>
            {
                entity.ToTable("StockLedgers");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.Depot)
                      .WithMany(x => x.StockLedgers)
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Part)
                      .WithMany(x => x.StockLedgers)
                      .HasForeignKey(x => x.PartId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => new { x.DepotId, x.PartId }).IsUnique();

                // Negative balances are counted on every dashboard load and every
                // opening of the bell, and there should never be any — so a partial
                // index costs almost nothing to maintain and turns a scan of the
                // whole ledger into a lookup that usually finds nothing.
                //
                // Partial rather than a plain index on the column: indexing every
                // balance to answer "which are below zero" would be paying for the
                // 99.9% of rows that can never match.
                entity.HasIndex(x => x.AvailableQuantity)
                      .HasFilter("\"AvailableQuantity\" < 0");

                // PostgreSQL's system column xmin as the concurrency token. Two
                // concurrent receipts previously read the same balance and both
                // wrote their own total, silently losing one movement; now the
                // second SaveChanges fails instead.
                //
                // Guarded by provider: xmin exists only in PostgreSQL. Under any
                // other provider EF would try to create it as an ordinary NOT NULL
                // column with no default, which breaks every insert — including in
                // the SQLite-backed tests.
                if (Database.IsNpgsql())
                {
                    // EF's standard rowversion API, mapped onto PostgreSQL's
                    // xmin system column. UseXminAsConcurrencyToken() does the
                    // same thing but is obsolete as of Npgsql 8.
                    entity.Property<uint>("xmin")
                          .HasColumnType("xid")
                          .ValueGeneratedOnAddOrUpdate()
                          .IsRowVersion();

                    // The real guarantee that stock cannot go negative. The service
                    // checks first so the caller gets a useful message, but a race
                    // that slips past the check is still stopped here.
                    entity.ToTable(t => t.HasCheckConstraint(
                        "CK_StockLedgers_AvailableQuantity_NonNegative",
                        "\"AvailableQuantity\" >= 0"));
                }
            });

            modelBuilder.Entity<StockLedgerHistory>(entity =>
            {
                entity.ToTable("StockLedgerHistories");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.Depot)
                      .WithMany()
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(x => x.Part)
                      .WithMany()
                      .HasForeignKey(x => x.PartId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.Property(x => x.TransactionType).IsRequired().HasMaxLength(30);
                entity.Property(x => x.Reason).HasMaxLength(250);
                entity.HasIndex(x => x.SourceDocumentId);

                entity.HasIndex(x => x.ActionDate);

                // Stock history is almost always read as "movements for this part
                // at this depot, most recent first".
                entity.HasIndex(x => new { x.DepotId, x.PartId, x.ActionDate });
            });
        }

        private void ConfigureTyre(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Tyre>(entity =>
            {
                entity.ToTable("Tyres");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.TyreNumber).IsRequired().HasMaxLength(50);
                entity.Property(x => x.Size).IsRequired().HasMaxLength(50);
                entity.Property(x => x.Category).IsRequired().HasMaxLength(50);

                entity.HasOne(x => x.Depot)
                      .WithMany()
                      .HasForeignKey(x => x.DepotId)
                      .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(x => x.TyreNumber).IsUnique();
                entity.HasIndex(x => x.WarrantyTill);

                // The register is read per depot and filtered by status on every
                // screen that shows it.
                entity.HasIndex(x => new { x.DepotId, x.Status });
            });

            modelBuilder.Entity<TyreInstallation>(entity =>
            {
                entity.ToTable("TyreInstallations");

                entity.HasKey(x => x.Id);

                entity.Property(x => x.VehicleRegistration).IsRequired().HasMaxLength(20);
                entity.Property(x => x.Position).IsRequired().HasMaxLength(20);

                entity.HasOne(x => x.Tyre)
                      .WithMany(x => x.Installations)
                      .HasForeignKey(x => x.TyreId)
                      .OnDelete(DeleteBehavior.Restrict);

                // No inverse collection: a tyre being replaced is a fact about the
                // installation, not a list anybody reads off the old tyre.
                entity.HasOne(x => x.ReplacedTyre)
                      .WithMany()
                      .HasForeignKey(x => x.ReplacedTyreId)
                      .OnDelete(DeleteBehavior.Restrict);

                // A tyre may be on only one vehicle at a time. The service enforces
                // this through the tyre's status; the index makes the database the
                // final word, so a race between two fitters cannot produce a tyre
                // that is on two vehicles at once.
                //
                // Filtered, because the constraint applies only to open rows —
                // a tyre may be fitted, removed and fitted again any number of times.
                entity.HasIndex(x => x.TyreId)
                      .IsUnique()
                      .HasFilter("\"RemovedAt\" IS NULL");

                // Likewise a position on a vehicle holds one tyre at a time.
                entity.HasIndex(x => new { x.VehicleRegistration, x.Position })
                      .IsUnique()
                      .HasFilter("\"RemovedAt\" IS NULL");

                entity.HasIndex(x => x.VehicleRegistration);
            });
        }

        private void ConfigureAuth(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<RefreshToken>(entity =>
            {
                entity.ToTable("RefreshTokens");

                entity.HasKey(x => x.Id);

                entity.HasOne(x => x.User)
                      .WithMany(x => x.RefreshTokens)
                      .HasForeignKey(x => x.UserId)
                      .OnDelete(DeleteBehavior.Cascade);

                // Base64 of a SHA-256 digest is always 44 characters.
                entity.Property(x => x.TokenHash).IsRequired().HasMaxLength(64);

                entity.HasIndex(x => x.TokenHash).IsUnique();

                // Refresh and revoke-all both filter by user and revocation state.
                entity.HasIndex(x => new { x.UserId, x.IsRevoked });
            });
        }

    }
}
