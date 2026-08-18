using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public enum DocumentKind
    {
        PurchaseRequest = 1,
        PurchaseOrder = 2,
        GoodsReceipt = 3
    }

    /// <summary>
    /// Allocates the number printed on a document.
    ///
    /// An interface because allocation is a property of the store, not of the
    /// business: PostgreSQL has sequences and the provider the tests run on does
    /// not. That is a different kind of difference from, say, computing a total —
    /// the answer to "what is this order worth" must not depend on the database,
    /// while "how do I reserve the next number" legitimately does.
    /// </summary>
    public interface IDocumentNumberGenerator
    {
        Task<string> NextAsync(DocumentKind kind, CancellationToken cancellationToken = default);
    }
}
