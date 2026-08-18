using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>One row of the user administration list.</summary>
    public class UserListItemDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Distinct role names from the user's active assignments. A user with no
        /// role here cannot sign in, which is what makes this column worth showing.
        /// </summary>
        public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
    }

    public class UserDetailDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        public IReadOnlyList<UserAssignmentDto> Assignments { get; set; } =
            Array.Empty<UserAssignmentDto>();
    }

    /// <summary>
    /// One grant: a role, and the part of the organisation it applies to. Names
    /// travel with the ids so the detail screen needs no lookup round trips.
    /// </summary>
    public class UserAssignmentDto
    {
        public Guid Id { get; set; }

        public Guid RoleId { get; set; }
        public string RoleName { get; set; } = null!;

        public Guid? DivisionId { get; set; }
        public string? DivisionName { get; set; }

        public Guid? DepotId { get; set; }
        public string? DepotName { get; set; }
    }

    /// <summary>
    /// A role grant requested by an administrator.
    ///
    /// For a depot-scoped role the division is derived from the depot rather than
    /// trusted from the caller — see <c>UserService.ResolveScopeAsync</c>. Sending
    /// one anyway is allowed, but it must agree with the depot.
    /// </summary>
    public class AssignRoleDto
    {
        public Guid RoleId { get; set; }
        public Guid? DivisionId { get; set; }
        public Guid? DepotId { get; set; }
    }

    /// <summary>An administrator setting a new password on someone else's account.</summary>
    public class ResetPasswordDto
    {
        public string NewPassword { get; set; } = null!;
    }
}
