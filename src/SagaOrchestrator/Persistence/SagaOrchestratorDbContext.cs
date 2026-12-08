using Microsoft.EntityFrameworkCore.Infrastructure;
using OrderFlow.SharedInfrastructure;
using MassTransit;
using MassTransit.EntityFrameworkCoreIntegration;
using Microsoft.EntityFrameworkCore;
using SagaOrchestrator.Sagas;

namespace SagaOrchestrator.Persistence;

public class SagaOrchestratorDbContext(DbContextOptions<SagaOrchestratorDbContext> options, IConfiguration? configuration = null) : SagaDbContext(options), IMessagingSchemaContext
{
    public string? MessagingSchema { get; } = TestMessaging.GetSchema(configuration);

    protected override IEnumerable<ISagaClassMap>
        Configurations
    {
        get
        {
            yield return new OrderStateMap();
            yield return new PaymentStateMap();
        }
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        base.OnConfiguring(optionsBuilder);
        optionsBuilder.ReplaceService<IModelCacheKeyFactory, MessagingSchemaModelCacheKeyFactory>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.AddInboxStateEntity();
        modelBuilder.AddOutboxMessageEntity();
        modelBuilder.AddOutboxStateEntity();

        modelBuilder.Entity<InboxState>()
            .ToTable("SagaInboxState", MessagingSchema);

        modelBuilder.Entity<OutboxMessage>()
            .ToTable("SagaOutboxMessage", MessagingSchema);

        modelBuilder.Entity<OutboxState>()
            .ToTable("SagaOutboxState", MessagingSchema);

        modelBuilder.Entity<OrderState>().ToTable("OrderSagaStates", MessagingSchema);
        modelBuilder.Entity<PaymentState>().ToTable("PaymentSagaStates", MessagingSchema);
    }
}