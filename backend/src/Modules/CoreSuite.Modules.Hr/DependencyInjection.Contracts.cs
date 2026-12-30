using CoreSuite.Modules.Hr.Features.ContractTemplates.CreateContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.GetContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.ListContractTemplates;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PreviewContractTemplate;
using CoreSuite.Modules.Hr.Features.ContractTemplates.PublishContractTemplateVersion;
using CoreSuite.Modules.Hr.Features.ContractTemplates.SetContractTemplateActive;
using CoreSuite.Modules.Hr.Features.Contracts.CancelContract;
using CoreSuite.Modules.Hr.Features.Contracts.CreateContract;
using CoreSuite.Modules.Hr.Features.Contracts.ListContracts;
using CoreSuite.Modules.Hr.Features.Contracts.SendContract;
using CoreSuite.Modules.Hr.Features.Contracts.SignContract;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static partial class DependencyInjection
{
    private static void AddContractSlices(IServiceCollection services)
    {
        // Contract slices.
        services.AddSingleton<IValidator<CreateContractRequest>, CreateContractValidator>();
        services.AddSingleton<IValidator<SignContractRequest>, SignContractValidator>();
        services.AddScoped<ListContractsHandler>();
        services.AddScoped<CreateContractHandler>();
        services.AddScoped<CancelContractHandler>();
        services.AddScoped<SendContractHandler>();
        services.AddScoped<SignContractHandler>();

        // Contract template slices.
        services.AddSingleton<IValidator<CreateContractTemplateRequest>, CreateContractTemplateValidator>();
        services.AddSingleton<IValidator<PublishContractTemplateVersionRequest>, PublishContractTemplateVersionValidator>();
        services.AddSingleton<IValidator<PreviewContractTemplateRequest>, PreviewContractTemplateValidator>();
        services.AddScoped<ListContractTemplatesHandler>();
        services.AddScoped<GetContractTemplateHandler>();
        services.AddScoped<CreateContractTemplateHandler>();
        services.AddScoped<PublishContractTemplateVersionHandler>();
        services.AddScoped<SetContractTemplateActiveHandler>();
        services.AddScoped<PreviewContractTemplateHandler>();
    }
}
