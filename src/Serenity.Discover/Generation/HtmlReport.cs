using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Serenity.Discover.Generation;

/// <summary>
/// A self-contained HTML report of a generation run: problems linked to the Things they're about, the code tree as
/// generated, every shared class with its members, and the provider enumerations and records. Written on every run,
/// also when there are errors.
/// </summary>
internal static partial class HtmlReport
{
    public static string Build(ReportInput input)
    {
        HashSet<string> errorIds = [.. input.Diagnostics.Where(d => d.IsError).SelectMany(d => d.ThingIds)];
        HashSet<string> warningIds = [.. input.Diagnostics.Where(d => !d.IsError).SelectMany(d => d.ThingIds)];
        Dictionary<string, ModelNode> byId = input.Nodes.GroupBy(n => n.Info.Id).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        StringBuilder html = new();
        html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        html.Append("<title>Serenity model report</title><style>").Append(Css).Append("</style></head><body>");

        Header(html, input);
        Problems(html, input, byId);
        Tree(html, input, byId, errorIds, warningIds);
        Labels(html, input);
        Classes(html, input, errorIds);
        Types(html, input);
        Files(html, input);

        html.Append("<script>").Append(Script).Append("</script></body></html>");
        return html.ToString();
    }

    private static void Header(StringBuilder html, ReportInput input)
    {
        int errors = input.Diagnostics.Count(d => d.IsError);
        int warnings = input.Diagnostics.Count - errors;
        int enumerations = input.Types.Values.Sum(t => t.Enumerations.Count);
        int records = input.Types.Values.Sum(t => t.Records.Count);

        html.Append("<header><div class=\"title\"><h1>Serenity model</h1>");
        html.Append(errors > 0
            ? $"<span class=\"badge error\">{errors} error{Plural(errors)}: nothing written</span>"
            : "<span class=\"badge ok\">Generated</span>");
        html.Append($"<span class=\"muted\">{H(input.Timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))}</span></div>");

        html.Append("<div class=\"stats\">");
        Stat(html, input.Nodes.Count, "Things");
        Stat(html, input.RootNames.Count, "roots");
        Stat(html, input.Classes.Count, "classes");
        Stat(html, enumerations, "enumerations");
        Stat(html, records, "records");
        Stat(html, input.Labels.Count, "labels");
        Stat(html, errors, "errors", errors > 0 ? "error" : null);
        Stat(html, warnings, "warnings", warnings > 0 ? "warning" : null);
        html.Append("</div>");

        html.Append("<table class=\"providers\"><tr><th>Provider</th><th>Things</th><th>Classes</th><th>Namespace</th></tr>");
        foreach (ProviderThings provider in input.Discovered)
        {
            html.Append($"<tr><td>{H(provider.Provider)}</td><td>{provider.Things.Count}</td>");
            html.Append($"<td>{input.Classes.Values.Count(c => c.Provider == provider.Provider)}</td>");
            html.Append($"<td><code>{H(GenerationRules.TypesNamespace(provider.Provider))}</code></td></tr>");
        }

        html.Append("</table>");
        html.Append("<div class=\"toolbar\"><input id=\"search\" type=\"search\" placeholder=\"Filter by name, id, kind or class…\" autocomplete=\"off\">");
        html.Append("<button data-toggle=\"open\">Expand all</button><button data-toggle=\"close\">Collapse all</button></div></header>");
    }

    private static void Problems(StringBuilder html, ReportInput input, Dictionary<string, ModelNode> byId)
    {
        if (input.Diagnostics.Count == 0)
        {
            return;
        }

        html.Append("<section><h2>Problems</h2><ul class=\"problems\">");
        foreach (Diagnostic diagnostic in input.Diagnostics.OrderByDescending(d => d.IsError))
        {
            html.Append($"<li class=\"{(diagnostic.IsError ? "error" : "warning")}\"><span class=\"tag\">{(diagnostic.IsError ? "error" : "warning")}</span>");
            html.Append($"<span>{H(diagnostic.Message)}</span>");
            foreach (string id in diagnostic.ThingIds.Distinct(StringComparer.Ordinal))
            {
                html.Append(byId.ContainsKey(id)
                    ? $"<a class=\"chip\" href=\"#{ThingAnchor(id)}\">{H(id)}</a>"
                    : $"<span class=\"chip\">{H(id)}</span>");
            }

            html.Append("</li>");
        }

        html.Append("</ul></section>");
    }

