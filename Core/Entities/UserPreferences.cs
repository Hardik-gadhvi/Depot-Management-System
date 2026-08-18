using System;

namespace Core.Entities
{
    /// <summary>
    /// Per-user settings that follow the person rather than the browser.
    ///
    /// The theme already lived in localStorage, which is right for applying it
    /// before the first paint and wrong as the only copy: signing in on another
    /// machine gave you somebody else's idea of your preference. Both are kept —
    /// localStorage as the fast path, this as the truth.
    /// </summary>
    public class UserPreferences
    {
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        /// <summary>"light", "dark" or "system". Stored as text so a new option needs no migration.</summary>
        public string Theme { get; set; } = "system";

        /// <summary>
        /// Pre-selected in depot filters. Nullable, and not enforced anywhere: a
        /// preference that silently narrowed what a user could see would be
        /// indistinguishable from the row-level scoping that legitimately does.
        /// </summary>
        public Guid? DefaultDepotId { get; set; }

        /// <summary>Rows per page on list screens. Clamped to the same bounds as a request.</summary>
        public int DefaultPageSize { get; set; } = 20;
    }
}
