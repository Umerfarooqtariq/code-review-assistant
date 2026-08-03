namespace CodeReviewAssistant.Review;

// One thing the reviewer noticed in the code.
public class Finding
{
    public string RuleId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Problem { get; set; } = "";
    public string Suggestion { get; set; } = "";
    public int Line { get; set; }

    // 3 = high, 2 = medium, 1 = low
    public int Severity { get; set; }

    public string SeverityName
    {
        get
        {
            if (Severity >= 3) return "High";
            if (Severity == 2) return "Medium";
            return "Low";
        }
    }
}