    private static void Tree(StringBuilder html, ReportInput input, Dictionary<string, ModelNode> byId, HashSet<string> errorIds, HashSet<string> warningIds)
    {
        html.Append("<section><h2>Code tree</h2>");
        if (input.Layout is null)
        {
            html.Append("<p class=\"muted\">Code could not be emitted (a kind has no class); showing the placement instead.</p>");
        }

        foreach (string root in input.RootNames)
        {
            html.Append($"<details class=\"root\" open data-search=\"{H(root.ToLowerInvariant())}\"><summary><span class=\"name\">{H(root)}</span><span class=\"muted\">root</span></summary><div class=\"children\">");

            if (input.Layout is not null && input.Layout.TryGetValue(root, out List<ContainerMember>? members))
            {
                LayoutMembers(html, input, root, members, errorIds, warningIds);
            }
            else
            {
                foreach (ModelNode node in input.Roots[root].OrderBy(n => n.Identifier, StringComparer.Ordinal))
                {
                    PlainNode(html, input, $"{root}.{node.Identifier}", node, errorIds, warningIds);
                }
            }

            html.Append("</div></details>");
        }

        html.Append("</section>");
    }

    private static void LayoutMembers(StringBuilder html, ReportInput input, string path, List<ContainerMember> members, HashSet<string> errorIds, HashSet<string> warningIds)
    {
        foreach (ContainerMember member in members)
        {
            string memberPath = $"{path}.{member.Name}";

            if (member.Group is { } group)
            {
                html.Append($"<details class=\"group\" open data-search=\"{H(memberPath.ToLowerInvariant())}\"><summary><span class=\"name\">{H(member.Name)}</span>");
                html.Append($"<span class=\"muted\">group · kind {H(group[0].Info.Kind)} · {group.Count}</span></summary><div class=\"children\">");
                LayoutMembers(html, input, memberPath, input.Layout![memberPath], errorIds, warningIds);
                html.Append("</div></details>");
            }
            else if (member.Node is { IsContainer: true } container)
            {
                html.Append($"<details class=\"node{StatusClass(container, errorIds, warningIds)}\" id=\"{ThingAnchor(container.Info.Id)}\" open data-search=\"{H(Search(memberPath, container, input))}\"><summary>");
                ThingLine(html, input, member.Name, memberPath, container);
                html.Append("</summary><div class=\"children\">");
                LayoutMembers(html, input, memberPath, input.Layout![memberPath], errorIds, warningIds);
                html.Append("</div></details>");
            }
            else if (member.Node is { } leaf)
            {
                html.Append($"<div class=\"leaf{StatusClass(leaf, errorIds, warningIds)}\" id=\"{ThingAnchor(leaf.Info.Id)}\" data-search=\"{H(Search(memberPath, leaf, input))}\">");
                ThingLine(html, input, member.Name, memberPath, leaf);
                html.Append("</div>");
            }
        }
    }

    // Fallback when no layout exists: the placement tree with the identifiers the generator computed.
    private static void PlainNode(StringBuilder html, ReportInput input, string path, ModelNode node, HashSet<string> errorIds, HashSet<string> warningIds)
    {
        if (node.Children.Count == 0)
        {
            html.Append($"<div class=\"leaf{StatusClass(node, errorIds, warningIds)}\" id=\"{ThingAnchor(node.Info.Id)}\" data-search=\"{H(Search(path, node, input))}\">");
            ThingLine(html, input, node.Identifier, path, node);
            html.Append("</div>");
            return;
        }

        html.Append($"<details class=\"node{StatusClass(node, errorIds, warningIds)}\" id=\"{ThingAnchor(node.Info.Id)}\" open data-search=\"{H(Search(path, node, input))}\"><summary>");
        ThingLine(html, input, node.Identifier, path, node);
        html.Append("</summary><div class=\"children\">");
        foreach (ModelNode child in node.Children.OrderBy(c => c.Identifier, StringComparer.Ordinal))
        {
            PlainNode(html, input, $"{path}.{child.Identifier}", child, errorIds, warningIds);
        }

        html.Append("</div></details>");
    }

