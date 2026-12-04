using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderFlow.Orchestrator.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentSaga : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            CreatePaymentSagaTable(migrationBuilder, schema: null);
            CreatePaymentSagaTable(migrationBuilder, schema: "test");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "PaymentSagaStates", schema: "test");
            migrationBuilder.DropTable(name: "PaymentSagaStates");
        }

        private static void CreatePaymentSagaTable(MigrationBuilder migrationBuilder, string schema)
        {
            migrationBuilder.CreateTable(
                name: "PaymentSagaStates",
                schema: schema,
                columns: table => new
                {
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CurrentState = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentSagaStates", x => x.CorrelationId);
                });
        }
    }
}