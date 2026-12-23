using MassTransit;
using OrderFlow.Inventory.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using OrderFlow.SharedContracts.Events;
using OrderFlow.Inventory.Domain;
using OrderFlow.Inventory.Infrastructure.Persistence;

namespace OrderFlow.Inventory.Infrastructure.Messaging.Consumers;

public class InventoryConsumer(InventoryDbContext db) :
    IConsumer<ReserveInventory>,
    IConsumer<ReleaseInventory>,
    IConsumer<InventoryStockUpdated>,
    IConsumer<CommitInventory>
{
    public async Task Consume(ConsumeContext<ReserveInventory> context)
    {
        var message = context.Message;
        var cancellationToken = context.CancellationToken;

        var reservation = await db.Reservations.SingleOrDefaultAsync(
            x => x.CorrelationId == message.CorrelationId, cancellationToken);

        if (reservation is null)
        {
            var reason = await TryReserveAsync(message, cancellationToken);

            reservation = InventoryReservation.Record(
                message.CorrelationId, message.ProductId, message.Quantity, reason);

            db.Reservations.Add(reservation);
            await db.SaveChangesAsync(cancellationToken);
        }

        else if (reservation.Status == ReservationStatus.Rejected)
        {
            reservation.RecordRetry(await TryReserveAsync(message, cancellationToken));
            await db.SaveChangesAsync(cancellationToken);
        }

        if (reservation.Status == ReservationStatus.Reserved)
        {
            await context.Publish(
                new InventoryAllocationSucceeded(message.CorrelationId), cancellationToken);
            return;
        }
    }

    public async Task Consume(ConsumeContext<ReleaseInventory> context)
    {
        var correlationId = context.Message.CorrelationId;
        var cancellationToken = context.CancellationToken;

        var reservation = await db.Reservations.SingleOrDefaultAsync(
            x => x.CorrelationId == correlationId, cancellationToken);

        if (reservation is null)
        {
            // Cancellation can reach Inventory before the reservation command.
            db.Reservations.Add(InventoryReservation.RecordEarlyRelease(correlationId));
        }
        else
        {
            if (reservation.Status == ReservationStatus.Reserved)
            {
                var stock = await db.StockItems.SingleAsync(
                    x => x.ProductId == reservation.ProductId, cancellationToken);

                stock.Return(reservation.Quantity);
                await context.Publish(new InventoryStockUpdated(stock.ProductId), cancellationToken);
            }

            reservation.Release();
        }

        await db.SaveChangesAsync(cancellationToken);
        await context.Publish(new InventoryReleased(correlationId), cancellationToken);
    }

    public async Task Consume(ConsumeContext<CommitInventory> context)
    {
        var correlationId = context.Message.CorrelationId;
        var token = context.CancellationToken;
        var reservation = await db.Reservations.SingleAsync(x => x.CorrelationId == correlationId, token);
        reservation.Commit();

        if (reservation.Status != ReservationStatus.Committed)
            throw new InvalidOperationException("Only allocated inventory can be committed.");

        await db.SaveChangesAsync(token);
        await context.Publish(new InventoryCommitted(correlationId), token);
    }

    public async Task Consume(ConsumeContext<InventoryStockUpdated> context)
    {
        var waiting = await db.Set<InventoryState>()
            .Where(state => state.ProductId == context.Message.ProductId &&
                state.CurrentState == nameof(InventoryStateMachine.AwaitingInventory))
            .Join(db.Reservations.Where(reservation => reservation.Status == ReservationStatus.Rejected),
                state => state.CorrelationId,
                reservation => reservation.CorrelationId,
                (state, reservation) => state)
            .Select(state => state.CorrelationId)
            .ToListAsync(context.CancellationToken);

        foreach (var correlationId in waiting)
            await context.Publish(new RetryInventoryAllocation(correlationId), context.CancellationToken);
    }

    private async Task<string?> TryReserveAsync(ReserveInventory command, CancellationToken cancellationToken)
    {
        if (command.ProductId == Guid.Empty || command.Quantity <= 0)
            return "The reservation requires a product and a positive quantity.";

        var stock = await db.StockItems
            // Keep a missing product key locked until the rejection is recorded.
            .FromSqlInterpolated($"SELECT * FROM [StockItems] WITH (UPDLOCK, HOLDLOCK) WHERE [ProductId] = {command.ProductId}")
            .SingleOrDefaultAsync(cancellationToken);

        if (stock is null)
            return "The product is missing from Inventory.";

        return stock.TryReserve(command.Quantity)
            ? null
            : "Insufficient available stock.";
    }
}
