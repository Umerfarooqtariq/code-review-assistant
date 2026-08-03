using System.Text.RegularExpressions;

namespace CodeReviewAssistant.Review;

// The reviewer. It reads a snippet line by line, runs 12 rules over it,
// and reports the three worst problems plus one thing the code does well.
//
// Every rule is a small method that returns what it found. Nothing clever
// happens here on purpose: if the reviewer complains about something, you
// can open the matching method and see exactly why.
public class CodeReviewer
{
    // Tuning knobs, all in one place so they are easy to argue about.
    private const int MaxMethodLines = 30;
    private const int MaxNestingLevel = 3;
    private const int MaxParameters = 4;
    private const int MaxLineLength = 120;
    private const int RepeatedLineThreshold = 3;

    // Once a rule has said the same thing a few times the point is made, and
    // letting it keep firing would bury the other rules in the score.
    private const int MaxReportsPerRule = 3;

    // Names that tell you nothing about what the value holds.
    private static readonly string[] WeakNames =
    {
        "temp", "tmp", "data", "data2", "val", "val1", "value1", "foo", "bar",
        "baz", "thing", "stuff", "obj", "res", "ret", "flag", "info", "item1",
        "x1", "x2", "a1", "b1", "test1", "arr", "lst", "str1", "num1"
    };

    // Numbers that are fine to write straight into the code.
    private static readonly string[] HarmlessNumbers = { "0", "1", "2", "10", "100" };

    public ReviewResult Review(string code)
    {
        var result = new ReviewResult();

        if (string.IsNullOrWhiteSpace(code))
        {
            result.Score = 0;
            result.PositiveNote = "Paste a snippet above and the reviewer will read it.";
            return result;
        }

        string[] lines = code.Replace("\r\n", "\n").Split('\n');
        List<ParsedMethod> methods = FindMethods(lines);

        var findings = new List<Finding>();
        findings.AddRange(CheckLongMethods(methods));
        findings.AddRange(CheckDeepNesting(lines, methods));
        findings.AddRange(CheckLongParameterLists(methods));
        findings.AddRange(CheckMagicNumbers(lines));
        findings.AddRange(CheckWeakNames(lines));
        findings.AddRange(CheckLongLines(lines));
        findings.AddRange(CheckSwallowedErrors(lines));
        findings.AddRange(CheckDebugLeftovers(lines));
        findings.AddRange(CheckCommentedOutCode(lines));
        findings.AddRange(CheckUnfinishedWork(lines));
        findings.AddRange(CheckMixedNaming(lines));
        findings.AddRange(CheckRepeatedLines(lines));

        // Count every line, so this number never reads as smaller than a method
        // length reported below it.
        result.LineCount = lines.Length;
        result.AllFindings = findings.OrderByDescending(f => f.Severity).ThenBy(f => f.Line).ToList();
        result.TopThree = PickTopThree(result.AllFindings);
        result.PositiveNote = WritePositiveNote(lines, methods, findings);
        result.Score = ScoreCode(findings);

        return result;
    }

    // ---------- rule 1: methods that have grown too long ----------

    private List<Finding> CheckLongMethods(List<ParsedMethod> methods)
    {
        var found = new List<Finding>();

        foreach (ParsedMethod method in methods)
        {
            if (method.LineCount <= MaxMethodLines) continue;

            found.Add(new Finding
            {
                RuleId = "long-method",
                Title = "Split up " + method.Name + "()",
                Problem = method.Name + "() runs to " + method.LineCount + " lines, which is past the "
                          + MaxMethodLines + "-line mark where a reader has to start scrolling to hold it in their head.",
                Suggestion = "Pull the distinct steps inside it into their own well-named methods, so "
                             + method.Name + "() reads as a summary of what happens rather than the details of how.",
                Line = method.StartLine,
                Severity = 3
            });
        }

        return found;
    }

    // ---------- rule 2: code nested too deeply ----------

