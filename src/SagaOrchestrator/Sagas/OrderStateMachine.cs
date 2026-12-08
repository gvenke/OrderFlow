using MassTransit;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using OrderFlow.SharedContracts.Constants;
using OrderFlow.SharedContracts.Events;
using SagaOrchestrator.Persistence;
﻿using MassTransit;

namespace SagaOrchestrator.Sagas;

public class OrderState : SagaStateMachineInstance
{
    public Guid CorrelationId { get; set; }

    public string CurrentState { get; set; } = string.Empty;

    public Guid ProductId { get; set; }

    public int Quantity { get; set; }

    public DateTime SubmittedAtUtc { get; set; }

    public DateTime? InventoryDeadlineUtc { get; set; }

    public int InventoryAttempts { get; set; }

    public string? InventoryRecoveryReason { get; set; }

    public void StartInventoryOperation()
    {
        InventoryAttempts = 0;
        InventoryRecoveryReason = null;
        RecordInventoryAttempt();
    }

    public void RecordInventoryAttempt()
    {
        InventoryAttempts++;
        InventoryDeadlineUtc = DateTime.UtcNow.AddSeconds(15);
    }

    public void ClearInventoryRecovery()
    {
        InventoryDeadlineUtc = null;
        InventoryRecoveryReason = null;
    }
}

public class OrderStateMap : SagaClassMap<OrderState>
{
    protected override void Configure(EntityTypeBuilder<OrderState> entity, ModelBuilder model)
    {
        entity.ToTable("OrderSagaStates");

        entity.Property(x => x.CurrentState)
            .HasMaxLength(64);

        entity.Property(x => x.ProductId)
            .IsRequired();

        entity.Property(x => x.Quantity)
            .IsRequired();

        entity.Property(x => x.SubmittedAtUtc)
            .IsRequired();

        entity.HasIndex(x => x.InventoryDeadlineUtc)
            .HasFilter("[InventoryDeadlineUtc] IS NOT NULL");
        entity.Property(x => x.InventoryRecoveryReason).HasMaxLength(200);
    }
}

public class OrderStateDefinition
    : SagaDefinition<OrderState>
{
    public OrderStateDefinition()
    {
        Endpoint(e =>
        {
            e.Name = "order-saga";
            e.ConcurrentMessageLimit = 8;
        });
    }

    protected override void ConfigureSaga(IReceiveEndpointConfigurator endpointConfigurator, ISagaConfigurator<OrderState> sagaConfigurator, IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r =>
            r.Intervals(
                100,
                500,
                1000,
                2000));

        endpointConfigurator
            .UseEntityFrameworkOutbox<SagaOrchestratorDbContext>(
                context);
    }
}

public class OrderStateMachine : MassTransitStateMachine<OrderState>
{
    private static readonly Uri InventoryQueue = new("queue:inventory");
    private static readonly Uri PaymentSagaQueue = new($"queue:{Constants.Saga}");
    private const int MaxInventoryAttempts = 3;

    public State AwaitingInventory { get; private set; } = null!;
    public State AwaitingPaymentAuthorization { get; private set; } = null!;
    public State AwaitingCheckoutSubmission { get; private set; } = null!;
    public State ReadyForShipping { get; private set; } = null!;
    public State AwaitingPayment { get; private set; } = null!;
    public State ReleasingInventory { get; private set; } = null!;
    public State ReservationNeedsRecovery { get; private set; } = null!;
    public State ReleaseNeedsRecovery { get; private set; } = null!;

    public Event<OrderReservationRequested> OrderReservationRequested { get; private set; } = null!;
    public Event<PaymentAuthorized> PaymentAuthorizationConfirmed { get; private set; } = null!;
    public Event<OrderCheckoutSubmitted> OrderCheckoutSubmitted { get; private set; } = null!;
    public Event<OrderSubmitted> OrderSubmitted { get; private set; } = null!;
    public Event<InventoryReserved> InventoryReserved { get; private set; } = null!;
    public Event<InventoryRejected> InventoryRejected { get; private set; } = null!;
    public Event<OrderCancellationRequested> OrderCancellationRequested { get; private set; } = null!;
    public Event<InventoryReleased> InventoryReleased { get; private set; } = null!;
    public Event<InventoryDeadlineExpired> InventoryDeadlineExpired { get; private set; } = null!;
    public Event<Fault<ReserveInventory>> ReserveInventoryFaulted { get; private set; } = null!;
    public Event<Fault<ReleaseInventory>> ReleaseInventoryFaulted { get; private set; } = null!;

