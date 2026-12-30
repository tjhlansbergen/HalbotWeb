using System.ComponentModel;

public class PlanEntry
{
    [Description("The date (without time) of the training session.")]
    public DateTime When { get; set; }

    [Description("The planned activity for the training session like Strength, Trail Run or Easy Run")]
    public string? What { get; set; }

    [Description("The distance planned for the running session in kilometers.")]
    public double? Kilometers { get; set; }
    
    [Description("The elevation gain planned for the running session in meters.")]
    public int? Climb { get; set; }
    
    [Description("The duration planned for the strength session in minutes.")]
    public int? Minutes { get; set; }

    [Description("OPTIONAL, additional notes or comments for the training session.")]
    public string? Notes { get; set; }
}