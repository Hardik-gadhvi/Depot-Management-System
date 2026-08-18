namespace Core.Common
{
    /// <summary>
    /// Identifies an uploaded image from its own bytes.
    ///
    /// The <c>Content-Type</c> header on an upload is whatever the caller typed;
    /// so is the file extension. Since the stored value is echoed back on
    /// download, trusting either would let someone upload an HTML document
    /// labelled <c>image/png</c> and have the browser render it from this origin —
    /// which is a stored cross-site scripting hole wearing a photo's clothes.
    ///
    /// So the format is decided here, by signature, and an upload that matches
    /// nothing is refused rather than stored as "probably fine".
    /// </summary>
    public static class ImageFormat
    {
        public const string Jpeg = "image/jpeg";
        public const string Png = "image/png";
        public const string Webp = "image/webp";

        /// <summary>What the upload control should advertise, so the picker matches the rule.</summary>
        public const string AcceptedTypes = $"{Jpeg},{Png},{Webp}";

        /// <summary>
        /// The content type these bytes actually are, or null if they are not an
        /// image this system accepts.
        /// </summary>
        public static string? Detect(ReadOnlySpan<byte> content)
        {
            // JPEG: FF D8 FF
            if (content.Length >= 3 &&
                content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
            {
                return Jpeg;
            }

            // PNG: 89 "PNG" CR LF 1A LF — all eight bytes, because the first four
            // alone also match a handful of unrelated formats.
            if (content.Length >= 8 &&
                content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E &&
                content[3] == 0x47 && content[4] == 0x0D && content[5] == 0x0A &&
                content[6] == 0x1A && content[7] == 0x0A)
            {
                return Png;
            }

            // WebP: "RIFF" .... "WEBP" — the size field sits between the two, so
            // both halves have to be checked or any RIFF container passes.
            if (content.Length >= 12 &&
                content[0] == 0x52 && content[1] == 0x49 && content[2] == 0x46 && content[3] == 0x46 &&
                content[8] == 0x57 && content[9] == 0x45 && content[10] == 0x42 && content[11] == 0x50)
            {
                return Webp;
            }

            return null;
        }
    }
}
