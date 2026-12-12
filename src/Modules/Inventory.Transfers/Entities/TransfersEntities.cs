namespace OberstoneERP.Modules.Inventory.Transfers.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

public class StockTransfer : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string TransferNumber { get; set; } = string.Empty;
    public Guid FromWarehouseId { get; set; }
    public Guid ToWarehouseId { get; set; }
    public DateTime TransferDate { get; set; }
    public DateTime? ReceivedDate { get; set; }
    public TransferStatus Status { get; set; } = TransferStatus.Draft;
    public string? Notes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<StockTransferLine> Lines { get; set; } = [];
}

public class StockTransferLine : BaseEntity
{
    public Guid StockTransferId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public Guid? FromBinLocationId { get; set; }
    public Guid? ToBinLocationId { get; set; }
    public string? LotNumber { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual StockTransfer StockTransfer { get; set; } = null!;
}

public enum TransferStatus { Draft = 0, InTransit = 1, Received = 2, Partial = 3, Cancelled = 4 }
