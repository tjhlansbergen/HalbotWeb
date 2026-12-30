//CREATE TABLE PlanRecords (Id INTEGER PRIMARY KEY, DateTime TEXT, SerializedData TEXT);

public record PlanRecord
{
    public long Id { get; set; }
    public DateTime DateTime { get; set; } = DateTime.UtcNow;
    public string? SerializedData { get; set; }
}
