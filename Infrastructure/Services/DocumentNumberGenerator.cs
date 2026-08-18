using Application.Interfaces;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Infrastructure.Services
{
    /// <summary>
    /// Document numbers, from a database sequence where there is one.
    ///
    /// **Why a sequence.** The previous scheme was a date plus random hex —
    /// "PR-20260813-9F2C1A" — collision-safe, but not a number anyone could read
    /// out over a phone or sort by eye. A sequence gives the strictly incrementing
    /// form people expect on a document: PR-000123.
    ///
    /// **Why gaps are correct.** PostgreSQL's nextval sits deliberately outside the
    /// transaction, so a rolled-back request consumes its number and leaves a hole.
    /// That is the right trade rather than a defect to engineer around: allocating
    /// inside the transaction serialises every document creation behind one row
    /// lock, and a duplicate number is far worse than a missing one. Anything that
    /// must be gapless is a report over the documents that exist, not the
    /// identifier itself.
    ///
    /// **Why the fallback.** SQLite has no sequences, and the tests run on SQLite
    /// precisely because it is relational enough to catch real mistakes. Rather
    /// than skip every test that creates a document, the previously shipped
    /// date-and-random scheme is kept for providers without sequence support. It is
    /// a real implementation that ran in this application rather than a stub — but
    /// it does mean the production number format is exercised against PostgreSQL
    /// only.
    /// </summary>
    public class DocumentNumberGenerator : IDocumentNumberGenerator
    {
        private readonly DataContext _context;

        public DocumentNumberGenerator(DataContext context)
        {
            _context = context;
        }

        public async Task<string> NextAsync(
            DocumentKind kind,
            CancellationToken cancellationToken = default)
        {
            var prefix = PrefixFor(kind);

            if (!_context.Database.IsNpgsql())
            {
                return Fallback(prefix);
            }

            var sequence = SequenceFor(kind);

            // Parameterised rather than interpolated into the SQL text. The name
            // comes from a private switch over three literals and could not carry
            // an injection anyway, but SqlQueryRaw earns an EF1002 warning for the
            // shape of the call whatever the value's provenance — and this form is
            // no harder to read.
            //
            // The ::regclass cast is what lets nextval accept a text parameter:
            // nextval is declared over regclass, not over text.
            //
            // Aliased "Value" because that is the column name EF's scalar SqlQuery
            // binds to.
            var next = await _context.Database
                .SqlQuery<long>($"SELECT nextval({sequence}::regclass) AS \"Value\"")
                .SingleAsync(cancellationToken);

            // Six digits stays readable and does not truncate past a million — the
            // format simply grows a digit rather than wrapping.
            return $"{prefix}-{next:D6}";
        }

        private static string PrefixFor(DocumentKind kind) => kind switch
        {
            DocumentKind.PurchaseOrder => "PO",
            DocumentKind.GoodsReceipt => "GRN",
            _ => "PR"
        };

        internal static string SequenceFor(DocumentKind kind) => kind switch
        {
            DocumentKind.PurchaseOrder => "purchase_order_number_seq",
            DocumentKind.GoodsReceipt => "goods_receipt_number_seq",
            _ => "purchase_request_number_seq"
        };

        /// <summary>
        /// The scheme this replaced, kept for providers without sequences. The
        /// random suffix is what makes a same-second collision negligible without a
        /// round trip.
        /// </summary>
        private static string Fallback(string prefix)
        {
            var suffix = Convert.ToHexString(RandomNumberGenerator.GetBytes(3));

            return $"{prefix}-{DateTime.UtcNow:yyyyMMdd}-{suffix}";
        }
    }
}
