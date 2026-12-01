using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiseEnPlace.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "kitchen_sessions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    target_serve_time_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    plan_start_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    makespan_seconds = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    started_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    completed_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    cancelled_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_kitchen_sessions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "recipes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    servings = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_recipes", x => x.id);
                    table.CheckConstraint("ck_recipes_servings", "servings BETWEEN 1 AND 50");
                });

            migrationBuilder.CreateTable(
                name: "scheduled_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    step_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    station = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    duration_seconds = table.Column<int>(type: "integer", nullable: false),
                    holding_window_seconds = table.Column<int>(type: "integer", nullable: false),
                    start_offset_seconds = table.Column<int>(type: "integer", nullable: false),
                    planned_start_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    planned_end_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    is_critical = table.Column<bool>(type: "boolean", nullable: false),
                    predecessor_step_ids = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    actual_start_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    actual_end_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    upcoming_notified_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    due_notified_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    delay_notified_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    holding_exceeded_notified_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_scheduled_steps", x => x.id);
                    table.ForeignKey(
                        name: "fk_scheduled_steps_kitchen_sessions_session_id",
                        column: x => x.session_id,
                        principalTable: "kitchen_sessions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cooking_steps",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    station = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    duration_seconds = table.Column<int>(type: "integer", nullable: false),
                    holding_window_seconds = table.Column<int>(type: "integer", nullable: false),
                    target_temperature_celsius = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: true),
                    instructions = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cooking_steps", x => x.id);
                    table.CheckConstraint("ck_cooking_steps_duration_seconds", "duration_seconds BETWEEN 1 AND 86400");
                    table.CheckConstraint("ck_cooking_steps_holding_window_seconds", "holding_window_seconds BETWEEN 0 AND 7200");
                    table.ForeignKey(
                        name: "fk_cooking_steps_recipes_recipe_id",
                        column: x => x.recipe_id,
                        principalTable: "recipes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plating_blueprints",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    plate_shape = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    plate_diameter_mm = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plating_blueprints", x => x.id);
                    table.CheckConstraint("ck_plating_blueprints_plate_diameter_mm", "plate_diameter_mm BETWEEN 150 AND 400");
                    table.ForeignKey(
                        name: "fk_plating_blueprints_recipes_recipe_id",
                        column: x => x.recipe_id,
                        principalTable: "recipes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "step_dependencies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    predecessor_step_id = table.Column<Guid>(type: "uuid", nullable: false),
                    successor_step_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_step_dependencies", x => x.id);
                    table.CheckConstraint("ck_step_dependencies_not_self", "predecessor_step_id <> successor_step_id");
                    table.ForeignKey(
                        name: "fk_step_dependencies_cooking_steps_predecessor_step_id",
                        column: x => x.predecessor_step_id,
                        principalTable: "cooking_steps",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_step_dependencies_cooking_steps_successor_step_id",
                        column: x => x.successor_step_id,
                        principalTable: "cooking_steps",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_step_dependencies_recipes_recipe_id",
                        column: x => x.recipe_id,
                        principalTable: "recipes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "plating_elements",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    blueprint_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_step_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    layer = table.Column<int>(type: "integer", nullable: false),
                    weight_grams = table.Column<decimal>(type: "numeric(7,1)", precision: 7, scale: 1, nullable: false),
                    footprint_mm = table.Column<decimal>(type: "numeric(5,1)", precision: 5, scale: 1, nullable: false),
                    shape = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    rotation_degrees = table.Column<int>(type: "integer", nullable: false),
                    tool = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    x_mm = table.Column<decimal>(type: "numeric(6,1)", precision: 6, scale: 1, nullable: false),
                    y_mm = table.Column<decimal>(type: "numeric(6,1)", precision: 6, scale: 1, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plating_elements", x => x.id);
                    table.ForeignKey(
                        name: "fk_plating_elements_cooking_steps_source_step_id",
                        column: x => x.source_step_id,
                        principalTable: "cooking_steps",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_plating_elements_plating_blueprints_blueprint_id",
                        column: x => x.blueprint_id,
                        principalTable: "plating_blueprints",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_cooking_steps_recipe_id_code",
                table: "cooking_steps",
                columns: new[] { "recipe_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_kitchen_sessions_owner_id",
                table: "kitchen_sessions",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_kitchen_sessions_recipe_id",
                table: "kitchen_sessions",
                column: "recipe_id");

            migrationBuilder.CreateIndex(
                name: "ix_kitchen_sessions_running",
                table: "kitchen_sessions",
                column: "status",
                filter: "status = 'Running'");

            migrationBuilder.CreateIndex(
                name: "ux_plating_blueprints_recipe_id",
                table: "plating_blueprints",
                column: "recipe_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_plating_elements_blueprint_id_layer",
                table: "plating_elements",
                columns: new[] { "blueprint_id", "layer", "sort_order" });

            migrationBuilder.CreateIndex(
                name: "ix_plating_elements_source_step_id",
                table: "plating_elements",
                column: "source_step_id");

            migrationBuilder.CreateIndex(
                name: "ix_recipes_owner_id_created_at_utc",
                table: "recipes",
                columns: new[] { "owner_id", "created_at_utc" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "ux_scheduled_steps_session_id_step_id",
                table: "scheduled_steps",
                columns: new[] { "session_id", "step_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_step_dependencies_predecessor_step_id",
                table: "step_dependencies",
                column: "predecessor_step_id");

            migrationBuilder.CreateIndex(
                name: "ix_step_dependencies_successor_step_id",
                table: "step_dependencies",
                column: "successor_step_id");

            migrationBuilder.CreateIndex(
                name: "ux_step_dependencies_edge",
                table: "step_dependencies",
                columns: new[] { "recipe_id", "predecessor_step_id", "successor_step_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "plating_elements");

            migrationBuilder.DropTable(
                name: "scheduled_steps");

            migrationBuilder.DropTable(
                name: "step_dependencies");

            migrationBuilder.DropTable(
                name: "plating_blueprints");

            migrationBuilder.DropTable(
                name: "kitchen_sessions");

            migrationBuilder.DropTable(
                name: "cooking_steps");

            migrationBuilder.DropTable(
                name: "recipes");
        }
    }
}
