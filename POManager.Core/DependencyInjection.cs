using Microsoft.Extensions.DependencyInjection;
using POManager.Core.Abstractions;
using POManager.Core.Validation;
using FluentValidation;
using POManager.Core.Entities;

namespace POManager.Core;

public static class DependencyInjection
{
    public static IServiceCollection AddCoreServices(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<PurchaseOrder>, PurchaseOrderValidator>();
        return services;
    }
}
