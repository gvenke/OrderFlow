namespace OrderFlow.Application.Abstractions;

public interface IOrderNotifications
{
    Task NotifyAsync(int orderId, CancellationToken cancellationToken);
}
