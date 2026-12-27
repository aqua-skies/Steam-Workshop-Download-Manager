namespace Swdm2.Steam.Prices;

using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>Optional request-scoped diagnostics; contains only error codes, never credentials or response bodies.</summary>
public interface IPriceFailureDetailsRouter
{
    Task<PriceQueryResult> GetSnapshotWithDetailsAsync(AppId appId, string? title, CancellationToken ct = default);
}

public sealed record PriceQueryResult(Result<PriceBundle, PriceError> Result, PriceFailureDetails? Failure);

/// <param name="ItadWasRequested">False when ITAD was skipped because no key was configured.</param>
public sealed record PriceFailureDetails(PriceError ItadError, PriceError AiError, bool ItadWasRequested);
