using Application.DTOs;
using Core.Common;
using Core.Entities;
using Core.Exceptions;
using FluentAssertions;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Domain.Tests;

/// <summary>
/// What a user may do to their own account.
///
/// The rules that matter here are the ones separating this from the
/// administrator's equivalent: a user proves they know their password, and an
/// uploaded file is whatever its bytes say it is rather than whatever its header
/// claims.
/// </summary>
public class ProfileServiceTests : IDisposable
{
    private const string CurrentPassword = "Password@123";

    private readonly OrganizationFixture _fixture = new();
    private readonly PasswordHasher _hasher = new();
    private readonly ProfileService _service;

    public ProfileServiceTests()
    {
        var user = _fixture.Context.Users.Single(x => x.Id == _fixture.AdminUserId);
        user.PasswordHash = _hasher.HashPassword(CurrentPassword);
        _fixture.Context.SaveChanges();

        _service = ServiceFor(TestCurrentUser.Unrestricted(_fixture.AdminUserId));
    }

    private ProfileService ServiceFor(TestCurrentUser caller) =>
        new(_fixture.Context, _hasher, caller, NullLogger<ProfileService>.Instance);

    private User Reload() =>
        _fixture.Context.Users.AsNoTracking().Single(x => x.Id == _fixture.AdminUserId);