    // Nesting is measured from the start of the method that contains the line,
    // not from the left edge of the file. Otherwise a method inside a class inside
    // a namespace looks deeply nested before anyone has written an if statement.
    private List<Finding> CheckDeepNesting(string[] lines, List<ParsedMethod> methods)
    {
        var found = new List<Finding>();

        for (int i = 0; i < lines.Length; i++)
        {
            if (IsBlank(lines[i])) continue;

            int level = NestingLevel(lines[i], i + 1, methods);
            if (level <= MaxNestingLevel) continue;

            found.Add(new Finding
            {
                RuleId = "deep-nesting",
                Title = "Flatten the nesting around line " + (i + 1),
                Problem = "This line sits " + level + " levels deep. Every level is another condition the "
                          + "reader has to keep track of to work out when the line actually runs.",
                Suggestion = "Return early on the failure cases so the main path stays at the left margin, "
                             + "or lift the inner block into its own method.",
                Line = i + 1,
                Severity = 3
            });
            break; // one report is enough; the fix is the same everywhere
        }

        return found;
    }

    // ---------- rule 3: too many parameters ----------

    private List<Finding> CheckLongParameterLists(List<ParsedMethod> methods)
    {
        var found = new List<Finding>();

        foreach (ParsedMethod method in methods)
        {
            int count = CountParameters(method.Parameters);
            if (count <= MaxParameters) continue;

            found.Add(new Finding
            {
                RuleId = "long-parameter-list",
                Title = "Group the parameters of " + method.Name + "()",
                Problem = method.Name + "() takes " + count + " parameters. Call sites become a row of "
                          + "values with no clue which is which, and swapping two of the same type compiles fine.",
                Suggestion = "Bundle the ones that always travel together into a small type and pass that instead.",
                Line = method.StartLine,
                Severity = 2
            });
        }

        return found;
    }

    // ---------- rule 4: unexplained numbers ----------

    private List<Finding> CheckMagicNumbers(string[] lines)
    {
        var found = new List<Finding>();
        var alreadyReported = new List<string>();

        for (int i = 0; i < lines.Length && found.Count < MaxReportsPerRule; i++)
        {
            string line = lines[i];
            if (IsComment(line)) continue;

            // A line that names the number is the fix, not the problem. That includes
            // the ALL_CAPS convention, which is how Python and JavaScript spell a constant.
            if (LineNamesAConstant(line)) continue;

            foreach (Match match in Regex.Matches(line, @"\b\d+(\.\d+)?\b"))
            {
                string number = match.Value;
                if (HarmlessNumbers.Contains(number)) continue;
                if (alreadyReported.Contains(number)) continue;

                alreadyReported.Add(number);
                found.Add(new Finding
                {
                    RuleId = "magic-number",
                    Title = "Give " + number + " a name",
                    Problem = "The number " + number + " appears on line " + (i + 1) + " with nothing to say "
                              + "what it means. The next person has to guess whether it is safe to change.",
                    Suggestion = "Move it into a named constant so the value explains itself and there is one "
                                 + "place to edit when it changes.",
                    Line = i + 1,
                    Severity = 2
                });
            }
        }

        return found;
    }

    // ---------- rule 5: names that say nothing ----------

    private List<Finding> CheckWeakNames(string[] lines)
    {
        var found = new List<Finding>();
        var alreadyReported = new List<string>();

        for (int i = 0; i < lines.Length && found.Count < MaxReportsPerRule; i++)
        {
            string line = lines[i];
            if (IsComment(line)) continue;

            foreach (string name in DeclaredNames(line))
            {
                string lower = name.ToLowerInvariant();

                bool weak = WeakNames.Contains(lower);

                // Single letters are fine as loop counters and nowhere else.
                if (name.Length == 1 && !IsLoopHeader(line)) weak = true;

                if (!weak) continue;
                if (alreadyReported.Contains(name)) continue;

                alreadyReported.Add(name);
                found.Add(new Finding
                {
                    RuleId = "weak-name",
                    Title = "Rename " + name,
                    Problem = "The name " + name + " on line " + (i + 1) + " describes the variable's existence, "
                              + "not its contents. Anyone reading the code below has to trace it back to find out what it holds.",
                    Suggestion = "Name it after what it holds, so the lines that use it read as a sentence.",
                    Line = i + 1,
                    Severity = 2
                });
            }
        }

        return found;
    }

    // ---------- rule 6: lines that run off the screen ----------

