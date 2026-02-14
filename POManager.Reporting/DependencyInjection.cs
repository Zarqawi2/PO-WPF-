using Microsoft.Extensions.DependencyInjection;
using POManager.Core.Abstractions;
using POManager.Reporting.Services;

namespace POManager.Reporting;

public static class DependencyInjection
{
    public static IServiceCollection AddReportingLayer(this IServiceCollection services)
    {
        services.AddSingleton<IPdfReportService, PdfReportService>();
        return services;
    }
}
