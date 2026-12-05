using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace BbQ.ChatWidgets.Reporting.Live;

/// <summary>A host provider responsible for one registered dataset, including its scope predicates.</summary>
public interface ILiveDataset
{
    string DatasetId { get; }
    ValueTask<ReportDataset?> GetDatasetAsync(ReportScope scope, CancellationToken cancellation);
    ValueTask<IReadOnlyList<SavedReport>> GetPresetsAsync(ReportScope scope, CancellationToken cancellation);
    ValueTask<IReadOnlyList<ReportRow>> RunAsync(ReportScope scope, ReportQuery query, int limit, CancellationToken cancellation);
}

/// <summary>The host resolves authenticated identities independently of dataset selection.</summary>
public delegate ValueTask<ReportScope?> LiveScopeResolver(ClaimsPrincipal principal, CancellationToken cancellation);

public interface ILiveGridDataset : ILiveDataset
{
    ValueTask<ReportGridPage> GetPageAsync(ReportScope scope, ReportGridPageRequest request, CancellationToken cancellation);
}

public interface ILiveInputDataset : ILiveDataset
{
    ValueTask<IReadOnlyList<ReportInputOption>> GetInputOptionsAsync(ReportScope scope, ReportInputOptionsRequest request,
        int limit, CancellationToken cancellation);
}

public static class LiveReportingRegistration
{
    public static IServiceCollection AddLiveReporting<TDataset>(this IServiceCollection services)
        where TDataset : class, ILiveDataset
    {
        services.TryAddEnumerable(ServiceDescriptor.Scoped<ILiveDataset, TDataset>());
        services.TryAddScoped<IReportingSource, LiveReportingSource>();
        return services;
    }
}

internal sealed class LiveReportingSource(IEnumerable<ILiveDataset> datasets, LiveScopeResolver resolveScope)
    : IReportingGridSource, IReportingInputSource
{
    private readonly Dictionary<string, ILiveDataset> handlers = datasets.ToDictionary(x => x.DatasetId, StringComparer.Ordinal);

    public ValueTask<ReportScope?> ResolveScopeAsync(ClaimsPrincipal user, CancellationToken cancellation) =>
        resolveScope(user, cancellation);

    public async ValueTask<IReadOnlyList<ReportDataset>> GetDatasetsAsync(ReportScope scope, CancellationToken cancellation)
    {
        List<ReportDataset> catalog = [];
        foreach (var handler in handlers.Values)
        {
            var dataset = await handler.GetDatasetAsync(scope, cancellation);
            if (dataset is null) continue;
            if (dataset.Id != handler.DatasetId)
                throw new InvalidOperationException("A provider advertised an unregistered dataset.");
            catalog.Add(dataset);
        }
        return catalog;
    }

    public async ValueTask<IReadOnlyList<SavedReport>> GetPresetsAsync(ReportScope scope, CancellationToken cancellation)
    {
        List<SavedReport> presets = [];
        foreach (var handler in handlers.Values)
            presets.AddRange(await handler.GetPresetsAsync(scope, cancellation));
        return presets;
    }

    public ValueTask<IReadOnlyList<ReportRow>> RunAsync(ReportScope scope, ReportQuery query, int limit, CancellationToken cancellation) =>
        handlers[query.Dataset].RunAsync(scope, query, limit, cancellation);

    public ValueTask<ReportGridPage> GetPageAsync(ReportScope scope, ReportGridPageRequest request, CancellationToken cancellation) =>
        handlers[request.Query.Dataset] is ILiveGridDataset grid
            ? grid.GetPageAsync(scope, request, cancellation)
            : throw new InvalidOperationException("The dataset does not support paging.");

    public ValueTask<IReadOnlyList<ReportInputOption>> GetInputOptionsAsync(ReportScope scope, ReportInputOptionsRequest request,
        int limit, CancellationToken cancellation) =>
        handlers[request.Dataset] is ILiveInputDataset inputs
            ? inputs.GetInputOptionsAsync(scope, request, limit, cancellation)
            : ValueTask.FromResult<IReadOnlyList<ReportInputOption>>([]);
}