    /// <summary>A minimal but genuine PNG signature — the detector reads all eight bytes.</summary>
    private static byte[] Png() =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };

    // ---- details ----------------------------------------------------------

    [Fact]
    public async Task A_phone_number_can_be_added_and_cleared()
    {
        await _service.UpdateAsync(new UpdateProfileDto { UserName = "Admin", PhoneNumber = "+44 20 7946" });
        Reload().PhoneNumber.Should().Be("+44 20 7946");

        await _service.UpdateAsync(new UpdateProfileDto { UserName = "Admin", PhoneNumber = "  " });

        // Blank is stored as absent. "" would make "has a phone number" true for
        // somebody who has none.
        Reload().PhoneNumber.Should().BeNull();
    }

    // ---- email ------------------------------------------------------------

    [Fact]
    public async Task Changing_the_email_requires_the_current_password()
    {
        var act = () => _service.ChangeEmailAsync(new ChangeEmailDto
        {
            NewEmail = "new@dms.local",
            CurrentPassword = "not-the-password"
        });

        await act.Should().ThrowAsync<UnauthorizedException>();
        Reload().Email.Should().Be("admin@dms.local");
    }

    [Fact]
    public async Task An_email_already_in_use_is_refused()
    {
        _fixture.Context.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            UserName = "Someone",
            Email = "taken@dms.local",
            PasswordHash = "not-used",
            CreatedAt = DateTime.UtcNow,
            CreatedBy = _fixture.AdminUserId,
            IsActive = true
        });
        _fixture.Context.SaveChanges();

        var act = () => _service.ChangeEmailAsync(new ChangeEmailDto
        {
            NewEmail = "taken@dms.local",
            CurrentPassword = CurrentPassword
        });

        await act.Should().ThrowAsync<ConflictException>();
    }

    [Fact]
    public async Task Setting_the_email_to_its_current_value_is_a_no_op_rather_than_a_conflict()
    {
        // It would otherwise collide with the user's own row.
        await _service.ChangeEmailAsync(new ChangeEmailDto
        {
            NewEmail = "admin@dms.local",
            CurrentPassword = CurrentPassword
        });

        Reload().Email.Should().Be("admin@dms.local");
    }

    // ---- password ---------------------------------------------------------

    [Fact]
    public async Task Changing_the_password_requires_the_current_one()
    {
        var act = () => _service.ChangePasswordAsync(new ChangePasswordDto
        {
            CurrentPassword = "wrong",
            NewPassword = "Replaced@456"
        });

        await act.Should().ThrowAsync<UnauthorizedException>();
    }

    [Fact]
    public async Task Changing_the_password_ends_every_session()
    {
        var token = _fixture.GiveRefreshToken(_fixture.AdminUserId);

        await _service.ChangePasswordAsync(new ChangePasswordDto
        {
            CurrentPassword = CurrentPassword,
            NewPassword = "Replaced@456"
        });

        _hasher.VerifyPassword("Replaced@456", Reload().PasswordHash).Should().BeTrue();

        // Including the caller's own. A password change that left the current
        // session alive would leave a stolen one alive too.
        _fixture.TokenIsRevoked(token).Should().BeTrue();
    }

    [Fact]
    public async Task Reusing_the_same_password_is_refused()
    {
        var act = () => _service.ChangePasswordAsync(new ChangePasswordDto
        {
            CurrentPassword = CurrentPassword,
            NewPassword = CurrentPassword
        });

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    // ---- photo ------------------------------------------------------------

    [Fact]
    public async Task A_photo_is_stored_with_the_type_its_bytes_say_it_is()
    {
        await _service.SetPhotoAsync(Png());

        var photo = await _service.GetPhotoAsync(_fixture.AdminUserId);

        photo!.ContentType.Should().Be(ImageFormat.Png);
    }

    [Fact]
    public async Task A_file_that_is_not_an_image_is_refused()
    {
        // The classic upload: an HTML document that would run from this origin if
        // it were stored and served back with a type the caller chose.
        var html = System.Text.Encoding.UTF8.GetBytes("<script>alert(1)</script>");

        var act = () => _service.SetPhotoAsync(html);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task An_oversized_image_is_refused()
    {
        var tooBig = new byte[ProfileService.MaxPhotoBytes + 1];
        Png().CopyTo(tooBig, 0);

        var act = () => _service.SetPhotoAsync(tooBig);

        await act.Should().ThrowAsync<BusinessRuleException>();
    }

    [Fact]
    public async Task Uploading_again_replaces_rather_than_adds()
    {
        await _service.SetPhotoAsync(Png());
        await _service.SetPhotoAsync(Png());

        // The user id is the primary key, so a second row is not merely untidy —
        // it could not exist. This pins the upsert that keeps it that way.
        _fixture.Context.UserPhotos.Count(x => x.UserId == _fixture.AdminUserId).Should().Be(1);
    }

    [Fact]
    public async Task Removing_a_photo_that_is_not_there_is_not_an_error()
    {
        var act = () => _service.RemovePhotoAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task The_profile_reports_whether_a_photo_exists_without_loading_it()
    {
        (await _service.GetAsync()).HasPhoto.Should().BeFalse();

        await _service.SetPhotoAsync(Png());

        var profile = await _service.GetAsync();

        profile.HasPhoto.Should().BeTrue();
        profile.PhotoVersion.Should().NotBeNullOrEmpty();
    }

    // ---- preferences ------------------------------------------------------

    [Fact]
    public async Task Preferences_default_without_a_row_being_written()
    {
        var preferences = await _service.GetPreferencesAsync();

        preferences.Theme.Should().Be("system");
        preferences.DefaultPageSize.Should().Be(20);

        // Reading must not write. A GET that creates a row is a GET that fails on
        // a read replica.
        _fixture.Context.UserPreferences.Should().BeEmpty();
    }

    [Fact]
    public async Task An_unrecognised_theme_falls_back_rather_than_being_stored()
    {
        var saved = await _service.UpdatePreferencesAsync(new PreferencesDto { Theme = "neon" });

        saved.Theme.Should().Be("system");
    }

    [Fact]
    public async Task A_page_size_beyond_the_request_limit_is_clamped()
    {
        var saved = await _service.UpdatePreferencesAsync(
            new PreferencesDto { Theme = "dark", DefaultPageSize = 5000 });

        // A preference must not be able to ask for more than a request may.
        saved.DefaultPageSize.Should().Be(100);
    }

    [Fact]
    public async Task A_default_depot_outside_the_callers_scope_is_refused()
    {
        var depotManager = ServiceFor(
            TestCurrentUser.AtDepot(_fixture.AdminUserId, _fixture.NorthDepotAId));

        // Otherwise the filter would pre-select a depot whose rows they cannot see,
        // and the screen would look broken rather than scoped.
        var act = () => depotManager.UpdatePreferencesAsync(new PreferencesDto
        {
            Theme = "system",
            DefaultDepotId = _fixture.SouthDepotId
        });

        await act.Should().ThrowAsync<ForbiddenException>();
    }

    [Fact]
    public async Task Preferences_survive_a_round_trip()
    {
        await _service.UpdatePreferencesAsync(new PreferencesDto
        {
            Theme = "dark",
            DefaultDepotId = _fixture.NorthDepotAId,
            DefaultPageSize = 50
        });

        var read = await _service.GetPreferencesAsync();

        read.Theme.Should().Be("dark");
        read.DefaultDepotId.Should().Be(_fixture.NorthDepotAId);
        read.DefaultPageSize.Should().Be(50);
    }

    public void Dispose() => _fixture.Dispose();
}
