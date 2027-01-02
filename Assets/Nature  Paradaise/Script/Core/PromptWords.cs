using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>
/// Takes an interaction text apart for the card beside the thing. Written as "E: duduk" or "Tahan F: lempar kail", several parted by
/// "|" or a new line; a line without a key before the first one is the title, anything else the small print.
/// </summary>
public static class PromptWords
{
    public sealed class Said { public string title = "", info = ""; /// <summary>"Bintang: 4" on a line of its own: a row of five stars under the title; -1 without.</summary>
        public int stars = -1; public readonly List<(string verb, string key, string action)> actions = new(); }

    const string Keys = @"(?:WASD|Shift|Enter|Return|Escape|Esc|Space|Tab|Klik|(?:Left|Right|Up|Down)Arrow|Alpha\d|[A-Z])";
    static readonly Regex Parts = new(@"\s*\|\s*|\s{2,}|\s+•\s+"), Sizes = new(@"</?size[^>]*>");
    static readonly Regex Rated = new(@"^Bintang: (\d)$");
    static readonly Regex Action = new(@"^(?:(Tekan|Tahan|Lepas)\s+)?(" + Keys + @"(?:\s*(?:/|\+|lalu)\s*" + Keys + @")*)(?:\s*:\s*|\s+-\s+|\s+untuk\s+)(.+)$");

    public static Said Read(string text)
    {
        var said = new Said();
        foreach (string raw in Sizes.Replace(text ?? "", "").Split('\n'))
        {
            bool first = true; var rated = Rated.Match(raw.Trim());
            if (rated.Success) { said.stars = int.Parse(rated.Groups[1].Value); continue; }
            foreach (string part in Parts.Split(raw.Trim()))
            {
                if (part.Length == 0) continue;
                var found = Action.Match(part);
                if (found.Success)
                {
                    string action = found.Groups[3].Value; int dash = action.IndexOf(" — ");
                    if (dash > 0) { Add(ref said.info, action.Substring(dash + 3), "\n"); action = action.Substring(0, dash); }
                    said.actions.Add((found.Groups[1].Success ? found.Groups[1].Value : "Tekan", Short(found.Groups[2].Value), action.Trim()));
                }
                else if (said.title.Length == 0 && said.actions.Count == 0) said.title = part;
                else Add(ref said.info, part, first ? "\n" : " · ");
                first = false;
            }
        }
        return said;
    }

    static void Add(ref string all, string more, string between) => all = all.Length == 0 ? Large(more) : all + between + more;

    static string Short(string key) => key.Replace("Return", "Enter").Replace("Escape", "Esc").Replace("LeftArrow", "←").Replace("RightArrow", "→")
        .Replace("UpArrow", "↑").Replace("DownArrow", "↓").Replace("Alpha", "").Replace(" lalu ", " + ").Replace("/", " / ").Replace("  ", " ");

    public static string Large(string text) => text.Length == 0 ? text : char.ToUpper(text[0]) + text.Substring(1);
    public static string Small(string text) => text.Length == 0 ? text : char.ToLower(text[0]) + text.Substring(1);
}
