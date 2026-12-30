using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

public static class PlanEndpoints
{
    public static void MapPlanEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/plan").RequireAuthorization();

        // GET /api/plan
        group.MapGet("/", async ([FromServices] PlanQueries plans) =>
        await GetAllEntries(plans));

        // POST /api/plan
        group.MapPost("/", async (
            [FromServices] PlanQueries queries,
            [FromBody] PlanEntry entry
            ) => await PostPlanEntry(queries, entry, app.Logger));

        // DELETE /api/plan/{id}
        group.MapDelete("/{id:long}", async (
            [FromServices] PlanQueries queries,
            long id
            ) => await DeletePlanRecord(queries, id, app.Logger));
    }

    private static async Task<IResult> GetAllEntries(PlanQueries plans)
    {
        return Results.Ok(await GetPlanEntries(plans));
    }

    private static async Task<IResult> PostPlanEntry(PlanQueries queries, PlanEntry entry, ILogger logger)
    {
        try
        {
            var record = await AddPlanEntry(queries, entry);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Added plan record");
            }

            return Results.Created($"/api/plan", record);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error adding plan record");
            return Results.Problem($"Error adding plan record: {ex.Message}");
        }
    }

    private static async Task<IResult> DeletePlanRecord(PlanQueries queries, long id, ILogger logger)
    {
        try
        {
            var deletedCount = await DeletePlanEntry(queries, id);

            if (deletedCount == 0)
            {
                return Results.NotFound();
            }

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation("Deleted plan record with ID {Id}", id);
            }

            return Results.NoContent();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error deleting plan record with ID {Id}", id);
            return Results.Problem($"Error deleting plan record with ID {id}: {ex.Message}");
        }
    }

    internal static async Task<IEnumerable<PlanEntry?>> GetPlanEntries(PlanQueries queries)
    {
        var records = await queries.GetAllAsync();
        return records.Select(DeserializePlanEntry);
    }

    internal static PlanEntry? DeserializePlanEntry(PlanRecord record) =>
        record.SerializedData != null ? JsonSerializer.Deserialize<PlanEntry>(record.SerializedData) : new PlanEntry();

    internal static async Task<PlanRecord> AddPlanEntry(PlanQueries queries, PlanEntry entry)
    {
        var record = new PlanRecord
        {
            SerializedData = JsonSerializer.Serialize(entry)
        };
        await queries.InsertAsync(record);
        return record;
    }

    internal static Task<int> DeletePlanEntry(PlanQueries queries, long id) => queries.DeleteAsync(id);
}
