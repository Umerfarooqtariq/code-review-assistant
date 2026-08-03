namespace CodeReviewAssistant.Review;

// A function or method we managed to spot in the snippet.
public class ParsedMethod
{
    public string Name { get; set; } = "";
    public string Parameters { get; set; } = "";
    public int StartLine { get; set; }
    public int EndLine { get; set; }

    // How far the signature itself is indented. Nesting inside the method is
    // measured from here rather than from the left edge of the file.
    public int BaseIndent { get; set; }

    public int LineCount
    {
        get { return EndLine - StartLine + 1; }
    }
}
