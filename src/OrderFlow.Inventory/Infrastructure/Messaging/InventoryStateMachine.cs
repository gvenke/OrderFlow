using MassTransit;
using OrderFlow.SharedContracts.Events;

namespace OrderFlow.Inventory.Infrastructure.Messaging;

public class InventoryState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }
    public string CurrentState { get; set; } = string.Empty;
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}

public class InventoryStateMachine : MassTransitStateMachine<InventoryState>
{
    private static readonly Uri InventoryQueue = new("queue:inventory");

    public State AwaitingInventory { get; private set; } = null!;
    public State Allocated { get; private set; } = null!;
    public State Committing { get; private set; } = null!;
    public State Releasing { get; private set; } = null!;

    public Event<StartInventoryWorkflow> Start { get; private set; } = null!;
    public Event<RetryInventoryAllocation> Retry { get; private set; } = null!;
    public Event<InventoryAllocationSucceeded> AllocationSucceeded { get; private set; } = null!;
    public Event<CloseInventoryWorkflow> Close { get; private set; } = null!;
    public Event<InventoryCommitted> Committed { get; private set; } = null!;
    public Event<InventoryReleased> Released { get; private set; } = null!;

    public InventoryStateMachine()
    {
        InstanceState(x => x.CurrentState);
        Event(() => Start, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Retry, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => AllocationSucceeded, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Close, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Committed, x => x.CorrelateById(c => c.Message.CorrelationId));
        Event(() => Released, x => x.CorrelateById(c => c.Message.CorrelationId));

        Initially(
            When(Start)
                .Then(c =>
                {
                    c.Saga.ProductId = c.Message.ProductId;
                    c.Saga.Quantity = c.Message.Quantity;
                })
                .Send(InventoryQueue, c => Reserve(c.Saga))
                .TransitionTo(AwaitingInventory),
            Release());

        During(AwaitingInventory,
            When(Retry).Send(InventoryQueue, c => Reserve(c.Saga)),
            When(AllocationSucceeded)
                .Publish(c => new InventoryReserved(c.Saga.CorrelationId))
                .TransitionTo(Allocated));

        During(AwaitingInventory, Allocated, Release());

        During(Allocated, When(Close, c => !c.Message.Release)
            .Send(InventoryQueue, c => new CommitInventory(c.Saga.CorrelationId))
            .TransitionTo(Committing));

        During(Committing, When(Committed)
            .Publish(c => new InventoryWorkflowClosed(c.Saga.CorrelationId))
            .Finalize());

        During(Releasing, When(Released)
            .Publish(c => new InventoryWorkflowClosed(c.Saga.CorrelationId))
            .Finalize());

        OnUnhandledEvent(c => c.Ignore());
        SetCompletedWhenFinalized();
    }

    private EventActivityBinder<InventoryState, CloseInventoryWorkflow> Release()
    {
        return When(Close, c => c.Message.Release)
            .Send(InventoryQueue, c => new ReleaseInventory(c.Saga.CorrelationId))
            .TransitionTo(Releasing);
    }

    private static ReserveInventory Reserve(InventoryState state) =>
        new(state.CorrelationId, state.ProductId, state.Quantity);
}
