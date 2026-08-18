using System;

namespace Core.Entities
{
    /// <summary>
    /// A user's profile photo, stored as bytes in its own table.
    ///
    /// Two decisions worth stating, because both have a well-known objection.
    ///
    /// **In the database rather than on disk.** There is no object storage here and
    /// no volume mounted for uploads, so a file on disk would vanish on the next
    /// container rebuild and would need backing up separately from everything else.
    /// One small image per user is the case where a blob column is fine. It stops
    /// being fine at many images, or large ones — that is when this moves to object
    /// storage and this table keeps only a key.
    ///
    /// **In its own table rather than a column on Users.** A photo is fetched by
    /// exactly one endpoint and by nothing else, so it has no business being on a
    /// row that every list query touches.
    /// </summary>
    public class UserPhoto
    {
        /// <summary>Primary key and foreign key at once — a user has at most one.</summary>
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public byte[] Content { get; set; } = Array.Empty<byte>();

        /// <summary>
        /// Decided by inspecting the bytes, never taken from the upload's own
        /// header — see <c>ImageFormat</c>. It is echoed back on download, so
        /// trusting the caller here would let them choose what the browser
        /// executes.
        /// </summary>
        public string ContentType { get; set; } = null!;

        /// <summary>Changes on every upload, which is what makes the cache tag work.</summary>
        public DateTime UpdatedAt { get; set; }
    }
}
