using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoachDili.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "order_id",
                schema: "app",
                table: "payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "stripe_payment_intent_id",
                schema: "app",
                table: "payments",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "order_id",
                schema: "app",
                table: "client_packages",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "orders",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<Guid>(type: "uuid", nullable: false),
                    package_id = table.Column<Guid>(type: "uuid", nullable: false),
                    purpose = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    product_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    session_count = table.Column<int>(type: "integer", nullable: false),
                    session_duration_minutes = table.Column<int>(type: "integer", nullable: false),
                    validity_days = table.Column<int>(type: "integer", nullable: true),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    stripe_checkout_session_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    stripe_payment_intent_id = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    paid_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    amount_amount = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    amount_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orders", x => x.id);
                    table.ForeignKey(
                        name: "fk_orders_clients_client_id",
                        column: x => x.client_id,
                        principalSchema: "app",
                        principalTable: "clients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orders_packages_package_id",
                        column: x => x.package_id,
                        principalSchema: "app",
                        principalTable: "packages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_payments_order_id",
                schema: "app",
                table: "payments",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_stripe_payment_intent_id",
                schema: "app",
                table: "payments",
                column: "stripe_payment_intent_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_client_packages_order_id",
                schema: "app",
                table: "client_packages",
                column: "order_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_orders_client_id_created_at",
                schema: "app",
                table: "orders",
                columns: new[] { "client_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_package_id",
                schema: "app",
                table: "orders",
                column: "package_id");

            migrationBuilder.CreateIndex(
                name: "ix_orders_status_created_at",
                schema: "app",
                table: "orders",
                columns: new[] { "status", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_orders_stripe_checkout_session_id",
                schema: "app",
                table: "orders",
                column: "stripe_checkout_session_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_client_packages_orders_order_id",
                schema: "app",
                table: "client_packages",
                column: "order_id",
                principalSchema: "app",
                principalTable: "orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_payments_orders_order_id",
                schema: "app",
                table: "payments",
                column: "order_id",
                principalSchema: "app",
                principalTable: "orders",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_client_packages_orders_order_id",
                schema: "app",
                table: "client_packages");

            migrationBuilder.DropForeignKey(
                name: "fk_payments_orders_order_id",
                schema: "app",
                table: "payments");

            migrationBuilder.DropTable(
                name: "orders",
                schema: "app");

            migrationBuilder.DropIndex(
                name: "ix_payments_order_id",
                schema: "app",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_payments_stripe_payment_intent_id",
                schema: "app",
                table: "payments");

            migrationBuilder.DropIndex(
                name: "ix_client_packages_order_id",
                schema: "app",
                table: "client_packages");

            migrationBuilder.DropColumn(
                name: "order_id",
                schema: "app",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "stripe_payment_intent_id",
                schema: "app",
                table: "payments");

            migrationBuilder.DropColumn(
                name: "order_id",
                schema: "app",
                table: "client_packages");
        }
    }
}
