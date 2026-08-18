using Core.Common;
using Core.Entities;
using Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Domain.Tests;

/// <summary>
/// The organisation as user administration sees it: three roles, two divisions,
/// three depots, and exactly one administrator.
///
/// One administrator is deliberate — several of the rules under test are about
/// what happens when that account is the last one, and a fixture with a spare
/// admin would quietly pass tests that should fail.
///
/// SQLite rather than EF's InMemory provider, for the same reason as
/// <see cref="StockFixture"/>: the unique index on
/// (UserId, RoleId, DivisionId, DepotId) is the whole point of the revive-a-
/// withdrawn-grant test, and InMemory does not enforce unique indexes at all.
/// </summary>
public sealed class OrganizationFixture : IDisposable
{
    private readonly SqliteConnection _connection;

    public DataContext Context { get; }

    public Guid AdminRoleId { get; } = Guid.NewGuid();
    public Guid DivisionManagerRoleId { get; } = Guid.NewGuid();
    public Guid DepotManagerRoleId { get; } = Guid.NewGuid();

    public Guid NorthDivisionId { get; } = Guid.NewGuid();
    public Guid SouthDivisionId { get; } = Guid.NewGuid();

    /// <summary>Two depots in North, so a user can hold the same role twice.</summary>
    public Guid NorthDepotAId { get; } = Guid.NewGuid();
    public Guid NorthDepotBId { get; } = Guid.NewGuid();
    public Guid SouthDepotId { get; } = Guid.NewGuid();

    public Guid AdminUserId { get; } = Guid.NewGuid();

    /// <summary>A second real row, for rules that turn on "somebody else".</summary>
    public Guid SecondUserId { get; } = Guid.NewGuid();

    public OrganizationFixture()
    {
        // The connection must stay open: an in-memory SQLite database exists only
        // for as long as a connection to it does.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        Context = new DataContext(
            new DbContextOptionsBuilder<DataContext>().UseSqlite(_connection).Options);

        Context.Database.EnsureCreated();

        Seed();
    }

    private void Seed()
    {
        var now = DateTime.UtcNow;

        Context.Roles.AddRange(
            NewRole(AdminRoleId, DmsRoles.Admin, now),
            NewRole(DivisionManagerRoleId, DmsRoles.DivisionManager, now),
            NewRole(DepotManagerRoleId, DmsRoles.DepotManager, now));

        Context.Divisions.AddRange(
            NewDivision(NorthDivisionId, "NORTH", now),
            NewDivision(SouthDivisionId, "SOUTH", now));

        Context.Depots.AddRange(
            NewDepot(NorthDepotAId, "N-A", NorthDivisionId, now),
            NewDepot(NorthDepotBId, "N-B", NorthDivisionId, now),
            NewDepot(SouthDepotId, "S-A", SouthDivisionId, now));

        Context.Users.Add(new User
        {
            Id = AdminUserId,
            UserName = "administrator",
            Email = "admin@dms.local",
            PasswordHash = "not-used",
            CreatedAt = now,
            CreatedBy = AdminUserId,
            IsActive = true
        });

        Context.Users.Add(new User
        {
            Id = SecondUserId,
            UserName = "colleague",
            Email = "colleague@dms.local",
            PasswordHash = "not-used",
            CreatedAt = now,
            CreatedBy = AdminUserId,
            IsActive = true
        });

        Context.UserOrganizationMappings.Add(new UserOrganizationMapping
        {
            Id = Guid.NewGuid(),
            UserId = AdminUserId,
            RoleId = AdminRoleId,
            CreatedAt = now,
            CreatedBy = AdminUserId,
            IsActive = true
        });

        Context.SaveChanges();
    }

    /// <summary>A live session for the given user, so revocation can be observed.</summary>
    public Guid GiveRefreshToken(Guid userId)
    {
        var token = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = Guid.NewGuid().ToString("N"),
            ExpiryDate = DateTime.UtcNow.AddDays(7),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = userId,
            IsActive = true
        };

        Context.RefreshTokens.Add(token);
        Context.SaveChanges();

        return token.Id;
    }

    public bool TokenIsRevoked(Guid tokenId) =>
        Context.RefreshTokens.AsNoTracking().Single(x => x.Id == tokenId).IsRevoked;

    public List<UserOrganizationMapping> MappingsOf(Guid userId) =>
        Context.UserOrganizationMappings.AsNoTracking()
            .Where(x => x.UserId == userId)
            .ToList();

    private Role NewRole(Guid id, string name, DateTime now) => new()
    {
        Id = id, Name = name, CreatedAt = now, CreatedBy = AdminUserId, IsActive = true
    };

    private Division NewDivision(Guid id, string code, DateTime now) => new()
    {
        Id = id, Code = code, Name = $"{code} Division",
        CreatedAt = now, CreatedBy = AdminUserId, IsActive = true
    };

    private Depot NewDepot(Guid id, string code, Guid divisionId, DateTime now) => new()
    {
        Id = id, Code = code, Name = $"{code} Depot", DivisionId = divisionId,
        CreatedAt = now, CreatedBy = AdminUserId, IsActive = true
    };

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
