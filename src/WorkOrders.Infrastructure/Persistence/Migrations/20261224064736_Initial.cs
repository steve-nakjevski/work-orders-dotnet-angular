using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace WorkOrders.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261224064736_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateSequence<int>(
            name: "work_order_number");

        migrationBuilder.CreateTable(
            name: "customers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                phone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customers", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                role = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "login_accounts",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_user_name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                normalized_email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                password_hash = table.Column<string>(type: "text", nullable: true),
                security_stamp = table.Column<string>(type: "text", nullable: true),
                concurrency_stamp = table.Column<string>(type: "text", nullable: true),
                phone_number = table.Column<string>(type: "text", nullable: true),
                phone_number_confirmed = table.Column<bool>(type: "boolean", nullable: false),
                two_factor_enabled = table.Column<bool>(type: "boolean", nullable: false),
                lockout_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                lockout_enabled = table.Column<bool>(type: "boolean", nullable: false),
                access_failed_count = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_login_accounts", x => x.id);
                table.ForeignKey(
                    name: "fk_login_accounts_users_id",
                    column: x => x.id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "work_orders",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                number = table.Column<int>(type: "integer", nullable: false, defaultValueSql: "nextval('work_order_number')"),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                appliance = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                assigned_technician_id = table.Column<Guid>(type: "uuid", nullable: true),
                due_date = table.Column<DateOnly>(type: "date", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by = table.Column<Guid>(type: "uuid", nullable: false),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_orders", x => x.id);
                table.ForeignKey(
                    name: "fk_work_orders_customers_customer_id",
                    column: x => x.customer_id,
                    principalTable: "customers",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_orders_users_assigned_technician_id",
                    column: x => x.assigned_technician_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_orders_users_created_by",
                    column: x => x.created_by,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "login_account_claims",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                claim_type = table.Column<string>(type: "text", nullable: true),
                claim_value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_login_account_claims", x => x.id);
                table.ForeignKey(
                    name: "fk_login_account_claims_login_accounts_user_id",
                    column: x => x.user_id,
                    principalTable: "login_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "login_account_external_logins",
            columns: table => new
            {
                login_provider = table.Column<string>(type: "text", nullable: false),
                provider_key = table.Column<string>(type: "text", nullable: false),
                provider_display_name = table.Column<string>(type: "text", nullable: true),
                user_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_login_account_external_logins", x => new { x.login_provider, x.provider_key });
                table.ForeignKey(
                    name: "fk_login_account_external_logins_login_accounts_user_id",
                    column: x => x.user_id,
                    principalTable: "login_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "login_account_tokens",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                login_provider = table.Column<string>(type: "text", nullable: false),
                name = table.Column<string>(type: "text", nullable: false),
                value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_login_account_tokens", x => new { x.user_id, x.login_provider, x.name });
                table.ForeignKey(
                    name: "fk_login_account_tokens_login_accounts_user_id",
                    column: x => x.user_id,
                    principalTable: "login_accounts",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "work_order_history",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                from_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                to_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                from_technician_id = table.Column<Guid>(type: "uuid", nullable: true),
                to_technician_id = table.Column<Guid>(type: "uuid", nullable: true),
                comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                changed_by = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                work_order_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_order_history", x => x.id);
                table.ForeignKey(
                    name: "fk_work_order_history_users_changed_by",
                    column: x => x.changed_by,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_order_history_users_from_technician_id",
                    column: x => x.from_technician_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_order_history_users_to_technician_id",
                    column: x => x.to_technician_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_order_history_work_orders_work_order_id",
                    column: x => x.work_order_id,
                    principalTable: "work_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "work_order_lines",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                quantity = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                unit_price = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                work_order_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_order_lines", x => x.id);
                table.CheckConstraint("ck_work_order_lines_quantity", "quantity > 0");
                table.CheckConstraint("ck_work_order_lines_unit_price", "unit_price >= 0");
                table.ForeignKey(
                    name: "fk_work_order_lines_work_orders_work_order_id",
                    column: x => x.work_order_id,
                    principalTable: "work_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "work_order_notes",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                author_id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                work_order_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_work_order_notes", x => x.id);
                table.ForeignKey(
                    name: "fk_work_order_notes_users_author_id",
                    column: x => x.author_id,
                    principalTable: "users",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_work_order_notes_work_orders_work_order_id",
                    column: x => x.work_order_id,
                    principalTable: "work_orders",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_login_account_claims_user_id",
            table: "login_account_claims",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "ix_login_account_external_logins_user_id",
            table: "login_account_external_logins",
            column: "user_id");

        migrationBuilder.CreateIndex(
            name: "email_index",
            table: "login_accounts",
            column: "normalized_email");

        migrationBuilder.CreateIndex(
            name: "user_name_index",
            table: "login_accounts",
            column: "normalized_user_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_work_order_history_changed_by",
            table: "work_order_history",
            column: "changed_by");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_history_from_technician_id",
            table: "work_order_history",
            column: "from_technician_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_history_to_technician_id",
            table: "work_order_history",
            column: "to_technician_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_history_work_order_id",
            table: "work_order_history",
            column: "work_order_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_lines_work_order_id",
            table: "work_order_lines",
            column: "work_order_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_notes_author_id",
            table: "work_order_notes",
            column: "author_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_order_notes_work_order_id",
            table: "work_order_notes",
            column: "work_order_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_orders_assigned_technician_id",
            table: "work_orders",
            column: "assigned_technician_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_orders_created_by",
            table: "work_orders",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "ix_work_orders_customer_id",
            table: "work_orders",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_work_orders_number",
            table: "work_orders",
            column: "number",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "login_account_claims");

        migrationBuilder.DropTable(
            name: "login_account_external_logins");

        migrationBuilder.DropTable(
            name: "login_account_tokens");

        migrationBuilder.DropTable(
            name: "work_order_history");

        migrationBuilder.DropTable(
            name: "work_order_lines");

        migrationBuilder.DropTable(
            name: "work_order_notes");

        migrationBuilder.DropTable(
            name: "login_accounts");

        migrationBuilder.DropTable(
            name: "work_orders");

        migrationBuilder.DropTable(
            name: "customers");

        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropSequence(
            name: "work_order_number");
    }
}
