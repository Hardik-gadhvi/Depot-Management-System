using Application.DTOs;
using Core.Entities;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Repositories;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// The rules that keep the system administrable: nobody is created without a way
/// in, nobody is left without a way in by accident, and the last administrator
/// cannot be removed by any route.
/// </summary>
public class UserAdministrationTests : IDisposable
{
    private readonly OrganizationFixture _fixture = new();
    private readonly UserService _service;

    public UserAdministrationTests()
    {
        _service = new UserService(
            _fixture.Context,
            new Repository<User>(_fixture.Context),
            new PasswordHasher(),
            NullLogger<UserService>.Instance);
    }

    private CreateUserDto NewUser(AssignRoleDto assignment, string email = "new@dms.local") => new()
    {
        UserName = "New Person",
        Email = email,
        Password = "Password@123",
        Assignment = assignment
    };

    private AssignRoleDto DepotGrant(Guid? depotId = null, Guid? divisionId = null) => new()
    {
        RoleId = _fixture.DepotManagerRoleId,
        DepotId = depotId ?? _fixture.NorthDepotAId,
        DivisionId = divisionId
    };

    private Task<Guid> CreateDepotManager(string email = "depot@dms.local") =>
        _service.CreateAsync(NewUser(DepotGrant(), email), _fixture.AdminUserId);

    // ---- creation ---------------------------------------------------------