    private static void ThingLine(StringBuilder html, ReportInput input, string name, string path, ModelNode node)
    {
        html.Append($"<span class=\"name\" title=\"{H(path)}\">{H(name)}</span>");
        if (input.Classes.TryGetValue((node.Provider, node.Shape.Kind), out SharedClass? shared))
        {
            html.Append($"<a class=\"class\" href=\"#{ClassAnchor(shared)}\">{H(shared.Name)}</a>");
        }

        if (!string.Equals(Naming.Pascal(node.DisplayName), name, StringComparison.Ordinal))
        {
            html.Append($"<span class=\"source\">“{H(node.DisplayName)}”</span>");
        }

        html.Append($"<code class=\"id\">{H(node.Info.Id)}</code>");

        if (node.Absorbed is { } absorbed)
        {
            html.Append($"<span class=\"pill\" title=\"The device's only main entity: its members are on this node.\">absorbs <code>{H(absorbed.Info.Id)}</code></span>");
        }

        foreach (string label in node.Labels)
        {
            html.Append($"<a class=\"label\" href=\"#{LabelAnchor(label)}\">{H(label)}</a>");
        }

        if (node.IsSecondary)
        {
            html.Append($"<span class=\"pill dim\">{H(node.Info.Hints[GenerationRules.SecondaryHint])}</span>");
        }

        if (node.IsHidden)
        {
            html.Append("<span class=\"pill dim\">hidden</span>");
        }
    }

    // Which Things carry each label, e.g. every device that takes a CR2032 battery.
    private static void Labels(StringBuilder html, ReportInput input)
    {
        if (input.Labels.Count == 0)
        {
            return;
        }

        // Absorbed children are part of their parent node, which already carries their labels.
        HashSet<ModelNode> absorbed = [.. input.Nodes.Where(n => n.Absorbed is not null).Select(n => n.Absorbed!)];

        html.Append("<section><h2>Labels</h2><table class=\"members\"><tr><th>Label</th><th>Things</th></tr>");
        foreach (string label in input.Labels)
        {
            List<ModelNode> carriers = [.. input.Nodes
                .Where(n => !absorbed.Contains(n) && n.Labels.Contains(label, StringComparer.OrdinalIgnoreCase))
                .OrderBy(n => n.DisplayName, StringComparer.OrdinalIgnoreCase)];
            html.Append($"<tr id=\"{LabelAnchor(label)}\" data-search=\"{H(label.ToLowerInvariant())} {H(string.Join(' ', carriers.Select(c => c.DisplayName.ToLowerInvariant())))}\">");
            html.Append($"<td><span class=\"label\">{H(label)}</span> <span class=\"muted\">{carriers.Count}</span></td><td>");
            html.Append(carriers.Count == 0
                ? "<span class=\"muted\">not used</span>"
                : string.Join(" ", carriers.Select(c => $"<a class=\"chip\" href=\"#{ThingAnchor(c.Info.Id)}\">{H(c.DisplayName)}</a>")));
            html.Append("</td></tr>");
        }

        html.Append("</table></section>");
    }

