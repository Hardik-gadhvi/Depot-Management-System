using Application.DTOs;
using Core.Entities;

namespace Application.Specifications
{
    /// <summary>
    /// The user administration list: filter, sort whitelist and projection in one
    /// place, so the page query and its count can never drift apart.
    ///
    /// The role names come from a correlated sub-select over the user's active
    /// mappings. They are deliberately not de-duplicated here — a translatable
    /// projection matters more than a tidy one, and a user legitimately holding
    /// DepotManager at two depots would otherwise show the role twice. The
    /// service collapses them after materialisation.
    /// </summary>
    public sealed class UsersWithFilterSpecification
        : BaseSpecification<User, UserListItemDto>
    {
        public UsersWithFilterSpecification(UserQuery query)
            : base(user => new UserListItemDto
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                IsActive = user.IsActive,
                CreatedAt = user.CreatedAt,
                Roles = user.OrganizationMappings
                    .Where(mapping => mapping.IsActive)
                    .Select(mapping => mapping.Role.Name)
                    .ToList()
            })
        {
            if (query.IsActive.HasValue)
            {
                var isActive = query.IsActive.Value;
                AddCriteria(user => user.IsActive == isActive);
            }

            if (query.RoleId.HasValue)
            {
                var roleId = query.RoleId.Value;
                AddCriteria(user => user.OrganizationMappings
                    .Any(mapping => mapping.IsActive && mapping.RoleId == roleId));
            }

            if (query.DivisionId.HasValue)
            {
                var divisionId = query.DivisionId.Value;
                AddCriteria(user => user.OrganizationMappings
                    .Any(mapping => mapping.IsActive && mapping.DivisionId == divisionId));
            }

            if (query.DepotId.HasValue)
            {
                var depotId = query.DepotId.Value;
                AddCriteria(user => user.OrganizationMappings
                    .Any(mapping => mapping.IsActive && mapping.DepotId == depotId));
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                // Both sides are lowered rather than using ILike, which is
                // PostgreSQL-only and would break the SQLite tests.
                var lowered = search.ToLower();
                AddCriteria(user =>
                    user.UserName.ToLower().Contains(lowered) ||
                    user.Email.ToLower().Contains(lowered));
            }

            ApplySort(query);
            ApplyPaging(query.Skip, query.PageSize);
        }

        /// <summary>
        /// Whitelisted rather than reflected from the caller's string: an arbitrary
        /// property name is both a translation failure and an information-disclosure
        /// vector.
        /// </summary>
        private void ApplySort(UserQuery query)
        {
            switch (query.SortBy?.ToLowerInvariant())
            {
                case "email":
                    if (query.SortDescending) ApplyOrderByDescending(u => u.Email);
                    else ApplyOrderBy(u => u.Email);
                    break;

                case "created":
                    if (query.SortDescending) ApplyOrderByDescending(u => u.CreatedAt);
                    else ApplyOrderBy(u => u.CreatedAt);
                    break;

                case "name":
                default:
                    if (query.SortDescending) ApplyOrderByDescending(u => u.UserName);
                    else ApplyOrderBy(u => u.UserName);
                    break;
            }
        }
    }
}
