using System.Text.RegularExpressions;

namespace ProjectV.Tests;

/// <summary>Guards docs/styl.md: every value of the look is a token, and both themes have all of them.</summary>
public partial class StyleTests
{
    private static readonly string Web = Path.Combine(Repository.Root, "src", "ProjectV.Web");
    private static readonly string Tokens = WithoutComments(File.ReadAllText(Path.Combine(Web, "tokens.css")));

    public static TheoryData<string> Pages => [.. Directory.GetFiles(Web, "*.*", SearchOption.AllDirectories)
        .Where(f => Path.GetExtension(f) is ".css" or ".html" or ".js" && Path.GetFileName(f) != "tokens.css")
        .Select(f => Path.GetRelativePath(Web, f))];

    [Theory]
    [MemberData(nameof(Pages))]
    public void Values_come_from_tokens(string page)
    {
        var text = WithoutComments(File.ReadAllText(Path.Combine(Web, page)));
        Assert.Empty(WrittenByHand().Matches(text).Select(m => m.Value));
        Assert.DoesNotMatch("style=", text);
        if (page.EndsWith(".css"))
            Assert.Empty(CssByHand().Matches(text).Select(m => m.Value));
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Used_tokens_exist(string page)
    {
        var text = File.ReadAllText(Path.Combine(Web, page));
        var own = Names(text); // a component may compute a value from tokens and give it a name
        Assert.Empty(Used().Matches(text).Select(m => m.Groups[1].Value).Except(Names(Tokens)).Except(own));
    }

    [Fact]
    public void Both_themes_have_the_same_tokens()
    {
        var dark = Names(Block("dark"));
        Assert.NotEmpty(dark);
        Assert.Equal(dark.Order(), Names(Block("light")).Order());
    }

    /// <summary>Nothing lies in the window on its own: it is a tile, a group of tiles or a handle between them. The gaps then come from .tiles.</summary>
    [Fact]
    public void Everything_in_the_window_is_in_a_tile()
    {
        var open = new Stack<string>();
        var loose = new List<string>();
        foreach (Match tag in Tag().Matches(Regex.Replace(File.ReadAllText(Path.Combine(Web, "window.html")), "<!.*?>", "", RegexOptions.Singleline)))
        {
            if (tag.Value.StartsWith("</"))
            {
                open.TryPop(out _); // the last one is the page itself, which is not counted
                continue;
            }
            var name = tag.Groups[1].Value;
            if (name is "html" or "meta" or "link" or "input")
                continue;
            var classes = $" {Class().Match(tag.Value).Groups[1].Value} ";
            // The window itself holds only the tiles and its own frame.
            var allowed = open.Count == 0 ? classes.Contains(" tiles ") || tag.Value.Contains("id=\"frame\"") || tag.Value.Contains("id=\"grip\"") || name is "title" or "script"
                : !open.Peek().Contains(" tiles ") || classes.Contains(" tile ") || classes.Contains(" tiles ") || classes.Contains(" divider ");
            if (!allowed)
                loose.Add(tag.Value);
            open.Push(classes);
        }
        Assert.Empty(loose);
    }

    /// <summary>A darker gap drawn anywhere else would be a tile made by hand.</summary>
    [Fact]
    public void Only_the_tiles_draw_gaps() =>
        Assert.Equal(["elements.css"], Directory.GetFiles(Web, "*.*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".css" or ".html" or ".js" && Path.GetFileName(f) != "tokens.css" && File.ReadAllText(f).Contains("--color-gap"))
            .Select(Path.GetFileName));

    /// <summary>The documentation is the source of the convention, so the file must say the same.</summary>
    [Fact]
    public void Documentation_describes_every_token()
    {
        var described = File.ReadAllText(Path.Combine(Repository.Root, "docs", "styl.md"));
        Assert.All(Names(Tokens), name => Assert.Contains($"`{name}`", described));
    }

    private static string Block(string theme) => Regex.Match(Tokens, $@"data-theme=""{theme}""\]\s*{{(.*?)}}", RegexOptions.Singleline).Groups[1].Value;

    private static HashSet<string> Names(string css) => [.. Declared().Matches(css).Select(m => m.Groups[1].Value)];

    private static string WithoutComments(string text) => Regex.Replace(text, @"/\*.*?\*/|^\s*//.*?$|\s// .*?$", "", RegexOptions.Singleline | RegexOptions.Multiline);

    [GeneratedRegex(@"</?([a-z][a-z0-9]*)[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex("class=\"([^\"]*)\"")]
    private static partial Regex Class();

    [GeneratedRegex(@"(--[\w-]+)\s*:")]
    private static partial Regex Declared();

    [GeneratedRegex(@"(--(?:color|font|text|weight|space|radius|size|motion|layer)-[\w-]+)(?!\s*:)")]
    private static partial Regex Used();

    /// <summary>A colour or a size. Zero, 1px of a border and 2px of a frame are allowed. Black in a mask is not a colour but "visible".</summary>
    [GeneratedRegex(@"#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})\b|\b(?:rgba?|hsla?|hwb|lab|lch|oklab|oklch)\((?!0 0 0 /)|(?<![\w.])(?!(?:0|1|2)px)\d*\.?\d+(?:px|rem|em|pt)\b")]
    private static partial Regex WrittenByHand();

    [GeneratedRegex(@"(?<![\w.-])\d*\.?\d+m?s\b|z-index:\s*[1-9]\d*|font-weight:\s*\d+")]
    private static partial Regex CssByHand();
}
