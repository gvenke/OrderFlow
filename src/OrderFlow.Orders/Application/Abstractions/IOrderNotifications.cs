namespace OrderFlow.Application.Abstractions;

public interface IOrderNotifications
{
    Task NotifyAsync(int orderId, string status, CancellationToken cancellationToken);
}
