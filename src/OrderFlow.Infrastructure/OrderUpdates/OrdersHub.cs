using System.Globalization;
using Microsoft.AspNetCore.SignalR;

using OrderFlow.Application.Abstractions;

namespace OrderFlow.Infrastructure.OrderUpdates;

public class OrdersHub : Hub
{
    public async Task Subscribe(int orderId)
    {
        var orderKey = orderId.ToString(CultureInfo.InvariantCulture);
        if (Context.User is not { } user ||
            !user.Identities.Any(identity =>
                identity.IsAuthenticated && identity.HasClaim("order_id", orderKey)))
        {
            throw new HubException("Order unavailable.");
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId, GroupName(orderId), Context.ConnectionAborted);
    }

    public Task Unsubscribe(int orderId)
    {
        return Groups.RemoveFromGroupAsync(
            Context.ConnectionId, GroupName(orderId), Context.ConnectionAborted);
    }

    internal static string GroupName(int orderId) =>
        FormattableString.Invariant($"order:{orderId}");
}

public class SignalROrderNotifications(IHubContext<OrdersHub> hub)
    : IOrderNotifications
{
    public Task NotifyAsync(int orderId, string status, CancellationToken cancellationToken)
    {
        return hub.Clients.Group(OrdersHub.GroupName(orderId))
            .SendAsync("OrderChanged", new { orderId, status }, cancellationToken);
    }
}
