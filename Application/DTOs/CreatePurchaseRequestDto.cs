namespace Application.DTOs
{
    public class CreatePurchaseRequestDto
    {
        public Guid DepotId { get; set; }

        // RequestedByUserId deliberately removed: the requester is taken from the
        // access token. Accepting it here let any caller raise a request in
        // somebody else's name.

        /// <summary>
        /// When true the request goes straight to Submitted, skipping Draft.
        /// Depots that prepare a request in one sitting should not have to make
        /// two calls, but the Draft stage stays available for longer work.
        /// </summary>
        public bool SubmitImmediately { get; set; }

        public List<CreatePurchaseRequestItemDto> Items { get; set; } = new();
    }
}
