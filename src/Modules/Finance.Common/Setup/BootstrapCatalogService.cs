using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Finance.Common.Setup;
public sealed partial class ScopeCatalogService
{
    private Task<ScopeDto> SaveBootstrap(string kind,ScopeWrite r,bool create,bool archive,HttpContext context,CancellationToken ct)
    {
        return store.WriteAsync(async token=>
        {
            var now=DateTime.UtcNow;
            ScopeDto dto;
            if(kind=="tenants")
            {
                var tenant=await store.Query<Tenant>().SingleOrDefaultAsync(x=>x.Id==scope.TenantId,token);
                if(create&&tenant!=null)throw new ApiException(409,"TenantAlreadyExists","Authenticated tenant already exists.");
                if(!create&&(tenant==null||r.Id!=scope.TenantId))throw new ApiException(404,"NotFound","Tenant not found.");
                if(create){tenant=new Tenant{Id=scope.TenantId,CreatedAt=now,CreatedBy=scope.UserId,Version=1};store.Add(tenant);}
                else {Api.RequireVersion(context,tenant!.Version);tenant.Version=checked(tenant.Version+1);tenant.ModifiedAt=now;tenant.ModifiedBy=scope.UserId;}
                if(archive)tenant!.IsActive=false;
                else
                {
                    var code=Api.NormalizeCode(r.Code);var name=r.Name?.Trim()??"";
                    if(name.Length is <1 or >200)throw new ApiException(422,"NameRequired","Name must contain 1 to 200 characters.","Name");
                    // A global unique tenant code is checked without querying another tenant's rows.
                    // Database uniqueness protects the code reservation; collision is translated by host.
                    var tz=string.IsNullOrWhiteSpace(r.TimeZoneId)?"UTC":r.TimeZoneId.Trim();
                    try{TimeZoneInfo.FindSystemTimeZoneById(tz);}catch(TimeZoneNotFoundException){throw new ApiException(422,"InvalidTimeZone","Unknown time zone.","TimeZoneId");}
                    if(string.IsNullOrWhiteSpace(r.Locale)||r.Locale.Length>20)throw new ApiException(422,"InvalidLocale","Locale maximum length is 20.","Locale");
                    try{CultureInfo.GetCultureInfo(r.Locale);}catch(CultureNotFoundException){throw new ApiException(422,"InvalidLocale","Unknown locale.","Locale");}
                    tenant!.Code=code;tenant.Name=name;tenant.TimeZoneId=tz;tenant.Locale=r.Locale;tenant.IsActive=r.IsActive;
                }
                dto=new ScopeDto {Id=tenant!.Id,Code=tenant.Code,Name=tenant.Name,IsActive=tenant.IsActive,Version=tenant.Version,TimeZoneId=tenant.TimeZoneId,Locale=tenant.Locale,Kind="Tenant"};
            }
            else
            {
                if(!await store.Query<Tenant>().AnyAsync(x=>x.Id==scope.TenantId&&x.IsActive,token))throw new ApiException(422,"TenantNotEligible","An active authenticated tenant must be bootstrapped first.");
                var currency=create?new Currency{Id=Guid.CreateVersion7(),TenantId=scope.TenantId,Version=1,CreatedAt=now,CreatedBy=scope.UserId}:await store.Query<Currency>().IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.Id==r.Id&&x.TenantId==scope.TenantId,token)??throw new ApiException(404,"NotFound","Currency not found.");
                if(!create){Api.RequireVersion(context,currency.Version);if(currency.IsDeleted&&!archive)throw new ApiException(409,"Archived","Archived currency cannot be edited.");currency.Version=checked(currency.Version+1);currency.ModifiedAt=now;currency.ModifiedBy=scope.UserId;}
                if((archive||!r.IsActive)&&await store.Query<Company>().AnyAsync(x=>x.TenantId==scope.TenantId&&x.DefaultCurrencyId==currency.Id&&x.IsActive&&!x.IsDeleted,token))throw new ApiException(409,"CurrencyInUse","Change active company defaults before retiring this currency.");
                if(archive){currency.IsActive=false;currency.IsDeleted=true;currency.DeletedAt=now;currency.DeletedBy=scope.UserId;}
                else
                {
                    var code=Api.NormalizeCode(r.Code,3);var name=r.Name?.Trim()??"";var symbol=r.Symbol?.Trim()??"";
                    if(code.Length!=3)throw new ApiException(422,"InvalidCurrencyCode","Currency code must contain three uppercase letters.","Code");
                    if(code.Any(x=>x is <'A' or >'Z'))throw new ApiException(422,"InvalidCurrencyCode","Currency code must contain three uppercase letters.","Code");
                    if(name.Length is <1 or >100||symbol.Length is <1 or >10||r.DecimalPlaces is <0 or >6)throw new ApiException(422,"InvalidCurrency","Name 1..100, symbol 1..10 and precision 0..6 are required.");
                    if(await store.Query<Currency>().IgnoreQueryFilters().AnyAsync(x=>x.TenantId==scope.TenantId&&x.Code==code&&x.Id!=currency.Id,token))throw new ApiException(409,"DuplicateCode","Currency code is reserved.","Code");
                    if(!create&&(currency.Code!=code||currency.DecimalPlaces!=r.DecimalPlaces))throw new ApiException(409,"CurrencyDefinitionImmutable","Currency code and precision cannot change after creation.");
                    currency.Code=code;currency.Name=name;currency.Symbol=symbol;currency.DecimalPlaces=r.DecimalPlaces;currency.IsActive=r.IsActive;
                }
                if(create)store.Add(currency);
                dto=new ScopeDto {Id=currency.Id,Code=currency.Code,Name=currency.Name,IsActive=currency.IsActive,IsDeleted=currency.IsDeleted,Version=currency.Version,Symbol=currency.Symbol,DecimalPlaces=currency.DecimalPlaces,Kind="Currency"};
            }
            await store.PublishAsync(new BootstrapReferenceChangedV1 {EventId=Guid.CreateVersion7(),TenantId=scope.TenantId,Id=dto.Id,Version=dto.Version,Kind=dto.Kind,Code=dto.Code,Name=dto.Name,IsActive=dto.IsActive,IsDeleted=dto.IsDeleted,TimeZoneId=dto.TimeZoneId,Locale=dto.Locale,Symbol=dto.Symbol,DecimalPlaces=dto.DecimalPlaces},token);
            await store.SaveChangesAsync(token);return dto;
        },ct);
    }
}