    private static void Classes(StringBuilder html, ReportInput input, HashSet<string> errorIds)
    {
        html.Append("<section><h2>Classes</h2>");
        foreach (IGrouping<string, SharedClass> provider in input.Classes.Values.GroupBy(c => c.Provider).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            html.Append($"<h3>{H(provider.Key)} <code class=\"muted\">{H(GenerationRules.TypesNamespace(provider.Key))}</code></h3>");

            foreach (SharedClass shared in provider.OrderBy(c => c.Name, StringComparer.Ordinal))
            {
                List<ModelNode> users = [.. input.Nodes.Where(n => n.Provider == shared.Provider && n.Info.Kind == shared.Kind)];
                bool hasError = users.Any(u => errorIds.Contains(u.Info.Id));
                int members = shared.Properties.Count + shared.Commands.Count + shared.Events.Count + shared.Relations.Count;
                string search = $"{shared.Name} {shared.Kind} {string.Join(' ', users.Select(u => u.Info.Id))}".ToLowerInvariant();

                html.Append($"<details class=\"card{(hasError ? " has-error" : string.Empty)}\" id=\"{ClassAnchor(shared)}\" data-search=\"{H(search)}\"><summary>");
                html.Append($"<span class=\"name\">{H(shared.Name)}</span><span class=\"muted\">kind {H(shared.Kind)} · {users.Count} Thing{Plural(users.Count)} · {members} member{Plural(members)}</span></summary>");

                if (members > 0)
                {
                    html.Append("<table class=\"members\"><tr><th></th><th>Member</th><th>Type / signature</th><th>Source</th><th>Notes</th></tr>");
                    foreach (PropertyMember p in shared.Properties)
                    {
                        MemberRow(html, "property", p.Name, ShortType(p.Type), p.SourceName, p.Doc);
                    }

                    foreach (CommandMember c in shared.Commands)
                    {
                        string signature = $"({string.Join(", ", c.Parameters.Select(p => $"{ShortType(p.Type)} {p.Name}{(p.Optional ? " = null" : string.Empty)}"))})";
                        MemberRow(html, "command", c.Name, signature, c.SourceName, null);
                    }

                    foreach (EventMember e in shared.Events)
                    {
                        MemberRow(html, "event", e.Name, e.PayloadType is null ? "(no payload)" : ShortType(e.PayloadType), e.SourceName, null);
                    }

                    foreach (RelationMember r in shared.Relations)
                    {
                        MemberRow(html, "relation", r.Name, "IReadOnlyList<Thing>", r.SourceName, null);
                    }

                    html.Append("</table>");
                }

                html.Append("<div class=\"users\">");
                foreach (ModelNode user in users.OrderBy(u => u.Info.Id, StringComparer.Ordinal))
                {
                    html.Append($"<a class=\"chip{(errorIds.Contains(user.Info.Id) ? " error" : string.Empty)}\" href=\"#{ThingAnchor(user.Info.Id)}\">{H(user.Info.Id)}</a>");
                }

                html.Append("</div></details>");
            }
        }

        html.Append("</section>");
    }

    private static void MemberRow(StringBuilder html, string kind, string name, string type, string source, string? notes)
    {
        html.Append($"<tr><td><span class=\"kind {kind}\">{kind}</span></td><td><b>{H(name)}</b></td><td><code>{H(type)}</code></td>");
        html.Append($"<td><code class=\"muted\">{H(source)}</code></td><td class=\"muted\">{H(notes ?? string.Empty)}</td></tr>");
    }

    private static void Types(StringBuilder html, ReportInput input)
    {
        if (input.Types.Values.All(t => t.Enumerations.Count == 0 && t.Records.Count == 0))
        {
            return;
        }

        html.Append("<section><h2>Enumerations and records</h2>");
        foreach (ProviderTypes types in input.Types.Values.OrderBy(t => t.Provider, StringComparer.Ordinal))
        {
            if (types.Enumerations.Count == 0 && types.Records.Count == 0)
            {
                continue;
            }

            html.Append($"<h3>{H(types.Provider)}</h3><table class=\"members\">");
            foreach ((string name, IReadOnlyList<string> values) in types.Enumerations)
            {
                html.Append($"<tr data-search=\"{H(name.ToLowerInvariant())}\"><td><span class=\"kind enum\">enum</span></td><td><b>{H(name)}</b></td><td>");
                html.Append(string.Join(" ", values.Select(v => $"<code>{H(v)}</code>"))).Append("</td></tr>");
            }

            foreach ((string name, IReadOnlyList<(string Name, string Type)> members) in types.Records)
            {
                html.Append($"<tr data-search=\"{H(name.ToLowerInvariant())}\"><td><span class=\"kind record\">record</span></td><td><b>{H(name)}</b></td><td><code>");
                html.Append(H($"({string.Join(", ", members.Select(m => $"{ShortType(m.Type)} {m.Name}"))})")).Append("</code></td></tr>");
            }

            html.Append("</table>");
        }

        html.Append("</section>");
    }

    private static void Files(StringBuilder html, ReportInput input)
    {
        html.Append("<section><h2>Files</h2>");
        html.Append(input.Files.Count == 0
            ? "<p class=\"muted\">Nothing written: fix the errors above and run again.</p>"
            : $"<p>{string.Join(" ", input.Files.Select(f => $"<code>{H(f)}</code>"))}</p>");
        html.Append("</section>");
    }

    private static void Stat(StringBuilder html, int value, string label, string? cssClass = null) =>
        html.Append($"<div class=\"stat {cssClass}\"><b>{value}</b><span>{H(label)}</span></div>");

