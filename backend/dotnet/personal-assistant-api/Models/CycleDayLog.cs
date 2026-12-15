namespace PersonalAssistant.Api.Models;

public class CycleDayLog
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Flow { get; set; } = "None"; // None | Spotting | Light | Medium | Heavy
    public int BreastTenderness { get; set; } // 0-3
    public decimal? BasalTemp { get; set; } // Celsius
    public string CervicalMucus { get; set; } = "None"; // None | Dry | Sticky | Creamy | EggWhite
    public string LhTest { get; set; } = "None"; // None | Negative | Positive
    public string Intercourse { get; set; } = "None"; // None | Protected | Unprotected
    public string Notes { get; set; } = "";
    public string UserId { get; set; } = "";
}

public class CycleDayLogRequest
{
    public string Flow { get; set; } = "None";
    public int BreastTenderness { get; set; }
    public decimal? BasalTemp { get; set; }
    public string CervicalMucus { get; set; } = "None";
    public string LhTest { get; set; } = "None";
    public string Intercourse { get; set; } = "None";
    public string Notes { get; set; } = "";
}

public class CycleDayLogDto
{
    public DateOnly Date { get; set; }
    public string Flow { get; set; } = "None";
    public int BreastTenderness { get; set; }
    public decimal? BasalTemp { get; set; }
    public string CervicalMucus { get; set; } = "None";
    public string LhTest { get; set; } = "None";
    public string Intercourse { get; set; } = "None";
    public string Notes { get; set; } = "";
}
