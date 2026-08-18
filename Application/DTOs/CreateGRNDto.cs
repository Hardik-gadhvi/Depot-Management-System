namespace Application.DTOs
{
    public class CreateGRNDto
    {
        public Guid PurchaseOrderId { get; set; }
        public Guid DepotId { get; set; }

        // ReceivedByUserId deliberately removed: the receiver is taken from the
        // access token. Goods receipts post stock, so attribution must not be
        // something the caller can choose.

        /// <summary>
        /// Optional caller-supplied key making a retry safe. Resending the same
        /// key returns the original receipt instead of posting stock twice — the
        /// answer to a client that times out and retries after the server has
        /// already committed.
        /// </summary>
        public string? IdempotencyKey { get; set; }

        public List<CreateGRNItemDto> Items { get; set; } = new();
    }
}
