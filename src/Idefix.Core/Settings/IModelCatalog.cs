namespace Idefix.Core.Settings;

public interface IModelCatalog
{
    Task<ModelListing> ListModelsAsync(LlmSettings settings, CancellationToken cancellationToken);
}
