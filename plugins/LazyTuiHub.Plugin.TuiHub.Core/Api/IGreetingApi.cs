using LazyTuiHub.Api.Greeting.V1;

namespace LazyTuiHub.Plugin.TuiHub.Core.Api;

public interface IGreetingApi
{
    Task<GenerateGreetingResponse> GenerateGreetingAsync(
        GenerateGreetingRequest request,
        CancellationToken cancellationToken = default
    );
}