    private static string StatusClass(ModelNode node, HashSet<string> errorIds, HashSet<string> warningIds) =>
        errorIds.Contains(node.Info.Id) || (node.Absorbed is { } a && errorIds.Contains(a.Info.Id)) ? " has-error"
        : warningIds.Contains(node.Info.Id) ? " has-warning"
        : string.Empty;

    private static string Search(string path, ModelNode node, ReportInput input)
    {
        string className = input.Classes.TryGetValue((node.Provider, node.Shape.Kind), out SharedClass? c) ? c.Name : string.Empty;
        return $"{path} {node.DisplayName} {node.Info.Id} {node.Absorbed?.Info.Id} {node.Info.Kind} {className} {string.Join(' ', node.Labels)}".ToLowerInvariant();
    }

    // global::Serenity.Model.Types.HomeAssistant.Light -> Light; global::System.TimeSpan -> TimeSpan
    private static string ShortType(string type) => QualifiedName().Replace(type, "$1");

    private static string ThingAnchor(string id) => "t-" + Unsafe().Replace(id, "-");

    private static string LabelAnchor(string label) => "l-" + Unsafe().Replace(label.ToLowerInvariant(), "-");

    private static string ClassAnchor(SharedClass shared) => "c-" + Unsafe().Replace($"{shared.Provider}-{shared.Kind}", "-");

    private static string H(string text) => WebUtility.HtmlEncode(text);

    private static string Plural(int count) => count == 1 ? string.Empty : "s";

