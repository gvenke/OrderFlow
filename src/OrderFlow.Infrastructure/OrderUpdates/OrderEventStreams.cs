using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

using OrderFlow.Application.Abstractions;

namespace OrderFlow.Infrastructure.OrderUpdates;

public sealed class OrderEventStreams : IOrderNotifications
{
    private readonly ConcurrentDictionary<Channel<int>, int> _subscriptions = new();

    public async IAsyncEnumerable<int> SubscribeAsync(
        int orderId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateBounded<int>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropOldest });

        _subscriptions.TryAdd(channel, orderId);
        try
        {
            yield return orderId;

            await foreach (var changedOrderId in channel.Reader.ReadAllAsync(cancellationToken))
                yield return changedOrderId;
        }
        finally
        {
            _subscriptions.TryRemove(channel, out _);
        }
    }

    public Task NotifyAsync(int orderId, CancellationToken cancellationToken)
    {
        foreach (var (channel, subscribedOrderId) in _subscriptions)
        {
            if (subscribedOrderId == orderId)
                channel.Writer.TryWrite(orderId);
        }

        return Task.CompletedTask;
    }
}
