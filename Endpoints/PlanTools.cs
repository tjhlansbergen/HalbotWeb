using System.ComponentModel;
using ModelContextProtocol.Server;

public class PlanTools
{
    [McpServerTool, Description("Returns a list of training plan entries with a date and information on the planned session.")]
    public async Task<IEnumerable<PlanEntry?>> GetPlanEntries(PlanQueries queries)
    {
        return await PlanEndpoints.GetPlanEntries(queries);
    }
    
    [McpServerTool, Description("Adds a new training plan entry with the specified details.")]
    public async Task AddPlanEntry(PlanQueries queries, PlanEntry entry)
    {
        await PlanEndpoints.AddPlanEntry(queries, entry);
    }

    [McpServerTool, Description("Deletes all training plan entries for the specified date.")]
    public async Task<string> DeletePlanEntry(PlanQueries queries, DateTime date)
    {
        var records = await queries.GetAllAsync();
        var matchingIds = records
            .Where(record => PlanEndpoints.DeserializePlanEntry(record)?.When.Date == date.Date)
            .Select(record => record.Id)
            .ToArray();

        var deletedCount = 0;
        foreach (var id in matchingIds)
        {
            deletedCount += await PlanEndpoints.DeletePlanEntry(queries, id);
        }

        return $"Deleted {deletedCount} plan entries.";
    }
}