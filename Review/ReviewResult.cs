namespace CodeReviewAssistant.Review;

// What the reviewer hands back after reading a snippet.
public class ReviewResult
{
    // The three improvements we show the developer.
    public List<Finding> TopThree { get; set; } = new List<Finding>();

    // Everything we found, in case the developer wants the full list.
    public List<Finding> AllFindings { get; set; } = new List<Finding>();

    // The one thing the code does well.
    public string PositiveNote { get; set; } = "";

    public int Score { get; set; }
    public int LineCount { get; set; }

    public string Verdict
    {
        get
        {
            if (Score >= 85) return "Ready for human review";
            if (Score >= 65) return "Minor clean-up suggested";
            return "Needs work before review";
        }
    }
}