    public OrderStateMachine()
    {
        InstanceState(x => x.CurrentState);

        Event(() => OrderReservationRequested, x =>
            x.CorrelateById(context => context.Message.CorrelationId));

        Event(() => PaymentAuthorizationConfirmed, options =>
        {
            options.CorrelateById(context => context.Message.CorrelationId);
            options.OnMissingInstance(missing => missing.Discard());
        });

        Event(() => OrderCheckoutSubmitted, x =>
        {
            x.CorrelateById(context => context.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => OrderSubmitted, x =>
            x.CorrelateById(context => context.Message.CorrelationId));

        Event(() => OrderCancellationRequested, x =>
            x.CorrelateById(context => context.Message.CorrelationId));

        Event(() => InventoryReserved, x =>
        {
            x.CorrelateById(context => context.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => InventoryRejected, x =>
        {
            x.CorrelateById(context => context.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => InventoryReleased, x =>
        {
            x.CorrelateById(context => context.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => InventoryDeadlineExpired, x =>
        {
            x.CorrelateById(context => context.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => ReserveInventoryFaulted, x =>
        {
            x.CorrelateById(context => context.Message.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Event(() => ReleaseInventoryFaulted, x =>
        {
            x.CorrelateById(context => context.Message.Message.CorrelationId);
            x.OnMissingInstance(m => m.Discard());
        });

        Initially(
            BeginReservation(OrderReservationRequested, message => (message.ProductId, message.Quantity)),
            // Handle reservation requests already published by the previous submission flow.
            BeginReservation(OrderSubmitted, message => (message.ProductId, message.Quantity)),
            BeginRelease());

        During(AwaitingInventory,
            RetryInventory(ReservationNeedsRecovery, retry =>
                retry.Send(InventoryQueue, context => Reserve(context.Saga))),
            When(ReserveInventoryFaulted)
                .Then(context => context.Saga.InventoryRecoveryReason = "ReserveInventory faulted."));

        During(AwaitingInventory, ReservationNeedsRecovery,
            Ignore(OrderSubmitted),
            Ignore(OrderReservationRequested),
            Ignore(ReleaseInventoryFaulted),
            When(InventoryReserved)
                .Then(context => context.Saga.ClearInventoryRecovery())
                // Checkout becomes available after inventory confirms the reservation.
                .Publish(context => new OrderReadyForPayment(context.Saga.CorrelationId))
                .TransitionTo(AwaitingPayment),
            When(InventoryRejected)
                .Publish(context => new OrderFailed(
                    context.Saga.CorrelationId, context.Message.Reason))
                .Finalize(),
            BeginRelease());

        // Either submission or authorization can arrive first.
        During(AwaitingPayment,
            When(OrderCheckoutSubmitted)
                .Then(context => context.Saga.SubmittedAtUtc = DateTime.UtcNow)
                .Send(PaymentSagaQueue, context => new AuthorizePayment(context.Saga.CorrelationId))
                .TransitionTo(AwaitingPaymentAuthorization),
            When(PaymentAuthorizationConfirmed)
                .TransitionTo(AwaitingCheckoutSubmission));

        During(AwaitingCheckoutSubmission,
            Ignore(PaymentAuthorizationConfirmed),
            When(OrderCheckoutSubmitted)
                .Then(context => context.Saga.SubmittedAtUtc = DateTime.UtcNow)
                .TransitionTo(ReadyForShipping));

        During(AwaitingPaymentAuthorization,
            Ignore(OrderCheckoutSubmitted),
            When(PaymentAuthorizationConfirmed)
                .TransitionTo(ReadyForShipping));

        During(ReadyForShipping,
            Ignore(OrderCheckoutSubmitted),
            Ignore(PaymentAuthorizationConfirmed));

        foreach (var paymentState in new[] { AwaitingPayment, AwaitingCheckoutSubmission, AwaitingPaymentAuthorization, ReadyForShipping })
        {
            During(paymentState,
                Ignore(OrderSubmitted),
                Ignore(OrderReservationRequested),
                Ignore(InventoryReserved),
                Ignore(InventoryRejected),
                Ignore(InventoryDeadlineExpired),
                Ignore(ReserveInventoryFaulted),
                Ignore(ReleaseInventoryFaulted),
                BeginRelease());
        }

        During(ReleasingInventory,
            RetryInventory(ReleaseNeedsRecovery, retry =>
                retry.Send(InventoryQueue, context => new ReleaseInventory(context.Saga.CorrelationId))),
            When(ReleaseInventoryFaulted)
                .Then(context => context.Saga.InventoryRecoveryReason = "ReleaseInventory faulted."));

        During(ReleasingInventory, ReleaseNeedsRecovery,
            Ignore(OrderSubmitted),
            Ignore(OrderReservationRequested),
            Ignore(PaymentAuthorizationConfirmed),
            Ignore(OrderCancellationRequested),
            Ignore(OrderCheckoutSubmitted),
            Ignore(InventoryReserved),
            Ignore(InventoryRejected),
            Ignore(ReserveInventoryFaulted),
            When(InventoryReleased)
                .Publish(context => new OrderCancelled(
                    context.Saga.CorrelationId))
                .Finalize());

        During(ReservationNeedsRecovery,
            Ignore(InventoryDeadlineExpired),
            Ignore(ReserveInventoryFaulted));

        During(ReleaseNeedsRecovery,
            Ignore(InventoryDeadlineExpired),
            Ignore(ReleaseInventoryFaulted));

        SetCompletedWhenFinalized();
    }

    private EventActivityBinder<OrderState, T> BeginReservation<T>(Event<T> reservationRequested, Func<T, (Guid ProductId, int Quantity)> getItems) where T : class
    {
        return When(reservationRequested)
            .Then(context =>
            {
                var (productId, quantity) = getItems(context.Message);
                context.Saga.ProductId = productId;
                context.Saga.Quantity = quantity;
                context.Saga.SubmittedAtUtc = DateTime.UtcNow;
                context.Saga.StartInventoryOperation();
            })
            .Publish(context => new OrderProcessingStarted(context.Saga.CorrelationId))
            .Send(InventoryQueue, context => Reserve(context.Saga))
            .TransitionTo(AwaitingInventory);
    }

    private EventActivityBinder<OrderState, OrderCancellationRequested> BeginRelease()
    {
        return When(OrderCancellationRequested)
            .Then(context => context.Saga.StartInventoryOperation())
            .Send(InventoryQueue, context => new ReleaseInventory(
                context.Saga.CorrelationId))
            .TransitionTo(ReleasingInventory);
    }

    private EventActivityBinder<OrderState, InventoryDeadlineExpired> RetryInventory(State recoveryState, Func<EventActivityBinder<OrderState, InventoryDeadlineExpired>, EventActivityBinder<OrderState, InventoryDeadlineExpired>> sendRetry)
    {
        return When(InventoryDeadlineExpired, context =>
                context.Saga.InventoryDeadlineUtc == context.Message.DeadlineUtc &&
                context.Saga.InventoryAttempts == context.Message.Attempt)
            .IfElse(context => context.Saga.InventoryAttempts < MaxInventoryAttempts,
                retry => sendRetry(retry.Then(context => context.Saga.RecordInventoryAttempt())),
                exhausted => exhausted
                    .Then(context =>
                    {
                        context.Saga.InventoryDeadlineUtc = null;
                        context.Saga.InventoryRecoveryReason ??= "No inventory reply before the final deadline.";
                    })
                    .TransitionTo(recoveryState));
    }

    private static ReserveInventory Reserve(OrderState state) =>
        new(state.CorrelationId, state.ProductId, state.Quantity);
}