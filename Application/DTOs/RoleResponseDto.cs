using Core.Authorization;
using System;

namespace Application.DTOs
{
    public class RoleResponseDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = null!;

        /// <summary>
        /// What the role must be scoped to, from <see cref="RoleScopeRules"/>.
        /// Null for roles the system has no opinion about, which may be granted at
        /// any scope.
        ///
        /// Sent so the client can ask for the right ids instead of restating the
        /// rule in TypeScript, where it would drift the moment the domain changes.
        /// </summary>
        public RoleScope? Scope { get; set; }
    }
}
