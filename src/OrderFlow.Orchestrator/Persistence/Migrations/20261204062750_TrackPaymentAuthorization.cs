using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrderFlow.Orchestrator.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrackPaymentAuthorization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            AddAuthorizationColumns(migrationBuilder, null);
            AddAuthorizationColumns(migrationBuilder, "test");
        }

        private static void AddAuthorizationColumns(MigrationBuilder migrationBuilder, string schema)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthorizationFailureReason",
                schema: schema,
                table: "PaymentSagaStates",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AuthorizedAmount",
                schema: schema,
                table: "PaymentSagaStates",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CaptureBefore",
                schema: schema,
                table: "PaymentSagaStates",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                schema: schema,
                table: "PaymentSagaStates",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OrderCorrelationId",
                schema: schema,
                table: "PaymentSagaStates",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProviderPaymentId",
                schema: schema,
                table: "PaymentSagaStates",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            DropAuthorizationColumns(migrationBuilder, "test");
            DropAuthorizationColumns(migrationBuilder, null);
        }

        private static void DropAuthorizationColumns(MigrationBuilder migrationBuilder, string schema)
        {
            migrationBuilder.DropColumn(
                name: "AuthorizationFailureReason",
                schema: schema,
                table: "PaymentSagaStates");

            migrationBuilder.DropColumn(
                name: "AuthorizedAmount",
                schema: schema,
                table: "PaymentSagaStates");

            migrationBuilder.DropColumn(
                name: "CaptureBefore",
                schema: schema,
                table: "PaymentSagaStates");

            migrationBuilder.DropColumn(
                name: "Currency",
                schema: schema,
                table: "PaymentSagaStates");

            migrationBuilder.DropColumn(
                name: "OrderCorrelationId",
                schema: schema,
                table: "PaymentSagaStates");

            migrationBuilder.DropColumn(
                name: "ProviderPaymentId",
                schema: schema,
                table: "PaymentSagaStates");
        }
    }
}
