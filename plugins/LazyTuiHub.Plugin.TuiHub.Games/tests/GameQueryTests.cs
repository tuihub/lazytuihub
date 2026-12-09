using LazyTuiHub.Plugin.TuiHub.Games.Desktop;
using Xunit;

namespace LazyTuiHub.Tests;

public sealed class GameQueryTests
{
    [Fact]
    public async Task OnlyTheCurrentReadCanPublishRegardlessOfCompletionOrder()
    {
        int[] requests = [0, 1, 2];
        var orders =
            from first in requests
            from second in requests
            where second != first
            from third in requests
            where third != first && third != second
            select new[] { first, second, third };

        foreach (var order in orders)
        {
            var target = new LatestGameQuery();
            var reads = requests
                .Select(_ => new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously))
                .ToArray();
            var results = reads.Select(read => target.ReadAsync(read.Task)).ToArray();
            foreach (var index in order)
            {
                if (index == 1)
                    reads[index].SetException(new IOException());
                else
                    reads[index].SetResult($"result {index}");
                Assert.Equal(index == requests[^1] ? "result 2" : null, await results[index]);
            }
        }
    }
}
