using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CoachDili.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAppointments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "appointments",
                schema: "app",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_id = table.Column<Guid>(type: "uuid", nullable: false),
                    client_package_id = table.Column<Guid>(type: "uuid", nullable: true),
                    start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    hold_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    booked_by = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    location = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancelled_by = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_appointments", x => x.id);
                    table.CheckConstraint("ck_appointments_end_after_start", "\"end\" > start");
                    table.CheckConstraint("ck_appointments_hold", "status <> 'PendingPayment' OR hold_expires_at IS NOT NULL");
                    table.ForeignKey(
                        name: "fk_appointments_client_packages_client_package_id",
                        column: x => x.client_package_id,
                        principalSchema: "app",
                        principalTable: "client_packages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_appointments_clients_client_id",
                        column: x => x.client_id,
                        principalSchema: "app",
                        principalTable: "clients",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_client_id_start",
                schema: "app",
                table: "appointments",
                columns: new[] { "client_id", "start" });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_client_package_id_status",
                schema: "app",
                table: "appointments",
                columns: new[] { "client_package_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_appointments_status_start",
                schema: "app",
                table: "appointments",
                columns: new[] { "status", "start" });

            // Not expressible in EF Core: blocking appointments (scheduled or payment holds) never overlap. Holds whose
            // expiry passed are ended before a new booking of their slot (see AppointmentErrors.NoOverlapConstraint).
            migrationBuilder.Sql(
                """
                ALTER TABLE app.appointments
                ADD CONSTRAINT ex_appointments_no_overlap
                EXCLUDE USING gist (tstzrange(start, "end", '[)') WITH &&)
                WHERE (status IN ('Scheduled', 'PendingPayment'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "appointments",
                schema: "app");
        }
    }
}