    [GeneratedRegex(@"global::(?:[A-Za-z_][A-Za-z0-9_]*\.)*([A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex QualifiedName();

    [GeneratedRegex("[^A-Za-z0-9]")]
    private static partial Regex Unsafe();

    private const string Css = """
        :root{--bg:#fafaf9;--fg:#1c1917;--muted:#78716c;--line:#e7e5e4;--card:#fff;--accent:#2563eb;--err:#dc2626;--errbg:#fef2f2;--warn:#d97706;--warnbg:#fffbeb;--ok:#16a34a;--code:#f5f5f4}
        @media (prefers-color-scheme:dark){:root{--bg:#0c0a09;--fg:#e7e5e4;--muted:#a8a29e;--line:#292524;--card:#1c1917;--accent:#60a5fa;--err:#f87171;--errbg:#2a1215;--warn:#fbbf24;--warnbg:#2a2012;--ok:#4ade80;--code:#292524}}
        *{box-sizing:border-box}body{margin:0;padding:24px 32px 64px;background:var(--bg);color:var(--fg);font:14px/1.5 system-ui,-apple-system,"Segoe UI",sans-serif}
        h1{font-size:22px;margin:0}h2{font-size:17px;margin:32px 0 12px;padding-bottom:6px;border-bottom:1px solid var(--line)}h3{font-size:14px;margin:20px 0 8px}
        code{font:12px/1.4 ui-monospace,"Cascadia Code",Consolas,monospace;background:var(--code);padding:1px 5px;border-radius:4px}
        a{color:var(--accent);text-decoration:none}a:hover{text-decoration:underline}
        .muted{color:var(--muted)}.title{display:flex;align-items:baseline;gap:12px;flex-wrap:wrap}
        .badge{font-size:12px;font-weight:600;padding:2px 10px;border-radius:999px}.badge.ok{background:var(--ok);color:#fff}.badge.error{background:var(--err);color:#fff}
        .stats{display:flex;gap:10px;margin:16px 0;flex-wrap:wrap}.stat{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:8px 14px;min-width:92px}
        .stat b{display:block;font-size:20px}.stat span{color:var(--muted);font-size:12px}.stat.error b{color:var(--err)}.stat.warning b{color:var(--warn)}
        table{border-collapse:collapse;width:100%;background:var(--card);border:1px solid var(--line);border-radius:8px;overflow:hidden}
        th,td{text-align:left;padding:6px 10px;border-bottom:1px solid var(--line);vertical-align:top}th{font-size:12px;color:var(--muted);font-weight:600}
        .providers{width:auto;margin-bottom:12px}
        .toolbar{display:flex;gap:8px;position:sticky;top:0;padding:10px 0;background:var(--bg);z-index:2}
        .toolbar input{flex:1;max-width:520px;padding:7px 10px;border:1px solid var(--line);border-radius:6px;background:var(--card);color:var(--fg);font:inherit}
        button{padding:6px 12px;border:1px solid var(--line);border-radius:6px;background:var(--card);color:var(--fg);font:inherit;cursor:pointer}
        .problems{list-style:none;padding:0;margin:0;display:grid;gap:6px}.problems li{display:flex;gap:8px;align-items:baseline;flex-wrap:wrap;padding:8px 12px;border-radius:6px;border-left:4px solid}
        .problems li.error{background:var(--errbg);border-color:var(--err)}.problems li.warning{background:var(--warnbg);border-color:var(--warn)}
        .tag{font-size:11px;font-weight:700;text-transform:uppercase;letter-spacing:.04em}.error .tag{color:var(--err)}.warning .tag{color:var(--warn)}
        .chip{font:12px ui-monospace,Consolas,monospace;padding:1px 7px;border-radius:999px;border:1px solid var(--line);background:var(--card)}.chip.error{border-color:var(--err);color:var(--err)}
        details>summary{cursor:pointer;list-style:none;display:flex;gap:8px;align-items:baseline;flex-wrap:wrap;padding:3px 6px;border-radius:5px}
        details>summary::-webkit-details-marker{display:none}details>summary::before{content:"▸";color:var(--muted);width:10px}details[open]>summary::before{content:"▾"}
        summary:hover,.leaf:hover{background:var(--code)}.children{margin-left:14px;padding-left:10px;border-left:1px solid var(--line)}
        .leaf{display:flex;gap:8px;align-items:baseline;flex-wrap:wrap;padding:3px 6px 3px 24px;border-radius:5px}
        .name{font-weight:600}.root>summary .name{font-size:15px}.class{font:12px ui-monospace,Consolas,monospace}.source{color:var(--muted);font-style:italic}.id{color:var(--muted)}
        .pill{font-size:11px;padding:0 7px;border-radius:999px;background:var(--code);color:var(--muted)}.pill.dim{opacity:.8}
        .has-error>summary,.leaf.has-error{background:var(--errbg);box-shadow:inset 3px 0 var(--err)}.has-warning>summary,.leaf.has-warning{background:var(--warnbg);box-shadow:inset 3px 0 var(--warn)}
        .card{background:var(--card);border:1px solid var(--line);border-radius:8px;margin:6px 0;padding:4px 6px}.card.has-error{border-color:var(--err)}
        .card>table{margin:6px 0;border:none}.members{margin-bottom:6px}.users{display:flex;gap:4px;flex-wrap:wrap;padding:6px}
        .kind{font-size:10px;font-weight:700;text-transform:uppercase;padding:1px 6px;border-radius:4px;color:#fff}
        .kind.property{background:#0891b2}.kind.command{background:#7c3aed}.kind.event{background:#db2777}.kind.relation{background:#65a30d}.kind.enum{background:#ea580c}.kind.record{background:#4f46e5}
        .label{font-size:11px;font-weight:600;padding:0 7px;border-radius:999px;background:#0d9488;color:#fff}
        .hidden{display:none!important}:target{outline:2px solid var(--accent);outline-offset:2px;border-radius:5px}
        """;

    private const string Script = """
        const search = document.getElementById('search');
        search.addEventListener('input', () => {
          const q = search.value.trim().toLowerCase();
          document.querySelectorAll('[data-search]').forEach(el => {
            const own = el.dataset.search.includes(q);
            const inner = el.querySelector && [...el.querySelectorAll('[data-search]')].some(c => c.dataset.search.includes(q));
            el.classList.toggle('hidden', q !== '' && !own && !inner);
            if (q !== '' && (own || inner) && el.tagName === 'DETAILS') el.open = true;
          });
        });
        document.querySelectorAll('[data-toggle]').forEach(b => b.addEventListener('click', () =>
          document.querySelectorAll('details').forEach(d => d.open = b.dataset.toggle === 'open')));
        document.querySelectorAll('a[href^="#"]').forEach(a => a.addEventListener('click', () => {
          let el = document.querySelector(a.getAttribute('href'));
          for (; el; el = el.parentElement) if (el.tagName === 'DETAILS') el.open = true;
        }));
        """;
}