    [Fact]
    public async Task A_new_account_is_created_with_a_role_so_it_can_sign_in()
    {
        var userId = await CreateDepotManager();

        var mappings = _fixture.MappingsOf(userId);

        mappings.Should().ContainSingle().Which.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_duplicate_email_is_reported_rather_than_hitting_the_index()
    {
        await CreateDepotManager();

        var again = () => CreateDepotManager();

        await again.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task A_rejected_grant_does_not_leave_a_half_created_account()
    {
        // The role is checked before anything is written, so a bad assignment must
        // not leave an account behind that nobody granted access to.
        var create = () => _service.CreateAsync(
            NewUser(new AssignRoleDto { RoleId = _fixture.DepotManagerRoleId }),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();

        _fixture.Context.Users
            .Any(x => x.Email == "new@dms.local")
            .Should().BeFalse();
    }

    // ---- scope rules ------------------------------------------------------

    [Fact]
    public async Task A_depot_grant_takes_its_division_from_the_depot()
    {
        var userId = await CreateDepotManager();

        var mapping = _fixture.MappingsOf(userId).Single();

        mapping.DepotId.Should().Be(_fixture.NorthDepotAId);
        mapping.DivisionId.Should().Be(_fixture.NorthDivisionId);
    }

    [Fact]
    public async Task A_depot_grant_naming_the_wrong_division_is_refused()
    {
        // Rather than silently overwriting the caller's division with the depot's,
        // which would hide a mistake in the calling screen.
        var create = () => _service.CreateAsync(
            NewUser(DepotGrant(_fixture.NorthDepotAId, _fixture.SouthDivisionId)),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task A_depot_manager_must_be_given_a_depot()
    {
        var create = () => _service.CreateAsync(
            NewUser(new AssignRoleDto { RoleId = _fixture.DepotManagerRoleId }),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task A_division_manager_must_be_given_a_division()
    {
        var create = () => _service.CreateAsync(
            NewUser(new AssignRoleDto { RoleId = _fixture.DivisionManagerRoleId }),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task A_division_manager_cannot_be_narrowed_to_one_depot()
    {
        var create = () => _service.CreateAsync(
            NewUser(new AssignRoleDto
            {
                RoleId = _fixture.DivisionManagerRoleId,
                DivisionId = _fixture.NorthDivisionId,
                DepotId = _fixture.NorthDepotAId
            }),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task An_administrator_cannot_be_confined_to_a_division()
    {
        var create = () => _service.CreateAsync(
            NewUser(new AssignRoleDto
            {
                RoleId = _fixture.AdminRoleId,
                DivisionId = _fixture.NorthDivisionId
            }),
            _fixture.AdminUserId);

        await create.Should().ThrowAsync<BusinessRuleException>();
    }

    // ---- granting and withdrawing ----------------------------------------

    [Fact]
    public async Task The_same_grant_twice_is_a_conflict()
    {
        var userId = await CreateDepotManager();

        var again = () => _service.AssignRoleAsync(userId, DepotGrant(), _fixture.AdminUserId);

        await again.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Re_granting_a_withdrawn_role_revives_the_original_row()
    {
        // The unique index spans (UserId, RoleId, DivisionId, DepotId) and ignores
        // IsActive, so inserting a second row here would fail against a real
        // database. This is the test that would have caught that.
        var userId = await CreateDepotManager();

        var second = await _service.AssignRoleAsync(
            userId, DepotGrant(_fixture.NorthDepotBId), _fixture.AdminUserId);

        var first = _fixture.MappingsOf(userId).Single(x => x.Id != second).Id;

        await _service.RemoveAssignmentAsync(userId, first, _fixture.AdminUserId);

        var revived = await _service.AssignRoleAsync(userId, DepotGrant(), _fixture.AdminUserId);

        revived.Should().Be(first);
        _fixture.MappingsOf(userId).Should().HaveCount(2).And.OnlyContain(x => x.IsActive);
    }

    [Fact]
    public async Task The_last_role_cannot_be_withdrawn()
    {
        var userId = await CreateDepotManager();
        var assignmentId = _fixture.MappingsOf(userId).Single().Id;

        var remove = () => _service.RemoveAssignmentAsync(
            userId, assignmentId, _fixture.AdminUserId);

        await remove.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Withdrawing_a_role_ends_the_sessions_carrying_it()
    {
        var userId = await CreateDepotManager();
        var keep = await _service.AssignRoleAsync(
            userId, DepotGrant(_fixture.NorthDepotBId), _fixture.AdminUserId);

        var drop = _fixture.MappingsOf(userId).Single(x => x.Id != keep).Id;
        var token = _fixture.GiveRefreshToken(userId);

        await _service.RemoveAssignmentAsync(userId, drop, _fixture.AdminUserId);

        _fixture.TokenIsRevoked(token).Should().BeTrue();
    }

    [Fact]
    public async Task An_administrator_cannot_withdraw_their_own_administrator_role()
    {
        // Their account keeps a second role, so this is refused by the self-lockout
        // guard rather than by the last-role rule.
        await _service.AssignRoleAsync(
            _fixture.AdminUserId, DepotGrant(), _fixture.AdminUserId);

        var adminGrant = _fixture.MappingsOf(_fixture.AdminUserId)
            .Single(x => x.RoleId == _fixture.AdminRoleId).Id;

        var remove = () => _service.RemoveAssignmentAsync(
            _fixture.AdminUserId, adminGrant, _fixture.AdminUserId);

        await remove.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task The_only_administrators_role_cannot_be_withdrawn_by_someone_else()
    {
        var otherId = await CreateDepotManager();

        await _service.AssignRoleAsync(
            _fixture.AdminUserId, DepotGrant(_fixture.NorthDepotBId), _fixture.AdminUserId);

        var adminGrant = _fixture.MappingsOf(_fixture.AdminUserId)
            .Single(x => x.RoleId == _fixture.AdminRoleId).Id;

        var remove = () => _service.RemoveAssignmentAsync(
            _fixture.AdminUserId, adminGrant, otherId);

        await remove.Should().ThrowAsync<BusinessRuleException>();
    }

    // ---- activation -------------------------------------------------------

    [Fact]
    public async Task An_administrator_cannot_deactivate_their_own_account()
    {
        var deactivate = () => _service.SetActiveAsync(
            _fixture.AdminUserId, false, _fixture.AdminUserId);

        await deactivate.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task The_last_administrator_cannot_be_deactivated()
    {
        var otherId = await CreateDepotManager();

        var deactivate = () => _service.SetActiveAsync(_fixture.AdminUserId, false, otherId);

        await deactivate.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task An_administrator_can_be_deactivated_once_another_one_exists()
    {
        var successorId = await _service.CreateAsync(
            NewUser(new AssignRoleDto { RoleId = _fixture.AdminRoleId }, "successor@dms.local"),
            _fixture.AdminUserId);

        await _service.SetActiveAsync(_fixture.AdminUserId, false, successorId);

        _fixture.Context.Users.AsNoTracking()
            .Single(x => x.Id == _fixture.AdminUserId).IsActive
            .Should().BeFalse();
    }

    [Fact]
    public async Task Deactivating_an_account_ends_its_sessions()
    {
        var userId = await CreateDepotManager();
        var token = _fixture.GiveRefreshToken(userId);

        await _service.SetActiveAsync(userId, false, _fixture.AdminUserId);

        _fixture.TokenIsRevoked(token).Should().BeTrue();
    }

    [Fact]
    public async Task Reactivating_an_account_leaves_its_roles_alone()
    {
        var userId = await CreateDepotManager();

        await _service.SetActiveAsync(userId, false, _fixture.AdminUserId);
        await _service.SetActiveAsync(userId, true, _fixture.AdminUserId);

        _fixture.MappingsOf(userId).Should().ContainSingle().Which.IsActive.Should().BeTrue();
    }

    // ---- passwords --------------------------------------------------------

    [Fact]
    public async Task Resetting_a_password_replaces_the_hash_and_ends_the_sessions()
    {
        var userId = await CreateDepotManager();
        var before = _fixture.Context.Users.AsNoTracking().Single(x => x.Id == userId).PasswordHash;
        var token = _fixture.GiveRefreshToken(userId);

        await _service.ResetPasswordAsync(
            userId, new ResetPasswordDto { NewPassword = "Replaced@456" }, _fixture.AdminUserId);

        var after = _fixture.Context.Users.AsNoTracking().Single(x => x.Id == userId).PasswordHash;

        after.Should().NotBe(before);
        new PasswordHasher().VerifyPassword("Replaced@456", after).Should().BeTrue();
        _fixture.TokenIsRevoked(token).Should().BeTrue();
    }

    // ---- listing ----------------------------------------------------------

    [Fact]
    public async Task The_list_shows_deactivated_accounts_and_names_each_role_once()
    {
        var userId = await CreateDepotManager();

        await _service.AssignRoleAsync(
            userId, DepotGrant(_fixture.NorthDepotBId), _fixture.AdminUserId);

        await _service.SetActiveAsync(userId, false, _fixture.AdminUserId);

        var page = await _service.SearchAsync(new UserQuery { Search = "depot@dms.local" });

        var row = page.Items.Should().ContainSingle().Subject;

        row.IsActive.Should().BeFalse();
        row.Roles.Should().ContainSingle().Which.Should().Be("DepotManager");
    }

    [Fact]
    public async Task The_list_can_be_narrowed_to_one_depot()
    {
        await CreateDepotManager();

        var elsewhere = await _service.SearchAsync(
            new UserQuery { DepotId = _fixture.SouthDepotId });

        elsewhere.TotalCount.Should().Be(0);
    }

    public void Dispose() => _fixture.Dispose();
}
