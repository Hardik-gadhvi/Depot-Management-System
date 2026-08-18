namespace Application.DTOs
{
    /// <summary>
    /// One depot/part stock balance, flattened for the overview grid so the
    /// client never has to walk navigation properties.
    /// </summary>
    public class StockBalanceDto
    {
        public Guid Id { get; set; }

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public Guid PartId { get; set; }
        public string PartCode { get; set; } = null!;
        public string PartName { get; set; } = null!;
        public string Unit { get; set; } = null!;

        public Guid CategoryId { get; set; }
        public string CategoryName { get; set; } = null!;

        public decimal AvailableQuantity { get; set; }

        /// <summary>
        /// The balance at which this part is reordered. Zero means not tracked, so
        /// the part never appears in the low-stock report however low it runs.
        /// </summary>
        public decimal ReorderLevel { get; set; }
    }
}
