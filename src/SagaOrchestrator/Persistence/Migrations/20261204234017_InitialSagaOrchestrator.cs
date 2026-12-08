using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SagaOrchestrator.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSagaOrchestrator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            CreateTables(migrationBuilder, null);
            migrationBuilder.EnsureSchema(name: "test");
            CreateTables(migrationBuilder, "test");
        }

        private static void CreateTables(MigrationBuilder migrationBuilder, string schema)
        {
            migrationBuilder.CreateTable(
                name: "OrderSagaStates",
                schema: schema,
                columns: table => new
                {
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentState = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    SubmittedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    InventoryDeadlineUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InventoryAttempts = table.Column<int>(type: "int", nullable: false),
                    InventoryRecoveryReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderSagaStates", x => x.CorrelationId);
                });

            migrationBuilder.CreateTable(
                name: "PaymentSagaStates",
                schema: schema,
                columns: table => new
                {
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentState = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrderCorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ProviderPaymentId = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    AuthorizedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: true),
                    CaptureBefore = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AuthorizationFailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentSagaStates", x => x.CorrelationId);
                });

            migrationBuilder.CreateTable(
                name: "SagaInboxState",
                schema: schema,
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Received = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceiveCount = table.Column<int>(type: "int", nullable: false),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Consumed = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SagaInboxState", x => x.Id);
                    table.UniqueConstraint("AK_SagaInboxState_MessageId_ConsumerId", x => new { x.MessageId, x.ConsumerId });
                });

            migrationBuilder.CreateTable(
                name: "SagaOutboxState",
                schema: schema,
                columns: table => new
                {
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
                    Created = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Delivered = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSequenceNumber = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SagaOutboxState", x => x.OutboxId);
                });

            migrationBuilder.CreateTable(
                name: "SagaOutboxMessage",
                schema: schema,
                columns: table => new
                {
                    SequenceNumber = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EnqueueTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Headers = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Properties = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InboxMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InboxConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OutboxId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    MessageType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Body = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConversationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InitiatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DestinationAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResponseAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    FaultAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ExpirationTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SagaOutboxMessage", x => x.SequenceNumber);
                    table.ForeignKey(
                        name: "FK_SagaOutboxMessage_SagaInboxState_InboxMessageId_InboxConsumerId",
                        columns: x => new { x.InboxMessageId, x.InboxConsumerId },
                        principalTable: "SagaInboxState",
                        principalSchema: schema,
                        principalColumns: new[] { "MessageId", "ConsumerId" });
                    table.ForeignKey(
                        name: "FK_SagaOutboxMessage_SagaOutboxState_OutboxId",
                        column: x => x.OutboxId,
                        principalTable: "SagaOutboxState",
                        principalSchema: schema,
                        principalColumn: "OutboxId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderSagaStates_InventoryDeadlineUtc",
                table: "OrderSagaStates",
                schema: schema,
                column: "InventoryDeadlineUtc",
                filter: "[InventoryDeadlineUtc] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SagaInboxState_Delivered",
                table: "SagaInboxState",
                schema: schema,
                column: "Delivered");

            migrationBuilder.CreateIndex(
                name: "IX_SagaOutboxMessage_EnqueueTime",
                table: "SagaOutboxMessage",
                schema: schema,
                column: "EnqueueTime");

            migrationBuilder.CreateIndex(
                name: "IX_SagaOutboxMessage_ExpirationTime",
                table: "SagaOutboxMessage",
                schema: schema,
                column: "ExpirationTime");

            migrationBuilder.CreateIndex(
                name: "IX_SagaOutboxMessage_InboxMessageId_InboxConsumerId_SequenceNumber",
                table: "SagaOutboxMessage",
                schema: schema,
                columns: new[] { "InboxMessageId", "InboxConsumerId", "SequenceNumber" },
                unique: true,
                filter: "[InboxMessageId] IS NOT NULL AND [InboxConsumerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SagaOutboxMessage_OutboxId_SequenceNumber",
                table: "SagaOutboxMessage",
                schema: schema,
                columns: new[] { "OutboxId", "SequenceNumber" },
                unique: true,
                filter: "[OutboxId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SagaOutboxState_Created",
                table: "SagaOutboxState",
                schema: schema,
                column: "Created");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropTables(migrationBuilder, "test");
            DropTables(migrationBuilder, null);
        }

        private static void DropTables(MigrationBuilder migrationBuilder, string schema)
        {
            migrationBuilder.DropTable(
                name: "OrderSagaStates",
                schema: schema);

            migrationBuilder.DropTable(
                name: "PaymentSagaStates",
                schema: schema);

            migrationBuilder.DropTable(
                name: "SagaOutboxMessage",
                schema: schema);

            migrationBuilder.DropTable(
                name: "SagaInboxState",
                schema: schema);

            migrationBuilder.DropTable(
                name: "SagaOutboxState",
                schema: schema);
        }
    }
}
