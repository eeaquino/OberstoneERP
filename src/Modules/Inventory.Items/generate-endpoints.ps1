$header = @'
using FastEndpoints;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Inventory.Items.Endpoints;

'@
$out = $header
function AddEndpoint($name,$req,$res,$verb,$route,$expr,$created=$false) {
    $global:out += "public sealed class $name(PartSetupService service) : Endpoint<$req, $res>`n{`n    public override void Configure() { $verb(`"$route`"); }`n    public override async Task HandleAsync($req request, CancellationToken ct)`n    {`n        var result = $expr;`n"
    if($created) {
        if($res -eq 'PartDto') { $location='"/api/v1/inventory/parts/" + result.Id' }
        elseif($res -eq 'RevisionDto') { $location='"/api/v1/inventory/parts/" + result.PartId + "/revisions/" + result.Id' }
        else { $location='HttpContext.Request.Path.Value + "/" + result.Id' }
        $global:out += "        HttpContext.Response.Headers.Location = $location;`n        await Send.ResponseAsync(result, 201, ct);`n"
    } else { $global:out += "        await Send.OkAsync(result, ct);`n" }
    $global:out += "    }`n}`n`n"
}
AddEndpoint 'PartsListEndpoint' 'ListRequest' 'PageResult<PartDto>' 'Get' '/api/v1/inventory/parts' 'service.List(request)'
AddEndpoint 'PartsHydrateEndpoint' 'ListRequest' 'PageResult<PartDto>' 'Get' '/api/v1/inventory/parts/hydrate' 'service.List(request withInactive())'
# replaced below: request is a class, hydration explicitly includes inactive.
$out=$out.Replace('service.List(request withInactive())','service.HydrateParts(request)')
AddEndpoint 'PartGetEndpoint' 'ListRequest' 'PartDto' 'Get' '/api/v1/inventory/parts/{id:guid}' 'service.Get(Route<Guid>("id"), HttpContext)'
AddEndpoint 'PartCreateEndpoint' 'PartSave' 'PartDto' 'Post' '/api/v1/inventory/parts' 'await service.Save(null, request, HttpContext, ct)' $true
AddEndpoint 'PartUpdateEndpoint' 'PartSave' 'PartDto' 'Put' '/api/v1/inventory/parts/{id:guid}' 'await service.Save(Route<Guid>("id"), request, HttpContext, ct)'
foreach($action in @('Activate','Deactivate','Clone','Archive','Lifecycle')) { AddEndpoint "Part${action}Endpoint" 'ActionSave' 'PartDto' 'Post' "/api/v1/inventory/parts/{id:guid}/$($action.ToLowerInvariant())" "await service.Action(Route<Guid>(`"id`"), `"$action`", request, HttpContext, ct)" ($action -eq 'Clone') }
foreach($catalog in @(@('Group','item-groups','true'),@('Family','product-families','false'))) {
    $n=$catalog[0];$route='/api/v1/inventory/'+$catalog[1];$g=$catalog[2]
    AddEndpoint "${n}ListEndpoint" 'ListRequest' 'PageResult<CatalogDto>' 'Get' $route "service.CatalogList($g, request)"
    AddEndpoint "${n}HydrateEndpoint" 'ListRequest' 'PageResult<CatalogDto>' 'Get' "$route/hydrate" "service.HydrateCatalog($g, request)"
    AddEndpoint "${n}OptionsEndpoint" 'ListRequest' 'PageResult<OptionDto>' 'Get' "$route/options" "service.CatalogOptions($g, request)"
    AddEndpoint "${n}GetEndpoint" 'ListRequest' 'CatalogDto' 'Get' "$route/{id:guid}" "service.CatalogGet($g, Route<Guid>(`"id`"), HttpContext)"
    AddEndpoint "${n}CreateEndpoint" 'CatalogSave' 'CatalogDto' 'Post' $route "await service.CatalogSave($g, null, request, HttpContext, ct)" $true
    AddEndpoint "${n}UpdateEndpoint" 'CatalogSave' 'CatalogDto' 'Put' "$route/{id:guid}" "await service.CatalogSave($g, Route<Guid>(`"id`"), request, HttpContext, ct)"
}
AddEndpoint 'RevisionListEndpoint' 'ListRequest' 'PageResult<RevisionDto>' 'Get' '/api/v1/inventory/parts/{partId:guid}/revisions' 'service.RevisionList(Route<Guid>("partId"), request)'
AddEndpoint 'RevisionHydrateEndpoint' 'ListRequest' 'PageResult<RevisionDto>' 'Get' '/api/v1/inventory/parts/{partId:guid}/revisions/hydrate' 'service.HydrateRevisions(Route<Guid>("partId"), request)'
AddEndpoint 'RevisionGetEndpoint' 'ListRequest' 'RevisionDto' 'Get' '/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}' 'service.RevisionGet(Route<Guid>("partId"), Route<Guid>("id"), HttpContext)'
AddEndpoint 'RevisionOptionsEndpoint' 'ListRequest' 'PageResult<OptionDto>' 'Get' '/api/v1/inventory/parts/{partId:guid}/revisions/options' 'service.RevisionOptions(Route<Guid>("partId"), request)'
AddEndpoint 'EffectiveRevisionEndpoint' 'ListRequest' 'RevisionDto?' 'Get' '/api/v1/inventory/parts/{partId:guid}/revisions/effective' 'service.EffectiveRevision(Route<Guid>("partId"), request.Date ?? DateOnly.FromDateTime(DateTime.UtcNow))'
AddEndpoint 'RevisionCreateEndpoint' 'RevisionSave' 'RevisionDto' 'Post' '/api/v1/inventory/parts/{partId:guid}/revisions' 'await service.RevisionSave(Route<Guid>("partId"), null, request, HttpContext, ct)' $true
AddEndpoint 'RevisionUpdateEndpoint' 'RevisionSave' 'RevisionDto' 'Put' '/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}' 'await service.RevisionSave(Route<Guid>("partId"), Route<Guid>("id"), request, HttpContext, ct)'
foreach($a in @('Submit','Approve','Reject','ReturnToDraft','Release','Obsolete','Clone')) { $slug=if($a -eq 'ReturnToDraft'){'return-to-draft'}else{$a.ToLowerInvariant()};AddEndpoint "Revision${a}Endpoint" 'ActionSave' 'RevisionDto' 'Post' "/api/v1/inventory/parts/{partId:guid}/revisions/{id:guid}/$slug" "await service.RevisionAction(Route<Guid>(`"partId`"), Route<Guid>(`"id`"), `"$a`", request, HttpContext, ct)" ($a -eq 'Clone') }
foreach($policy in @(@('Site','sites','true'),@('Warehouse','warehouses','false'))) {
    $n=$policy[0];$route='/api/v1/inventory/parts/{partId:guid}/'+$policy[1];$g=$policy[2]
    AddEndpoint "${n}PolicyListEndpoint" 'ListRequest' 'PageResult<PolicyDto>' 'Get' $route "service.PolicyList(Route<Guid>(`"partId`"), $g, request)"
    AddEndpoint "${n}PolicyGetEndpoint" 'ListRequest' 'PolicyDto' 'Get' "$route/{id:guid}" "service.PolicyGet(Route<Guid>(`"partId`"), $g, Route<Guid>(`"id`"), HttpContext)"
    AddEndpoint "${n}PolicyCreateEndpoint" 'PolicySave' 'PolicyDto' 'Post' $route "await service.PolicySave(Route<Guid>(`"partId`"), $g, null, request, HttpContext, ct)" $true
    AddEndpoint "${n}PolicyUpdateEndpoint" 'PolicySave' 'PolicyDto' 'Put' "$route/{id:guid}" "await service.PolicySave(Route<Guid>(`"partId`"), $g, Route<Guid>(`"id`"), request, HttpContext, ct)"
}
foreach($resource in @('Barcode','Alternative')) {
    $route='/api/v1/inventory/parts/{partId:guid}/'+$resource.ToLowerInvariant()+'s'
    AddEndpoint "${resource}ListEndpoint" 'ListRequest' "PageResult<${resource}Dto>" 'Get' $route "service.${resource}List(Route<Guid>(`"partId`"), request)"
    AddEndpoint "${resource}GetEndpoint" 'ListRequest' "${resource}Dto" 'Get' "$route/{id:guid}" "service.${resource}Get(Route<Guid>(`"partId`"), Route<Guid>(`"id`"), HttpContext)"
    AddEndpoint "${resource}CreateEndpoint" "${resource}Save" "${resource}Dto" 'Post' $route "await service.${resource}Save(Route<Guid>(`"partId`"), null, request, HttpContext, ct)" $true
    AddEndpoint "${resource}UpdateEndpoint" "${resource}Save" "${resource}Dto" 'Put' "$route/{id:guid}" "await service.${resource}Save(Route<Guid>(`"partId`"), Route<Guid>(`"id`"), request, HttpContext, ct)"
}
[System.IO.File]::WriteAllText((Join-Path $PSScriptRoot 'SetupEndpoints.cs'),$out)
