//CREATE TABLE PlanRecords (Id INTEGER PRIMARY KEY, SerializedData TEXT);

public record PlanRecord
{
    public long Id { get; set; }
    public string? SerializedData { get; set; }
}
