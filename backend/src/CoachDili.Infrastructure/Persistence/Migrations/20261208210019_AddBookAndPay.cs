using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoachDili.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBookAndPay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "appointment_id",
                schema: "app",
                table: "orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_appointment_id",
                schema: "app",
                table: "orders",
                column: "appointment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_expires_at",
                schema: "app",
                table: "orders",
                columns: new[] { "status", "expires_at" });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_status_hold_expires_at",
                schema: "app",
                table: "appointments",
                columns: new[] { "status", "hold_expires_at" });

            migrationBuilder.AddForeignKey(
                name: "fk_orders_appointments_appointment_id",
                schema: "app",
                table: "orders",
                column: "appointment_id",
                principalSchema: "app",
                principalTable: "appointments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orders_appointments_appointment_id",
                schema: "app",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_appointment_id",
                schema: "app",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_orders_status_expires_at",
                schema: "app",
                table: "orders");

            migrationBuilder.DropIndex(
                name: "ix_appointments_status_hold_expires_at",
                schema: "app",
                table: "appointments");

            migrationBuilder.DropColumn(
                name: "appointment_id",
                schema: "app",
                table: "orders");
        }
    }
}
