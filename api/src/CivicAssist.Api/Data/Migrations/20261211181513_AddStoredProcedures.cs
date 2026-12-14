using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CivicAssist.Api.Data.Migrations
{
    /// <summary>
    /// Applies the T-SQL procedures from /db/procs (embedded resources).
    /// Scripts use CREATE OR ALTER, so a later proc change ships as a new migration that re-runs the script.
    /// </summary>
    public partial class AddStoredProcedures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(SqlScripts.Read("usp_AssignRequest.sql"));
            migrationBuilder.Sql(SqlScripts.Read("usp_GetDashboardStats.sql"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_GetDashboardStats;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_AssignRequest;");
        }
    }
}
