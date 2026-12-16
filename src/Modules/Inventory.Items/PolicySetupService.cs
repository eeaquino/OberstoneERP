using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Entities;
namespace OberstoneERP.Modules.Inventory.Items;
public sealed partial class PartSetupService
{
    internal static void Quantities(decimal? safety,decimal? min,decimal? reorder,decimal? max)
    {
        Precision(safety,"safetyStockQty",4,100000000000000m);Precision(min,"minStockQty",4,100000000000000m);Precision(reorder,"reorderPointQty",4,100000000000000m);Precision(max,"maxStockQty",4,100000000000000m);
        Error(safety<0,"NonnegativeRequired","safetyStockQty","Must be nonnegative.");Error(min<0,"NonnegativeRequired","minStockQty","Must be nonnegative.");Error(reorder<0,"NonnegativeRequired","reorderPointQty","Must be nonnegative.");Error(max<0,"NonnegativeRequired","maxStockQty","Must be nonnegative.");Error(min>reorder||min>max||reorder>max,"InvalidStockRange","reorderPointQty","Require min <= reorder <= max where provided.");
    }
    internal static void Integral(Item part,PolicySave body)
    {
        if(part.SerialTracking==SerialTrackingLevel.None)return;
        foreach(var field in new[]{("safetyStockQty",body.SafetyStockQty),("minStockQty",body.MinStockQty),("reorderPointQty",body.ReorderPointQty),("maxStockQty",body.MaxStockQty)})Error(field.Item2.HasValue&&decimal.Truncate(field.Item2.Value)!=field.Item2,"IntegralRequired",field.Item1,"Serial quantities must be integral.");
    }
    internal void Bin(List<ValidationIssue> issues,Guid? id,string field,Guid warehouse,string use)
    {
        if(!id.HasValue)return;Ref(issues,id.Value,"Bin",field,warehouse);var row=References.SingleOrDefault(x=>x.Id==id&&x.Kind=="Bin");
        // Published StorageBinType values; unknown types block eligibility.
        if(row?.BinType==null)issues.Add(new(field,"ReferenceNotReady","Bin-use eligibility unknown."));
        else if(use=="Receiving"?row.BinType is not (0 or 3):use=="Shipping"?row.BinType is not (0 or 4):use=="Pick"?row.BinType is not (0 or 1 or 9):row.BinType is not (0 or 2 or 9))issues.Add(new(field,"IncompatibleBin","Bin type is incompatible with the selected use."));
    }
}
