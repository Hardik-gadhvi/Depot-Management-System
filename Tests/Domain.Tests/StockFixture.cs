using Core.Entities;
using Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Domain.Tests;

/// <summary>
/// A real relational database per test, in memory via SQLite.
///
/// SQLite rather than EF's InMemory provider because InMemory ignores relational
/// semantics entirely — no foreign keys, no transactions, no unique indexes — and
/// would happily pass tests that the actual PostgreSQL schema rejects.
///
/// What SQLite still cannot reproduce is called out on the tests that would need
/// it: xmin concurrency tokens and the PostgreSQL CHECK constraint are verified
/// against the real database instead.
/// </summary>
public sealed class StockFixture : IDisposable
{
    private readonly SqliteConnection _connection;

    public DataContext Context { get; }

    public Guid DepotId { get; } = Guid.NewGuid();
    public Guid PartAId { get; } = Guid.NewGuid();
    public Guid PartBId { get; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; } = Guid.NewGuid();
    public Guid UserId { get; } = Guid.NewGuid();

    public StockFixture()
    {
        // The connection must stay open: an in-memory SQLite database exists only
        // for as long as a connection to it does.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<DataContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new DataContext(options);
        Context.Database.EnsureCreated();

        Seed();
    }

    private void Seed()
    {
        var now = DateTime.UtcNow;
        var divisionId = Guid.NewGuid();
        var categoryId = Guid.NewGuid();

        // PurchaseRequest.RequestedByUserId is a real foreign key, so the acting
        // user has to exist. SQLite enforces this; EF's InMemory provider would
        // not have, which is exactly why these tests use a relational database.
        Context.Users.Add(new User
        {
            Id = UserId,
            UserName = "tester",
            Email = "tester@dms.local",
            PasswordHash = "not-used",
            CreatedAt = now,
            CreatedBy = UserId,
            IsActive = true
        });

        Context.Divisions.Add(new Division
        {
            Id = divisionId, Code = "DIV", Name = "Division",
            CreatedAt = now, CreatedBy = UserId, IsActive = true
        });

        Context.Depots.Add(new Depot
        {
            Id = DepotId, Code = "DEP", Name = "Depot", DivisionId = divisionId,
            CreatedAt = now, CreatedBy = UserId, IsActive = true
        });

        Context.PartCategories.Add(new PartCategory
        {
            Id = categoryId, Name = "Category",
            CreatedAt = now, CreatedBy = UserId, IsActive = true
        });

        Context.Parts.AddRange(
            new Part
            {
                Id = PartAId, PartCode = "PART-A", PartName = "Part A", Unit = "NOS",
                CategoryId = categoryId, CreatedAt = now, CreatedBy = UserId, IsActive = true
            },
            new Part
            {
                Id = PartBId, PartCode = "PART-B", PartName = "Part B", Unit = "NOS",
                CategoryId = categoryId, CreatedAt = now, CreatedBy = UserId, IsActive = true
            });

        var requestId = Guid.NewGuid();

        Context.PurchaseRequests.Add(new PurchaseRequest
        {
            Id = requestId, RequestNumber = "PR-TEST", DepotId = DepotId,
            RequestedByUserId = UserId, Status = Core.Enums.PurchaseRequestStatus.Approved,
            CreatedAt = now, CreatedBy = UserId, IsActive = true
        });

        Context.PurchaseOrders.Add(new PurchaseOrder
        {
            Id = PurchaseOrderId, OrderNumber = "PO-TEST", PurchaseRequestId = requestId,
            SubTotal = 100, GstAmount = 18, TotalAmount = 118,
            CreatedAt = now, CreatedBy = UserId, IsActive = true,
            Items = new List<PurchaseOrderItem>
            {
                new()
                {
                    Id = Guid.NewGuid(), PartId = PartAId, Quantity = 10,
                    UnitPrice = 10, GstPercent = 18,
                    CreatedAt = now, CreatedBy = UserId, IsActive = true
                }
            }
        });

        Context.SaveChanges();
    }

    public decimal BalanceOf(Guid partId) =>
        Context.StockLedgers
            .AsNoTracking()
            .FirstOrDefault(x => x.DepotId == DepotId && x.PartId == partId)
            ?.AvailableQuantity ?? 0;

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
