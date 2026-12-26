using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vairas.VehicleManagement.Persistence.Migrations;

/// <summary>
/// Stores the vehicle status, the transmission, the maintenance type and status and the channel as text holding the
/// C# name of the value, and drops the five enum types. The labels of the types already are the C# names, so the
/// columns convert by a plain cast and no row is rewritten by hand.
/// </summary>
public partial class EnumsAsText : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Defaults, check constraints and the partial index that compare a column with an enum label are removed
        // first and created again afterwards: PostgreSQL keeps them with a cast to the enum type.
        migrationBuilder.Sql("""
        DROP INDEX vm_one_inprogress_per_vehicle;
        ALTER TABLE maintenance DROP CONSTRAINT vm_maintenance_lifecycle_shape;
        ALTER TABLE vehicle_operation
            DROP CONSTRAINT vm_operation_actor,
            DROP CONSTRAINT vm_mcp_confirmation;
        ALTER TABLE vehicle ALTER COLUMN status DROP DEFAULT;
        ALTER TABLE maintenance ALTER COLUMN status DROP DEFAULT;

        ALTER TABLE vehicle
            ALTER COLUMN status TYPE text USING status::text,
            ALTER COLUMN transmission TYPE text USING transmission::text;
        ALTER TABLE maintenance
            ALTER COLUMN type TYPE text USING type::text,
            ALTER COLUMN status TYPE text USING status::text;
        ALTER TABLE vehicle_operation ALTER COLUMN channel TYPE text USING channel::text;
        ALTER TABLE vehicle_state_change_operation
            ALTER COLUMN result_vehicle_status TYPE text USING result_vehicle_status::text;

        ALTER TABLE vehicle ALTER COLUMN status SET DEFAULT 'Inactive';
        ALTER TABLE maintenance ALTER COLUMN status SET DEFAULT 'Scheduled';
        ALTER TABLE maintenance ADD CONSTRAINT vm_maintenance_lifecycle_shape CHECK (
            (status = 'Scheduled' AND started_at IS NULL AND completed_at IS NULL AND cancelled_at IS NULL)
            OR (status = 'InProgress' AND started_at IS NOT NULL AND completed_at IS NULL AND cancelled_at IS NULL)
            OR (status = 'Completed' AND started_at IS NOT NULL AND completed_at IS NOT NULL AND cancelled_at IS NULL)
            OR (status = 'Cancelled' AND started_at IS NULL AND completed_at IS NULL AND cancelled_at IS NOT NULL));
        ALTER TABLE vehicle_operation
            ADD CONSTRAINT vm_operation_actor CHECK (
                (actor_user_id IS NOT NULL AND actor_service IS NULL)
                OR (actor_user_id IS NULL AND actor_service IS NOT NULL AND length(trim(actor_service)) > 0
                    AND channel = 'Internal')),
            ADD CONSTRAINT vm_mcp_confirmation CHECK (channel <> 'MCP' OR confirmation_id IS NOT NULL);
        CREATE UNIQUE INDEX vm_one_inprogress_per_vehicle ON maintenance (vehicle_id, school_id)
            WHERE status = 'InProgress';

        DROP TYPE vm_vehicle_status;
        DROP TYPE vm_transmission;
        DROP TYPE vm_maintenance_type;
        DROP TYPE vm_maintenance_status;
        DROP TYPE vm_channel;
        """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
        CREATE TYPE vm_vehicle_status AS ENUM ('Active', 'Inactive', 'UnderMaintenance');
        CREATE TYPE vm_transmission AS ENUM ('Manual', 'Automatic');
        CREATE TYPE vm_maintenance_type AS ENUM ('Service', 'Repair', 'Inspection');
        CREATE TYPE vm_maintenance_status AS ENUM ('Scheduled', 'InProgress', 'Completed', 'Cancelled');
        CREATE TYPE vm_channel AS ENUM ('Web', 'MCP', 'Internal');

        DROP INDEX vm_one_inprogress_per_vehicle;
        ALTER TABLE maintenance DROP CONSTRAINT vm_maintenance_lifecycle_shape;
        ALTER TABLE vehicle_operation
            DROP CONSTRAINT vm_operation_actor,
            DROP CONSTRAINT vm_mcp_confirmation;
        ALTER TABLE vehicle ALTER COLUMN status DROP DEFAULT;
        ALTER TABLE maintenance ALTER COLUMN status DROP DEFAULT;

        ALTER TABLE vehicle
            ALTER COLUMN status TYPE vm_vehicle_status USING status::vm_vehicle_status,
            ALTER COLUMN transmission TYPE vm_transmission USING transmission::vm_transmission;
        ALTER TABLE maintenance
            ALTER COLUMN type TYPE vm_maintenance_type USING type::vm_maintenance_type,
            ALTER COLUMN status TYPE vm_maintenance_status USING status::vm_maintenance_status;
        ALTER TABLE vehicle_operation ALTER COLUMN channel TYPE vm_channel USING channel::vm_channel;
        ALTER TABLE vehicle_state_change_operation
            ALTER COLUMN result_vehicle_status TYPE vm_vehicle_status
            USING result_vehicle_status::vm_vehicle_status;

        ALTER TABLE vehicle ALTER COLUMN status SET DEFAULT 'Inactive';
        ALTER TABLE maintenance ALTER COLUMN status SET DEFAULT 'Scheduled';
        ALTER TABLE maintenance ADD CONSTRAINT vm_maintenance_lifecycle_shape CHECK (
            (status = 'Scheduled' AND started_at IS NULL AND completed_at IS NULL AND cancelled_at IS NULL)
            OR (status = 'InProgress' AND started_at IS NOT NULL AND completed_at IS NULL AND cancelled_at IS NULL)
            OR (status = 'Completed' AND started_at IS NOT NULL AND completed_at IS NOT NULL AND cancelled_at IS NULL)
            OR (status = 'Cancelled' AND started_at IS NULL AND completed_at IS NULL AND cancelled_at IS NOT NULL));
        ALTER TABLE vehicle_operation
            ADD CONSTRAINT vm_operation_actor CHECK (
                (actor_user_id IS NOT NULL AND actor_service IS NULL)
                OR (actor_user_id IS NULL AND actor_service IS NOT NULL AND length(trim(actor_service)) > 0
                    AND channel = 'Internal')),
            ADD CONSTRAINT vm_mcp_confirmation CHECK (channel <> 'MCP' OR confirmation_id IS NOT NULL);
        CREATE UNIQUE INDEX vm_one_inprogress_per_vehicle ON maintenance (vehicle_id, school_id)
            WHERE status = 'InProgress'::vm_maintenance_status;
        """);
    }
}
