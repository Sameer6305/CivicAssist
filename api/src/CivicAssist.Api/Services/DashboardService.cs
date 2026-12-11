using System.Data;
using System.Data.Common;
using CivicAssist.Api.Data;
using CivicAssist.Api.Dtos;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CivicAssist.Api.Services;

public sealed class DashboardService(CivicDbContext db)
{
    /// <summary>Calls usp_GetDashboardStats, which returns four result sets, using plain ADO.NET.</summary>
    public async Task<DashboardStatsDto> GetStatsAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var conn = db.Database.GetDbConnection();
        var openedHere = conn.State != ConnectionState.Open;
        if (openedHere)
            await conn.OpenAsync(ct);

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "dbo.usp_GetDashboardStats";
            cmd.CommandType = CommandType.StoredProcedure;
            cmd.Parameters.Add(new SqlParameter("@From", SqlDbType.DateTime2) { Value = (object?)from ?? DBNull.Value });
            cmd.Parameters.Add(new SqlParameter("@To", SqlDbType.DateTime2) { Value = (object?)to ?? DBNull.Value });

            await using var reader = await cmd.ExecuteReaderAsync(ct);

            var byStatus = await ReadCountsAsync(reader, ct);
            await reader.NextResultAsync(ct);
            var byDepartment = await ReadCountsAsync(reader, ct);
            await reader.NextResultAsync(ct);
            var byPriority = await ReadCountsAsync(reader, ct);
            await reader.NextResultAsync(ct);

            await reader.ReadAsync(ct);
            var total = reader.GetInt32(0);
            var unassignedOpen = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
            decimal? avgHours = reader.IsDBNull(2) ? null : reader.GetDecimal(2);

            return new DashboardStatsDto(byStatus, byDepartment, byPriority, total, unassignedOpen, avgHours);
        }
        finally
        {
            if (openedHere)
                await conn.CloseAsync();
        }
    }

    private static async Task<List<CountItem>> ReadCountsAsync(DbDataReader reader, CancellationToken ct)
    {
        var items = new List<CountItem>();
        while (await reader.ReadAsync(ct))
            items.Add(new CountItem(reader.GetString(0), reader.GetInt32(1)));
        return items;
    }
}
