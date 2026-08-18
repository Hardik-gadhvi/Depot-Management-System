namespace Application.DTOs
{
    public class CreateStockIssueDto
    {
        public Guid DepotId { get; set; }
        public string Reason { get; set; } = null!;

        // IssuedByUserId deliberately removed: taken from the access token.

        public List<CreateStockIssueItemDto> Items { get; set; } = new();
    }
}
