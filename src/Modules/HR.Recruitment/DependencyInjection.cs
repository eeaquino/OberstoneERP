using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace OberstoneERP.Modules.HR.Recruitment;

public static class RecruitmentModuleRegistration
{
    public static IServiceCollection AddRecruitmentModule (this IServiceCollection services)
    {
        return services;
    }

    public static ModelBuilder AddRecruitmentEntities (this ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(RecruitmentModuleRegistration).Assembly);
        return modelBuilder;
    }
}