    private List<Finding> CheckLongLines(string[] lines)
    {
        var found = new List<Finding>();

        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].TrimEnd().Length <= MaxLineLength) continue;

            found.Add(new Finding
            {
                RuleId = "long-line",
                Title = "Break up line " + (i + 1),
                Problem = "Line " + (i + 1) + " is " + lines[i].TrimEnd().Length + " characters. It scrolls off "
                          + "the side in a side-by-side diff, which is exactly where it will be read during review.",
                Suggestion = "Split it across lines at the operators, or name the middle of the expression.",
                Line = i + 1,
                Severity = 1
            });
            break;
        }

        return found;
    }

    // ---------- rule 7: errors caught and thrown away ----------

    private List<Finding> CheckSwallowedErrors(string[] lines)
    {
        var found = new List<Finding>();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();

            bool isCatch = line.StartsWith("catch") || line.StartsWith("} catch") || line.StartsWith("except");
            if (!isCatch) continue;

            if (!CatchBodyIsEmpty(lines, i)) continue;

            found.Add(new Finding
            {
                RuleId = "swallowed-error",
                Title = "Do something with the caught error",
                Problem = "The catch block on line " + (i + 1) + " is empty, so when this fails it fails silently. "
                          + "The bug report will say the feature does nothing, with no trace of why.",
                Suggestion = "Log the exception with enough context to find it, or let it travel up to a caller "
                             + "that can actually handle it.",
                Line = i + 1,
                Severity = 3
            });
        }

        return found;
    }

    // ---------- rule 8: debugging left behind ----------

    private List<Finding> CheckDebugLeftovers(string[] lines)
    {
        string[] markers =
        {
            "Console.WriteLine", "Console.Write", "Debug.WriteLine",
            "console.log", "System.out.println", "printf(", "print("
        };

        var found = new List<Finding>();

        for (int i = 0; i < lines.Length && found.Count < MaxReportsPerRule; i++)
        {
            if (IsComment(lines[i])) continue;

            foreach (string marker in markers)
            {
                if (!lines[i].Contains(marker)) continue;

                found.Add(new Finding
                {
                    RuleId = "debug-leftover",
                    Title = "Remove the debug output on line " + (i + 1),
                    Problem = "A " + marker.TrimEnd('(') + " call is sitting in the middle of the logic. It was "
                              + "useful while writing this, but in production it is noise in the logs at best.",
                    Suggestion = "Delete it, or route it through the logger at the right level if it is genuinely "
                                 + "worth recording.",
                    Line = i + 1,
                    Severity = 2
                });
                break;
            }
        }

        return found;
    }

    // ---------- rule 9: code left commented out ----------

    private List<Finding> CheckCommentedOutCode(string[] lines)
    {
        var found = new List<Finding>();

        for (int i = 0; i < lines.Length; i++)
        {
            if (!IsComment(lines[i])) continue;

            string body = lines[i].Trim().TrimStart('/', '#', '*', ' ');
            if (body.Length == 0) continue;

            // If it ends in a semicolon or brace, or looks like a call, it is code and not prose.
            bool looksLikeCode = body.EndsWith(";") || body.EndsWith("{") || body.EndsWith("}")
                                 || Regex.IsMatch(body, @"^\w[\w\.]*\s*\(.*\)\s*;?$");
            if (!looksLikeCode) continue;

            found.Add(new Finding
            {
                RuleId = "commented-out-code",
                Title = "Delete the commented-out code on line " + (i + 1),
                Problem = "Line " + (i + 1) + " is code that has been commented out rather than removed. A reader "
                          + "cannot tell whether it is a work in progress, a rollback waiting to happen, or forgotten.",
                Suggestion = "Delete it. Version control already remembers it, and it will be easier to find there "
                             + "than in a comment nobody trusts.",
                Line = i + 1,
                Severity = 1
            });
            break;
        }

        return found;
    }

    // ---------- rule 10: unfinished work markers ----------

    private List<Finding> CheckUnfinishedWork(string[] lines)
    {
        string[] markers = { "TODO", "FIXME", "HACK", "XXX" };
        var found = new List<Finding>();

        for (int i = 0; i < lines.Length && found.Count < MaxReportsPerRule; i++)
        {
            foreach (string marker in markers)
            {
                if (!lines[i].Contains(marker)) continue;

                found.Add(new Finding
                {
                    RuleId = "unfinished-work",
                    Title = "Resolve the " + marker + " on line " + (i + 1),
                    Problem = "A " + marker + " marker is still in the code. Once this merges it stops being a "
                              + "reminder and becomes part of the codebase nobody owns.",
                    Suggestion = "Finish it before review, or raise a ticket and reference it here so the work "
                                 + "is tracked somewhere people actually look.",
                    Line = i + 1,
                    Severity = 1
                });
                break;
            }
        }

        return found;
    }

    // ---------- rule 11: two naming styles in one file ----------

    private List<Finding> CheckMixedNaming(string[] lines)
    {
        var found = new List<Finding>();

        int snakeCount = 0;
        int camelCount = 0;
        int firstMixedLine = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            if (IsComment(lines[i])) continue;

            foreach (string name in DeclaredNames(lines[i]))
            {
                if (name.Contains("_") && name == name.ToLowerInvariant())
                {
                    snakeCount++;
                    if (firstMixedLine == 0) firstMixedLine = i + 1;
                }
                else if (Regex.IsMatch(name, @"^[a-z]+[A-Z]"))
                {
                    camelCount++;
                    if (firstMixedLine == 0) firstMixedLine = i + 1;
                }
            }
        }

        if (snakeCount >= 2 && camelCount >= 2)
        {
            found.Add(new Finding
            {
                RuleId = "mixed-naming",
                Title = "Settle on one naming style",
                Problem = "The snippet mixes snake_case and camelCase names (" + snakeCount + " and " + camelCount
                          + " of them). Readers end up pausing on the style instead of the logic.",
                Suggestion = "Pick whichever style the rest of the codebase uses and rename the odd ones out.",
                Line = firstMixedLine,
                Severity = 1
            });
        }

        return found;
    }

    // ---------- rule 12: the same line written again and again ----------

    private List<Finding> CheckRepeatedLines(string[] lines)
    {
        var counts = new Dictionary<string, int>();
        var firstSeen = new Dictionary<string, int>();

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();

            // Short lines and braces repeat for good reasons.
            if (line.Length < 20) continue;
            if (IsComment(line)) continue;

            if (!counts.ContainsKey(line))
            {
                counts[line] = 0;
                firstSeen[line] = i + 1;
            }
            counts[line]++;
        }

        var found = new List<Finding>();

        foreach (var pair in counts)
        {
            if (pair.Value < RepeatedLineThreshold) continue;
            if (found.Count >= MaxReportsPerRule) break;

            found.Add(new Finding
            {
                RuleId = "repeated-line",
                Title = "Pull out the line repeated " + pair.Value + " times",
                Problem = "The same statement appears " + pair.Value + " times, starting at line "
                          + firstSeen[pair.Key] + ". A change to one of them has to be made to all of them, "
                          + "and the one that gets missed is the bug.",
                Suggestion = "Move it into a single method and call that instead.",
                Line = firstSeen[pair.Key],
                Severity = 2
            });
        }

        return found;
    }

    // ---------- picking what to show ----------

    // Worst first, but never two of the same rule, so the developer gets three
    // different things to fix rather than three flavours of one complaint.
    private List<Finding> PickTopThree(List<Finding> findings)
    {
        var chosen = new List<Finding>();
        var rulesUsed = new List<string>();

        foreach (Finding finding in findings)
        {
            if (rulesUsed.Contains(finding.RuleId)) continue;

            chosen.Add(finding);
            rulesUsed.Add(finding.RuleId);

            if (chosen.Count == 3) break;
        }

        return chosen;
    }

    // ---------- the good news ----------

    // Look for something the code genuinely does well. The checks run in order
    // and the first one that holds wins, so the note is specific rather than polite.
    private string WritePositiveNote(string[] lines, List<ParsedMethod> methods, List<Finding> findings)
    {
        bool NoFinding(string ruleId)
        {
            return !findings.Any(f => f.RuleId == ruleId);
        }

        if (HasGuardClauses(lines, methods))
        {
            return "The input checks sit right at the top of the function and get the failure cases out of the "
                   + "way early. That is what keeps the rest of the body readable, and it is easy to skip when writing code quickly.";
        }

        if (HasNamedConstants(lines) && NoFinding("magic-number"))
        {
            return "Values that could easily have been dropped in as bare numbers have been given names instead. "
                   + "Anyone changing them later will know what they are changing.";
        }

        if (methods.Count > 0 && methods.All(m => m.LineCount <= 20))
        {
            return "Every function here stays under twenty lines and does one job. That is the single biggest "
                   + "reason this snippet is quick to read.";
        }

        if (HasHelpfulComments(lines) && NoFinding("commented-out-code"))
        {
            return "The comments explain why the code does what it does rather than restating it. That is the "
                   + "kind of comment that is still true a year from now.";
        }

        if (NoFinding("weak-name") && NoFinding("mixed-naming"))
        {
            return "The names are consistent and say what they hold, so the logic can be followed without "
                   + "jumping back to the declarations.";
        }

        if (NoFinding("long-line") && NoFinding("deep-nesting"))
        {
            return "The formatting is even and the code stays shallow, so the shape of the logic is visible at a glance.";
        }

        // Even code with real problems usually gets something right. Say that
        // rather than falling back on flattery.
        if (HasDescriptiveMethodNames(methods))
        {
            return "The method names say what they actually do, so the call sites read clearly even where the "
                   + "bodies need work. That is the part that would have been most annoying to fix later.";
        }

        return "The snippet is short enough to take in at once, which makes everything below easy to act on.";
    }

    private bool HasGuardClauses(string[] lines, List<ParsedMethod> methods)
    {
        foreach (ParsedMethod method in methods)
        {
            // Look at the first few lines of the body for an early exit.
            int last = Math.Min(method.StartLine + 4, lines.Length);

            for (int i = method.StartLine; i < last; i++)
            {
                string line = lines[i].Trim();
                if (!line.StartsWith("if")) continue;

                if (line.Contains("return") || line.Contains("throw")) return true;

                // The exit might be on the next line.
                if (i + 1 < lines.Length)
                {
                    string next = lines[i + 1].Trim();
                    if (next.StartsWith("return") || next.StartsWith("throw") || next.StartsWith("raise")) return true;
                }
            }
        }

        return false;
    }

    private bool HasNamedConstants(string[] lines)
    {
        return lines.Any(l => !IsComment(l) && LineNamesAConstant(l));
    }

    // Does this line give a value a name that will hold still? Covers the keyword
    // spellings and the ALL_CAPS convention used where there is no keyword.
    private bool LineNamesAConstant(string line)
    {
        if (line.Contains("const ") || line.Contains("readonly ") || line.Contains("static final")) return true;

        return Regex.IsMatch(line, @"^\s*[A-Z][A-Z0-9_]{2,}\s*=[^=]");
    }

    // A name like ProcessOrder tells you something; calc or doIt does not.
    private bool HasDescriptiveMethodNames(List<ParsedMethod> methods)
    {
        if (methods.Count == 0) return false;

        return methods.All(m => m.Name.Length >= 6 && !WeakNames.Contains(m.Name.ToLowerInvariant()));
    }

    private bool HasHelpfulComments(string[] lines)
    {
        int comments = lines.Count(IsComment);
        int real = CountRealLines(lines);

        if (real == 0) return false;

        double share = (double)comments / real;
        return share >= 0.05 && share <= 0.40;
    }

    // ---------- score ----------

    // Start at 100 and pay for each problem. The floor stops a rough snippet
    // from landing on zero, which tells the developer nothing useful.
    private int ScoreCode(List<Finding> findings)
    {
        int score = 100;

        foreach (Finding finding in findings)
        {
            if (finding.Severity >= 3) score -= 12;
            else if (finding.Severity == 2) score -= 7;
            else score -= 3;
        }

        if (score < 20) score = 20;
        return score;
    }

    // ---------- reading the code ----------

    // Find the functions in the snippet. This handles the shapes that turn up in
    // C#, Java, JavaScript and Python, which covers most of what gets pasted in.
    private List<ParsedMethod> FindMethods(string[] lines)
    {
        var methods = new List<ParsedMethod>();
        string[] notMethods = { "if", "for", "while", "switch", "catch", "foreach", "using", "lock", "return" };

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            bool isPython = false;

            Match match = Regex.Match(line, @"^\s*def\s+(\w+)\s*\(([^)]*)\)\s*:");
            if (match.Success)
            {
                isPython = true;
            }
            else
            {
                match = Regex.Match(line, @"^\s*(?:async\s+)?function\s+(\w+)\s*\(([^)]*)\)");
            }

            if (!match.Success)
            {
                match = Regex.Match(line, @"^\s*(?:public|private|protected|internal)\s+(?:[\w<>\[\],\?]+\s+)+(\w+)\s*\(([^)]*)\)");
            }

            if (!match.Success) continue;

            string name = match.Groups[1].Value;
            if (notMethods.Contains(name)) continue;

            methods.Add(new ParsedMethod
            {
                Name = name,
                Parameters = match.Groups[2].Value,
                StartLine = i + 1,
                BaseIndent = LeadingSpaces(line),
                EndLine = isPython ? FindPythonEnd(lines, i) : FindBraceEnd(lines, i)
            });
        }

        return methods;
    }

    // A Python body ends when the indentation comes back to the level of the def.
    private int FindPythonEnd(string[] lines, int start)
    {
        int defIndent = LeadingSpaces(lines[start]);

        for (int i = start + 1; i < lines.Length; i++)
        {
            if (IsBlank(lines[i])) continue;
            if (LeadingSpaces(lines[i]) <= defIndent) return i;
        }

        return lines.Length;
    }

    // A braced body ends when the braces balance out again.
    private int FindBraceEnd(string[] lines, int start)
    {
        int depth = 0;
        bool opened = false;

        for (int i = start; i < lines.Length; i++)
        {
            foreach (char c in lines[i])
            {
                if (c == '{')
                {
                    depth++;
                    opened = true;
                }
                else if (c == '}')
                {
                    depth--;
                }
            }

            if (opened && depth <= 0) return i + 1;
        }

        return lines.Length;
    }

    // Pull out variable names being declared or assigned on this line.
    private List<string> DeclaredNames(string line)
    {
        var names = new List<string>();

        // C#, Java, JavaScript: a type or keyword, then the name, then an assignment.
        foreach (Match match in Regex.Matches(line,
                     @"\b(?:var|let|const|int|long|double|float|decimal|bool|string|String|object)\s+(\w+)\s*="))
        {
            names.Add(match.Groups[1].Value);
        }

        // Python: a bare name at the start of the line, then an assignment.
        Match python = Regex.Match(line, @"^\s*(\w+)\s*=[^=]");
        if (python.Success) names.Add(python.Groups[1].Value);

        return names;
    }

    private int CountParameters(string parameters)
    {
        if (string.IsNullOrWhiteSpace(parameters)) return 0;

        // Split on commas that are not inside generics like Dictionary<string, int>.
        int depth = 0;
        int count = 1;

        foreach (char c in parameters)
        {
            if (c == '<' || c == '(' || c == '[') depth++;
            else if (c == '>' || c == ')' || c == ']') depth--;
            else if (c == ',' && depth == 0) count++;
        }

        return count;
    }

    // Is the catch block on this line empty?
    private bool CatchBodyIsEmpty(string[] lines, int catchLine)
    {
        for (int i = catchLine; i < lines.Length; i++)
        {
            string line = lines[i].Trim();

            // Python writes it as except: followed by pass.
            if (line == "pass") return true;

            // Skip past the catch line itself and the opening brace.
            if (i == catchLine) continue;
            if (line == "{" || line.Length == 0) continue;

            // The first real line of the body: a closing brace means nothing was done.
            return line == "}";
        }

        return false;
    }

    // ---------- small helpers ----------

    // How deep is this line inside its own method? If we could not work out which
    // method it belongs to, fall back to plain indentation from the left edge.
    private int NestingLevel(string line, int lineNumber, List<ParsedMethod> methods)
    {
        ParsedMethod? owner = methods.FirstOrDefault(m => lineNumber > m.StartLine && lineNumber <= m.EndLine);

        if (owner == null) return LeadingSpaces(line) / 4;

        int fromMethodStart = LeadingSpaces(line) - owner.BaseIndent;
        return (fromMethodStart / 4) - 1;
    }

    private int LeadingSpaces(string line)
    {
        int spaces = 0;

        foreach (char c in line)
        {
            if (c == ' ') spaces++;
            else if (c == '\t') spaces += 4;
            else break;
        }

        return spaces;
    }

    private bool IsBlank(string line)
    {
        return string.IsNullOrWhiteSpace(line);
    }

    private bool IsComment(string line)
    {
        string trimmed = line.TrimStart();
        return trimmed.StartsWith("//") || trimmed.StartsWith("#") || trimmed.StartsWith("*");
    }

    private bool IsLoopHeader(string line)
    {
        string trimmed = line.TrimStart();
        return trimmed.StartsWith("for") || trimmed.StartsWith("while") || trimmed.StartsWith("foreach");
    }

    private int CountRealLines(string[] lines)
    {
        return lines.Count(l => !IsBlank(l));
    }
}
