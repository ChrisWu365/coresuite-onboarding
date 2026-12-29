using CoreSuite.Modules.Hr.DataExports;
using CoreSuite.Modules.Hr.Features.DataExport;
using CoreSuite.Modules.Hr.Features.DataExport.DownloadDataExport;
using CoreSuite.Modules.Hr.Features.DataExport.ListDataExports;
using CoreSuite.Modules.Hr.Features.DataExport.PrepareDataExport;
using FluentValidation;
using CoreSuite.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CoreSuite.Modules.Hr;

/// <summary>The registrations and the start-up step of the data export.</summary>
public static partial class DependencyInjection
{
    private static void AddDataExports(IServiceCollection services)
    {
        services.AddSingleton<IValidator<CreateDataExportRequest>, CreateDataExportValidator>();
        services.AddScoped<ITenantDataEraser, DataDeletion.TenantDataEraser>();
        services.AddScoped<ListDataExportsHandler>();
        services.AddScoped<PrepareDataExportHandler>();
        services.AddScoped<DownloadDataExportHandler>();
        services.AddSingleton(new ExportLimits());
        services.AddSingleton(provider => new ExportSlots(provider.GetService<TimeProvider>() ?? TimeProvider.System));
        services.AddSingleton<ExportTickets>();
        services.AddSingleton(provider => new ExportRuntime(
            provider.GetRequiredService<ExportSlots>(), provider.GetRequiredService<ExportLimits>(),
            provider.GetRequiredService<ExportTickets>(), provider.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping));
    }

    // An export that was running when the process ended can never finish (AC-51.17).
    private static async Task FailInterruptedExportsAsync(HrDbContext db)
    {
        foreach (var export in await db.DataExports.Where(row => row.Status == DataExportStatus.Running).ToListAsync())
        {
            export.Fail(DateTimeOffset.UtcNow);
        }

        await db.SaveChangesAsync();
    }
}
