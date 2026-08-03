using CodeReviewAssistant.Review;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace CodeReviewAssistant.Pages;

public class IndexModel : PageModel
{
    [BindProperty]
    public string Code { get; set; } = "";

    public ReviewResult? Result { get; set; }

    // Which sample is loaded, so the button that was clicked can stay highlighted.
    public string ActiveSample { get; set; } = "";

    public void OnGet(string? sample)
    {
        if (string.IsNullOrEmpty(sample)) return;

        Sample? chosen = Samples.Find(sample);
        if (chosen == null) return;

        Code = chosen.Code;
        ActiveSample = chosen.Key;

        // Review it straight away, so loading a sample shows the result in one click.
        Result = new CodeReviewer().Review(Code);
    }

    public void OnPost()
    {
        Result = new CodeReviewer().Review(Code);
    }
}
