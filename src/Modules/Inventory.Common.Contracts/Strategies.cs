namespace OberstoneERP.Modules.Inventory.Common.Contracts;
/// <summary>Stable wire values matching the authoritative catalog strategy codes.</summary>
public enum PutawayStrategy { None=0,FixedBin=1,NearestBin=2,RandomWithConfirmation=3,BulkThenPick=4,ZoneBased=5 }
public enum PickStrategy { FIFO=0,LIFO=1,FEFO=2,BOMBased=3,ZoneBased=4,PickByLine=5 }
