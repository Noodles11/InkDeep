using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using InkDeep.Core.Items;
using InkDeep.Core.Plane;
using Xunit;

namespace InkDeep.Core.Tests;

/// <summary>
/// docs/PEARLS.md's tables are generated from the catalogue and the game's own captions: this test renders them and
/// fails when the page has fallen behind. Run with INKDEEP_WRITE_DOCS=1 to write them into the page (between its
/// "generated" markers; the prose round them is the page's own).
/// </summary>
public class PearlsPageTests
{
    const string Begin = "<!-- generated: PearlsPageTests (INKDEEP_WRITE_DOCS=1 dotnet test regenerates it) -->";
    const string End = "<!-- end of generated -->";

    static readonly Lazy<ItemCatalog> Catalog = new(() =>
        ItemCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "items.json"))));

    static string Page()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var page = Path.Combine(dir.FullName, "docs", "PEARLS.md");
            if (File.Exists(page)) return page;
        }
        throw new FileNotFoundException("docs/PEARLS.md");
    }

    static string Cell(string s) => s.Replace("|", "\\|");

    static string Name(string id) => Catalog.Value.TryGet(id, out var item) ? item.Name : id;

    static readonly (PearlFamily Family, string Line)[] Families =
    {
        (PearlFamily.Shots, "They change her shots and nothing else."),
        (PearlFamily.Optics, "They change her beam and nothing else."),
        (PearlFamily.Biology, "They change her body: how she swims, dashes, mends and gathers."),
        (PearlFamily.Active, "Used with a tap of their button, each use for lumens. She carries one."),
    };

    /// <summary>The generated part of docs/PEARLS.md.</summary>
    public static string Render()
    {
        var c = Catalog.Value;
        var sb = new StringBuilder();
        sb.AppendLine(Begin);
        foreach (var (family, line) in Families)
        {
            var these = c.Items.Where(i => i.Family == family).ToList();
            if (these.Count == 0) continue;
            sb.AppendLine();
            sb.AppendLine($"### {family} ({these.Count})");
            sb.AppendLine();
            sb.AppendLine(line);
            sb.AppendLine();
            sb.AppendLine("| Pearl | What it does | Price | Found in |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var i in these)
                sb.AppendLine($"| **{i.Name}** | {Cell(ItemCaption.Describe(i))} | {Cell(ItemCaption.Price(i))} | {string.Join(", ", i.Pools.Select(PearlWords.Pool))} |");
        }
        sb.AppendLine();
        sb.AppendLine("### Modifiers");
        sb.AppendLine();
        sb.AppendLine("What a Rare or a Legendary pearl has besides the pearl itself: one of these, equally likely within its class.");
        sb.AppendLine();
        sb.AppendLine("| Pearl | Rare | Legendary |");
        sb.AppendLine("|---|---|---|");
        foreach (var i in c.Items.Where(i => i.Modifiers.Count > 0))
        {
            string Of(PearlClass cls) => string.Join("<br>", i.Modifiers.Where(m => m.Class == cls).Select(m => $"**{m.Name}:** {ItemCaption.Modifier(m)}"));
            sb.AppendLine($"| **{i.Name}** | {Of(PearlClass.Rare)} | {Of(PearlClass.Legendary)} |");
        }
        sb.AppendLine();
        sb.AppendLine("### Synergies");
        sb.AppendLine();
        sb.AppendLine("What pearls make together, named. The card of the pearl that completes one says so; made, it rings with a chime and a ring of her light.");
        sb.AppendLine();
        sb.AppendLine("| Synergy | Needs | What happens |");
        sb.AppendLine("|---|---|---|");
        foreach (var y in c.Synergies)
            sb.AppendLine($"| **{y.Name}** | {string.Join(" + ", y.Requires.Select(Name))} | {Cell(y.Description)} |");
        sb.AppendLine();
        sb.Append(End);
        return sb.ToString().Replace("\r\n", "\n");
    }

    [Fact]
    public void The_pearls_page_is_generated_from_the_catalogue()
    {
        var path = Page();
        var page = File.ReadAllText(path).Replace("\r\n", "\n");
        int a = page.IndexOf(Begin, StringComparison.Ordinal), b = page.IndexOf(End, StringComparison.Ordinal);
        Assert.True(a >= 0 && b > a, "docs/PEARLS.md has its generated markers");
        var now = page[..a] + Render() + page[(b + End.Length)..];
        if (Environment.GetEnvironmentVariable("INKDEEP_WRITE_DOCS") == "1")
        {
            File.WriteAllText(path, now);
            return;
        }
        Assert.Equal(now, page);
    }

}
