using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoachDili.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPracticeSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "practice_settings",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notifications_notify_trainer_on_client_booking = table.Column<bool>(type: "boolean", nullable: false),
                    notifications_reminder_hours_before = table.Column<int>(type: "integer", nullable: true),
                    payments_checkout_timeout_minutes = table.Column<int>(type: "integer", nullable: false),
                    payments_online_payments_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    practice_contact_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    practice_currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    practice_default_language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    practice_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    practice_time_zone = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    scheduling_buffer_minutes = table.Column<int>(type: "integer", nullable: false),
                    scheduling_cancellation_deadline_hours = table.Column<int>(type: "integer", nullable: false),
                    scheduling_client_self_booking_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    scheduling_max_booking_horizon_days = table.Column<int>(type: "integer", nullable: false),
                    scheduling_max_open_bookings_per_client = table.Column<int>(type: "integer", nullable: false),
                    scheduling_min_booking_lead_time_hours = table.Column<int>(type: "integer", nullable: false),
                    scheduling_slot_granularity_minutes = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_practice_settings", x => x.id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "practice_settings",
                schema: "app");
        }
    }
}
