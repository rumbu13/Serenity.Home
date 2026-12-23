using System.Text.Json;
using Serenity.Description;

namespace Serenity.Discover;

/// <summary>
/// A self-contained HTML page to browse the model: Things, the tree, capabilities, types and problems, with filters.
/// The data is embedded, so the file opens from disk without a server.
/// </summary>
internal static class ModelBrowserPage
{
    public static string Render(IReadOnlyList<ProviderModel> models, IReadOnlyList<ModelProblem> problems, DateTimeOffset generatedAt)
    {
        var data = new
        {
            generatedAt,
            models,
            catalog = Capabilities.All,
            catalogTypes = Capabilities.Types,
            quantities = Quantities.All.Select(q => new { q.Name, q.Unit, Converts = q.Alternatives.Keys.Order(StringComparer.Ordinal) }),
            problems,
        };

        // "</" would end the script element early.
        string json = JsonSerializer.Serialize(data, ModelJson.Options).Replace("</", "<\\/", StringComparison.Ordinal);
        return Template.Replace("/*DATA*/null", json, StringComparison.Ordinal);
    }

    private const string Template = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Serenity model</title>
<style>
:root { --bg:#f6f7f9; --panel:#fff; --text:#1d2330; --muted:#6b7385; --line:#e3e6ec; --accent:#3b6ef5; --accent-soft:#e8eefe;
        --ok:#1f9d55; --warn:#b7791f; --warn-soft:#fdf3e1; --err:#c53030; --err-soft:#fde8e8; --chip:#eef0f4; }
@media (prefers-color-scheme: dark) {
  :root { --bg:#14171d; --panel:#1c2028; --text:#e4e7ee; --muted:#8d95a7; --line:#2b313c; --accent:#7096ff; --accent-soft:#25304a;
          --warn-soft:#3a2f1a; --err-soft:#3d2222; --chip:#262b35; }
}
* { box-sizing:border-box; }
body { margin:0; font:14px/1.45 system-ui, -apple-system, "Segoe UI", sans-serif; background:var(--bg); color:var(--text); }
header { position:sticky; top:0; z-index:5; display:flex; gap:16px; align-items:center; padding:10px 18px; background:var(--panel); border-bottom:1px solid var(--line); flex-wrap:wrap; }
header h1 { font-size:16px; margin:0; font-weight:650; }
header .meta { color:var(--muted); font-size:12px; }
nav { display:flex; gap:4px; }
nav button { border:0; background:none; color:var(--muted); padding:6px 12px; border-radius:8px; cursor:pointer; font:inherit; font-weight:550; }
nav button.on { background:var(--accent-soft); color:var(--accent); }
nav .count { font-size:11px; margin-left:4px; opacity:.8; }
#search { margin-left:auto; min-width:260px; padding:7px 10px; border:1px solid var(--line); border-radius:8px; background:var(--bg); color:var(--text); font:inherit; }
main { display:grid; grid-template-columns:230px minmax(0,1fr) minmax(0,440px); gap:14px; padding:14px 18px; align-items:start; }
main.wide { grid-template-columns:230px minmax(0,1fr); }
aside, section, #detail { background:var(--panel); border:1px solid var(--line); border-radius:12px; }
aside { padding:12px; position:sticky; top:62px; max-height:calc(100vh - 76px); overflow:auto; }
aside h3 { font-size:11px; text-transform:uppercase; letter-spacing:.06em; color:var(--muted); margin:14px 0 6px; }
aside h3:first-child { margin-top:0; }
aside label { display:flex; gap:6px; align-items:center; padding:2px 0; cursor:pointer; }
aside label .n { margin-left:auto; color:var(--muted); font-size:12px; }
aside select { width:100%; padding:5px; border:1px solid var(--line); border-radius:6px; background:var(--bg); color:var(--text); font:inherit; }
aside .reset { margin-top:12px; width:100%; padding:6px; border:1px solid var(--line); border-radius:6px; background:none; color:var(--muted); cursor:pointer; font:inherit; }
section { padding:6px 0; min-height:200px; overflow:hidden; }
.summary { padding:6px 14px 10px; color:var(--muted); font-size:12px; border-bottom:1px solid var(--line); }
table { width:100%; border-collapse:collapse; }
th { text-align:left; font-size:11px; text-transform:uppercase; letter-spacing:.05em; color:var(--muted); font-weight:600; padding:6px 10px; border-bottom:1px solid var(--line); }
td { padding:6px 10px; border-bottom:1px solid var(--line); vertical-align:top; }
tr.row { cursor:pointer; }
tr.row:hover td { background:var(--bg); }
tr.sel td { background:var(--accent-soft) !important; }
.name { font-weight:600; }
.sub { color:var(--muted); font-size:12px; }
.mono { font-family:ui-monospace, "Cascadia Code", Consolas, monospace; font-size:12.5px; }
.chip { display:inline-block; padding:1px 7px; margin:1px 2px 1px 0; border-radius:999px; background:var(--chip); font-size:12px; white-space:nowrap; }
.chip.cap { background:var(--accent-soft); color:var(--accent); cursor:pointer; }
.chip.warn { background:var(--warn-soft); color:var(--warn); }
.chip.err { background:var(--err-soft); color:var(--err); }
.chip.w { background:none; border:1px solid var(--line); color:var(--muted); font-size:11px; }
a, .link { color:var(--accent); cursor:pointer; text-decoration:none; }
a:hover, .link:hover { text-decoration:underline; }
#detail { padding:14px 16px; position:sticky; top:62px; max-height:calc(100vh - 76px); overflow:auto; }
#detail h2 { margin:0; font-size:18px; }
#detail h4 { margin:16px 0 6px; font-size:11px; text-transform:uppercase; letter-spacing:.06em; color:var(--muted); }
#detail table td, #detail table th { padding:4px 6px; }
.empty { color:var(--muted); padding:30px; text-align:center; }
.tree { padding:8px 14px; }
.tree details { margin-left:16px; }
.tree > details { margin-left:0; }
.tree summary { cursor:pointer; padding:2px 0; list-style:none; }
.tree summary::before { content:"▸"; display:inline-block; width:14px; color:var(--muted); }
.tree details[open] > summary::before { content:"▾"; }
.tree .leaf { margin-left:30px; padding:2px 0; }
.tree .node { cursor:pointer; }
.tree .node:hover .name { color:var(--accent); }
.tree .dim { opacity:.45; }
.cards { display:grid; grid-template-columns:repeat(auto-fill, minmax(330px,1fr)); gap:12px; padding:12px; align-items:start; }
#detail td:nth-child(2) { white-space:nowrap; }
.card { border:1px solid var(--line); border-radius:10px; padding:12px; }
.card h3 { margin:0 0 2px; font-size:15px; }
.card table td { padding:3px 6px; border:0; }
.bar { height:6px; border-radius:3px; background:var(--accent); opacity:.6; }
mark { background:#ffe58a; color:inherit; border-radius:2px; }
@media (max-width:1100px) { main, main.wide { grid-template-columns:1fr; } aside, #detail { position:static; max-height:none; } }
</style>
</head>
<body>
<header>
  <h1>Serenity model</h1>
  <span class="meta" id="meta"></span>
  <nav id="tabs"></nav>
  <input id="search" type="search" placeholder="Search names, ids, kinds, members…  ( / )" autocomplete="off">
</header>
<main id="main">
  <aside id="filters"></aside>
  <section id="content"></section>
  <div id="detail"></div>
</main>
<script>
const DATA = /*DATA*/null;

// ---------- data ----------
const things = [];
const byId = new Map();
for (const m of DATA.models) {
  for (const t of m.things) {
    t.provider = m.provider;
    t.capabilities ??= []; t.relations ??= []; t.properties ??= []; t.commands ??= []; t.events ??= [];
    t.role ??= 'normal';
    things.push(t); byId.set(t.id, t);
  }
}
const catalog = new Map(DATA.catalog.map(c => [c.name, c]));
const types = new Map();
for (const t of DATA.catalogTypes) types.set(t.enum ?? t.record, { def: t, owner: 'catalog' });
for (const m of DATA.models) for (const t of (m.types ?? [])) types.set(m.provider + ':' + (t.enum ?? t.record), { def: t, owner: m.provider });
const problemsById = new Map();
for (const p of DATA.problems) { if (p.thingId) (problemsById.get(p.thingId) ?? problemsById.set(p.thingId, []).get(p.thingId)).push(p); }
const children = new Map();
for (const t of things) for (const r of t.relations) (children.get(r.target) ?? children.set(r.target, []).get(r.target)).push({ type: r.type, from: t });

// The tree parent: partOf, else locatedIn, else hostedBy; a Thing's own locatedIn wins when its partOf target is elsewhere.
function parentOf(t) {
  const rel = type => t.relations.find(r => r.type === type)?.target;
  const part = rel('partOf'), loc = rel('locatedIn'), host = rel('hostedBy');
  if (part && loc && byId.has(part)) {
    const partLoc = byId.get(part).relations.find(r => r.type === 'locatedIn')?.target;
    if (partLoc !== loc) return loc;
  }
  return [part, loc, host].find(id => id && byId.has(id));
}

// ---------- state ----------
const state = { view: 'things', q: '', providers: new Set(DATA.models.map(m => m.provider)), kind: '', capability: '', arg: '',
                role: '', hidden: true, problemsOnly: false, selected: null, focusType: null };

// ---------- helpers ----------
const $ = id => document.getElementById(id);
const esc = s => String(s ?? '').replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
function hl(text) {
  const s = esc(text);
  if (!state.q) return s;
  const i = String(text ?? '').toLowerCase().indexOf(state.q.toLowerCase());
  if (i < 0) return s;
  const raw = String(text);
  return esc(raw.slice(0, i)) + '<mark>' + esc(raw.slice(i, i + state.q.length)) + '</mark>' + esc(raw.slice(i + state.q.length));
}
function typeText(t, provider) {
  if (!t) return '';
  if (t.nullable) return typeText(t.nullable, provider) + '?';
  if (t.list) return 'list&lt;' + typeText(t.list, provider) + '&gt;';
  if (t.map) return 'map&lt;' + typeText(t.map.key, provider) + ', ' + typeText(t.map.value, provider) + '&gt;';
  if (t.ref) {
    const key = types.has(provider + ':' + t.ref) ? provider + ':' + t.ref : t.ref;
    return types.has(key) ? `<span class="link" data-type="${esc(key)}">${esc(t.ref)}</span>` : esc(t.ref);
  }
  let s = esc(t.primitive);
  if (t.unit) s += ' <span class="sub">' + esc(t.unit) + '</span>';
  if (t.min !== undefined || t.max !== undefined) s += ' <span class="sub">[' + (t.min ?? '') + '…' + (t.max ?? '') + ']</span>';
  return s;
}
const capArg = c => c.quantity ?? c.purpose;
const capChip = c => `<span class="chip cap" data-cap="${esc(c.name)}">${esc(c.name)}${capArg(c) ? ' · ' + esc(capArg(c)) : ''}</span>`;
const thingLink = id => byId.has(id) ? `<span class="link" data-thing="${esc(id)}">${esc(byId.get(id).name)}</span>` : `<span class="mono sub">${esc(id)}</span>`;
function problemChips(t) {
  const ps = problemsById.get(t.id) ?? [];
  const e = ps.filter(p => p.severity === 'error').length, w = ps.length - e;
  return (e ? `<span class="chip err">${e} error${e > 1 ? 's' : ''}</span>` : '') + (w ? `<span class="chip warn">${w} warning${w > 1 ? 's' : ''}</span>` : '');
}

function matchesSearch(t) {
  if (!state.q) return true;
  const q = state.q.toLowerCase();
  return [t.id, t.name, t.displayName, t.kind, ...t.capabilities.map(c => c.name + ' ' + (capArg(c) ?? '')),
          ...t.properties.map(p => p.name), ...t.commands.map(c => c.name), ...t.events.map(e => e.name)]
    .some(s => String(s ?? '').toLowerCase().includes(q));
}
function matches(t, except) {
  if (!state.providers.has(t.provider)) return false;
  if (except !== 'kind' && state.kind && t.kind !== state.kind) return false;
  if (except !== 'capability' && state.capability === '-') { if (t.capabilities.length) return false; }
  else if (except !== 'capability' && state.capability) {
    const c = t.capabilities.find(c => c.name === state.capability);
    if (!c || (state.arg && capArg(c) !== state.arg)) return false;
  }
  if (except !== 'role' && state.role && t.role !== state.role) return false;
  if (!state.hidden && t.hidden) return false;
  if (state.problemsOnly && !problemsById.has(t.id)) return false;
  return matchesSearch(t);
}
const filtered = () => things.filter(t => matches(t));
const countBy = (list, key) => list.reduce((m, x) => { for (const k of [].concat(key(x))) m.set(k, (m.get(k) ?? 0) + 1); return m; }, new Map());

// ---------- render ----------
function render() {
  renderTabs(); renderFilters();
  const wide = state.view !== 'things' && state.view !== 'tree';
  $('main').classList.toggle('wide', wide);
  $('detail').style.display = wide ? 'none' : '';
  ({ things: renderThings, tree: renderTree, capabilities: renderCapabilities, types: renderTypes, problems: renderProblems })[state.view]();
  if (!wide) renderDetail();
}

function renderTabs() {
  const tabs = [['things', 'Things', things.length], ['tree', 'Tree'], ['capabilities', 'Capabilities', DATA.catalog.length],
                ['types', 'Types', types.size], ['problems', 'Problems', DATA.problems.length]];
  $('tabs').innerHTML = tabs.map(([v, label, n]) => `<button data-view="${v}" class="${state.view === v ? 'on' : ''}">${label}${n !== undefined ? `<span class="count">${n}</span>` : ''}</button>`).join('');
}

function renderFilters() {
  const base = things.filter(t => state.providers.has(t.provider));
  const option = (value, label, n, selected) => `<option value="${esc(value)}" ${selected ? 'selected' : ''}>${esc(label)}${n !== undefined ? ' (' + n + ')' : ''}</option>`;
  const kinds = [...countBy(things.filter(t => matches(t, 'kind')), t => t.kind)].sort((a, b) => a[0].localeCompare(b[0]));
  const caps = countBy(things.filter(t => matches(t, 'capability')), t => t.capabilities.map(c => c.name));
  const cap = catalog.get(state.capability);
  const args = cap?.argument ? [...countBy(things.filter(t => matches(t, 'capability') && t.capabilities.some(c => c.name === state.capability)),
                                          t => capArg(t.capabilities.find(c => c.name === state.capability)))] : [];
  let html = '<h3>Providers</h3>' + DATA.models.map(m =>
    `<label><input type="checkbox" data-provider="${esc(m.provider)}" ${state.providers.has(m.provider) ? 'checked' : ''}> ${esc(m.provider)}<span class="n">${m.things.length}</span></label>`).join('');
  html += '<h3>Kind</h3><select id="f-kind">' + option('', 'All kinds') + kinds.map(([k, n]) => option(k, k, n, k === state.kind)).join('') + '</select>';
  html += '<h3>Capability</h3><select id="f-cap">' + option('', 'Any') + option('-', 'None', base.filter(t => !t.capabilities.length).length, state.capability === '-')
        + DATA.catalog.filter(c => caps.has(c.name)).map(c => option(c.name, c.name, caps.get(c.name), c.name === state.capability)).join('') + '</select>';
  if (args.length) html += `<h3>${esc(cap.argument.name)}</h3><select id="f-arg">` + option('', 'Any') + args.map(([a, n]) => option(a, a, n, a === state.arg)).join('') + '</select>';
  html += '<h3>Role</h3><select id="f-role">' + ['', 'normal', 'diagnostic', 'config'].map(r => option(r, r || 'Any', undefined, r === state.role)).join('') + '</select>';
  html += '<h3>Show</h3>'
        + `<label><input type="checkbox" id="f-hidden" ${state.hidden ? 'checked' : ''}> Hidden Things</label>`
        + `<label><input type="checkbox" id="f-problems" ${state.problemsOnly ? 'checked' : ''}> Only with problems<span class="n">${problemsById.size}</span></label>`;
  html += '<button class="reset" id="f-reset">Reset filters</button>';
  $('filters').innerHTML = html;
}

function renderThings() {
  const list = filtered().sort((a, b) => a.provider.localeCompare(b.provider) || a.kind.localeCompare(b.kind) || a.name.localeCompare(b.name));
  if (!list.length) { $('content').innerHTML = '<div class="empty">No Things match.</div>'; return; }
  const rows = list.map(t => {
    const parent = parentOf(t);
    return `<tr class="row ${state.selected === t.id ? 'sel' : ''}" data-thing="${esc(t.id)}">
      <td><div class="name">${hl(t.name)} ${t.hidden ? '<span class="chip w">hidden</span>' : ''}${t.role !== 'normal' ? `<span class="chip w">${t.role}</span>` : ''}</div>
          <div class="sub">${t.displayName !== t.name ? hl(t.displayName) + ' · ' : ''}<span class="mono">${hl(t.id)}</span></div></td>
      <td><span class="mono">${hl(t.kind)}</span><div class="sub">${esc(t.provider)}</div></td>
      <td>${t.capabilities.map(capChip).join('') || '<span class="sub">—</span>'} ${problemChips(t)}</td>
      <td class="sub">${parent ? esc(byId.get(parent).name) : ''}</td></tr>`;
  }).join('');
  $('content').innerHTML = `<div class="summary">${list.length} of ${things.length} Things</div>
    <table><thead><tr><th>Thing</th><th>Kind</th><th>Capabilities</th><th>In</th></tr></thead><tbody>${rows}</tbody></table>`;
}

function renderTree() {
  const visible = new Set(filtered().filter(t => t.kind !== 'label').map(t => t.id));
  const shown = new Set(visible);
  for (const id of visible) { let p = parentOf(byId.get(id)); while (p && !shown.has(p)) { shown.add(p); p = parentOf(byId.get(p)); } }
  const kids = new Map();
  for (const id of shown) { const p = parentOf(byId.get(id)); (kids.get(p ?? '') ?? kids.set(p ?? '', []).get(p ?? '')).push(byId.get(id)); }
  const sort = list => list.sort((a, b) => (kids.has(b.id) - kids.has(a.id)) || a.name.localeCompare(b.name));
  const open = state.q || state.kind || state.capability || state.problemsOnly;
  const node = t => {
    const label = `<span class="node ${visible.has(t.id) ? '' : 'dim'}" data-thing="${esc(t.id)}"><span class="name">${hl(t.name)}</span> <span class="sub mono">${esc(t.kind)}</span> ${t.capabilities.map(capChip).join('')} ${problemChips(t)}</span>`;
    const c = kids.get(t.id);
    return c ? `<details ${open || t.kind === 'floor' || t.kind === 'cluster' || t.kind === 'site' ? 'open' : ''}><summary>${label}</summary>${sort(c).map(node).join('')}</details>` : `<div class="leaf">${label}</div>`;
  };
  const roots = sort(kids.get('') ?? []);
  if (!roots.length) { $('content').innerHTML = '<div class="empty">No Things match.</div>'; return; }
  const groups = [...countBy(roots, t => t.provider).keys()].map(p =>
    `<details open><summary><b>${esc(p)}</b></summary>${roots.filter(t => t.provider === p).map(node).join('')}</details>`).join('');
  $('content').innerHTML = `<div class="summary">${visible.size} Things match; parents shown faded. Placement: partOf, else locatedIn, else hostedBy.</div><div class="tree">${groups}</div>`;
}

function memberTable(rows, head) {
  return rows.length ? `<table><thead><tr>${head.map(h => `<th>${h}</th>`).join('')}</tr></thead><tbody>${rows.join('')}</tbody></table>` : '';
}

function renderCapabilities() {
  const all = things.filter(t => state.providers.has(t.provider));
  const max = Math.max(1, ...DATA.catalog.map(c => all.filter(t => t.capabilities.some(x => x.name === c.name)).length));
  $('content').innerHTML = '<div class="cards">' + DATA.catalog.filter(c => !state.q || (c.name + ' ' + c.description).toLowerCase().includes(state.q.toLowerCase())).map(c => {
    const users = all.filter(t => t.capabilities.some(x => x.name === c.name));
    const members = [
      ...(c.properties ?? []).map(p => `<tr><td class="mono">${p.name === c.mainProperty ? '<b>' + esc(p.name) + '</b>' : esc(p.name)}</td><td>${typeText(p.type)}</td><td>${p.writable ? '<span class="chip w">writable</span>' : ''}</td></tr>`),
      ...(c.commands ?? []).map(m => `<tr><td class="mono">${esc(m.name)}()</td><td>${(m.parameters ?? []).map(p => esc(p.name) + ': ' + typeText(p.type)).join(', ')}${m.returns ? ' → ' + typeText(m.returns) : ''}</td><td><span class="chip w">command</span></td></tr>`),
      ...(c.events ?? []).map(e => `<tr><td class="mono">${esc(e.name)}</td><td>${typeText(e.payload)}</td><td><span class="chip w">event</span></td></tr>`),
      ...(c.writeOptions ?? []).map(o => `<tr><td class="mono sub">${esc(o.name)}</td><td>${typeText(o.type)}</td><td><span class="chip w">write option</span></td></tr>`),
    ];
    const args = c.argument ? [...countBy(users, t => capArg(t.capabilities.find(x => x.name === c.name)))] : [];
    return `<div class="card"><h3>${esc(c.name)}</h3><div class="sub">${esc(c.description)}</div>
      <div style="margin:8px 0"><div class="bar" style="width:${Math.max(2, users.length / max * 100)}%"></div>
      <span class="link" data-cap="${esc(c.name)}">${users.length} Thing${users.length === 1 ? '' : 's'}</span></div>
      <table>${members.join('')}</table>
      ${c.argument ? argumentChips(c, args) : ''}</div>`;
  }).join('') + '</div>';
}

// Long value lists (Measurement's quantities) show the values in use and how many others exist.
function argumentChips(c, args) {
  const used = c.argument.values.filter(v => args.some(a => a[0] === v));
  const shown = c.argument.values.length > 12 ? used : c.argument.values;
  const others = c.argument.values.length - shown.length;
  return `<div class="sub" style="margin-top:8px">${esc(c.argument.name)}: ${shown.map(v => {
    const n = args.find(a => a[0] === v)?.[1];
    return n ? `<span class="chip cap" data-cap="${esc(c.name)}" data-arg="${esc(v)}">${esc(v)} ${n}</span>` : `<span class="chip">${esc(v)}</span>`;
  }).join('')}${others ? ` <span title="${esc(c.argument.values.filter(v => !shown.includes(v)).join(', '))}">+ ${others} more</span>` : ''}</div>`;
}

function typeUsers(key) {
  const [owner, name] = key.includes(':') ? key.split(':') : [null, key];
  const uses = t => JSON.stringify(t).includes(`"ref":"${name}"`);
  return things.filter(t => (owner ? t.provider === owner : true) && uses(t));
}

function renderTypes() {
  const list = [...types.entries()].filter(([k]) => !state.q || k.toLowerCase().includes(state.q.toLowerCase()));
  $('content').innerHTML = '<div class="cards">' + list.map(([key, { def, owner }]) => {
    const users = typeUsers(key);
    const body = def.enum
      ? def.values.map(v => `<span class="chip">${esc(v)}</span>`).join('')
      : '<table>' + def.members.map(m => `<tr><td class="mono">${esc(m.name)}</td><td>${typeText(m.type, owner)}</td></tr>`).join('') + '</table>';
    return `<div class="card" id="type-${esc(key)}" ${state.focusType === key ? 'style="border-color:var(--accent)"' : ''}>
      <h3>${esc(def.enum ?? def.record)} <span class="chip w">${def.enum ? 'enum' : 'record'}</span> <span class="chip w">${esc(owner)}</span></h3>
      <div class="sub" style="margin-bottom:6px">used by ${users.length} Thing${users.length === 1 ? '' : 's'}</div>${body}</div>`;
  }).join('') + '</div>';
  if (state.focusType) document.getElementById('type-' + state.focusType)?.scrollIntoView({ block: 'center' });
}

function renderProblems() {
  const list = DATA.problems.filter(p => state.providers.has(p.provider) && (!state.q || JSON.stringify(p).toLowerCase().includes(state.q.toLowerCase())));
  $('content').innerHTML = list.length
    ? `<table><thead><tr><th></th><th>Provider</th><th>Thing</th><th>Problem</th></tr></thead><tbody>${list.map(p =>
        `<tr><td><span class="chip ${p.severity === 'error' ? 'err' : 'warn'}">${p.severity}</span></td><td>${esc(p.provider)}</td><td>${p.thingId ? thingLink(p.thingId) : ''}</td><td>${esc(p.message)}</td></tr>`).join('')}</tbody></table>`
    : '<div class="empty">No problems. Every Thing conforms to the catalog.</div>';
}

function renderDetail() {
  const t = byId.get(state.selected);
  if (!t) { $('detail').innerHTML = '<div class="empty">Select a Thing to see its description.</div>'; return; }
  const p = t.provider;
  const rels = t.relations.map(r => `<tr><td class="sub">${r.type}</td><td>${thingLink(r.target)}</td></tr>`);
  const inbound = (children.get(t.id) ?? []).sort((a, b) => a.type.localeCompare(b.type) || a.from.name.localeCompare(b.from.name))
    .map(c => `<tr><td class="sub">← ${c.type}</td><td>${thingLink(c.from.id)} <span class="sub mono">${esc(c.from.kind)}</span></td></tr>`);
  const props = t.properties.map(x => `<tr><td class="mono">${esc(x.name)}</td><td>${typeText(x.type, p)}</td><td>${x.writable ? '<span class="chip w">writable</span>' : ''}${x.capability ? `<span class="chip cap" data-cap="${esc(x.capability)}">${esc(x.capability)}</span>` : ''}</td></tr>`);
  const cmds = t.commands.map(c => `<tr><td class="mono">${esc(c.name)}</td><td>${(c.parameters ?? []).map(x => esc(x.name) + ': ' + typeText(x.type, p)).join(', ')}${c.returns ? ' → ' + typeText(c.returns, p) : ''}</td><td>${c.capability ? `<span class="chip cap" data-cap="${esc(c.capability)}">${esc(c.capability)}</span>` : ''}</td></tr>`);
  const evts = t.events.map(e => `<tr><td class="mono">${esc(e.name)}</td><td>${typeText(e.payload, p)}</td><td>${e.capability ? `<span class="chip cap" data-cap="${esc(e.capability)}">${esc(e.capability)}</span>` : ''}</td></tr>`);
  const probs = (problemsById.get(t.id) ?? []).map(x => `<div style="margin:3px 0"><span class="chip ${x.severity === 'error' ? 'err' : 'warn'}">${x.severity}</span> ${esc(x.message)}</div>`).join('');
  const main = t.capabilities.map(c => catalog.get(c.name)?.mainProperty).find(Boolean);
  $('detail').innerHTML = `<h2>${esc(t.name)}</h2>
    <div class="sub">${esc(t.displayName)}</div>
    <div class="mono sub" style="margin:4px 0 8px">${esc(t.id)}</div>
    <span class="chip">${esc(t.kind)}</span><span class="chip">${esc(p)}</span>${t.role !== 'normal' ? `<span class="chip">${t.role}</span>` : ''}${t.hidden ? '<span class="chip">hidden</span>' : ''}
    ${t.description ? `<p>${esc(t.description)}</p>` : ''}
    ${probs ? '<h4>Problems</h4>' + probs : ''}
    <h4>Capabilities</h4>${t.capabilities.map(capChip).join('') || '<span class="sub">none</span>'}
    ${main ? `<div class="sub" style="margin-top:4px">Main value: <span class="mono">${esc(main)}</span></div>` : ''}
    ${rels.length || inbound.length ? '<h4>Relations</h4>' + memberTable([...rels, ...inbound], ['', '']) : ''}
    ${props.length ? '<h4>Properties</h4>' + memberTable(props, ['Name', 'Type', '']) : ''}
    ${cmds.length ? '<h4>Commands</h4>' + memberTable(cmds, ['Name', 'Parameters', '']) : ''}
    ${evts.length ? '<h4>Events</h4>' + memberTable(evts, ['Name', 'Payload', '']) : ''}`;
}

// ---------- events ----------
function select(id) {
  state.selected = id;
  history.replaceState(null, '', '#' + encodeURIComponent(id));
  if (state.view !== 'things' && state.view !== 'tree') state.view = 'things';
  render();
}
document.addEventListener('click', e => {
  const el = e.target.closest('[data-view],[data-thing],[data-cap],[data-type],[data-provider],#f-reset');
  if (!el) return;
  if (el.dataset.view) { state.view = el.dataset.view; state.focusType = null; render(); window.scrollTo(0, 0); }
  else if (el.dataset.cap) { e.stopPropagation(); state.capability = el.dataset.cap; state.arg = el.dataset.arg ?? ''; state.view = 'things'; render(); window.scrollTo(0, 0); }
  else if (el.dataset.type) { e.stopPropagation(); state.view = 'types'; state.focusType = el.dataset.type; render(); }
  else if (el.dataset.thing) { e.preventDefault(); select(el.dataset.thing); }
  else if (el.id === 'f-reset') { Object.assign(state, { q: '', kind: '', capability: '', arg: '', role: '', hidden: true, problemsOnly: false, providers: new Set(DATA.models.map(m => m.provider)) }); $('search').value = ''; render(); }
});
document.addEventListener('change', e => {
  const el = e.target;
  if (el.dataset.provider) { el.checked ? state.providers.add(el.dataset.provider) : state.providers.delete(el.dataset.provider); }
  else if (el.id === 'f-kind') state.kind = el.value;
  else if (el.id === 'f-cap') { state.capability = el.value; state.arg = ''; }
  else if (el.id === 'f-arg') state.arg = el.value;
  else if (el.id === 'f-role') state.role = el.value;
  else if (el.id === 'f-hidden') state.hidden = el.checked;
  else if (el.id === 'f-problems') state.problemsOnly = el.checked;
  else return;
  render();
});
$('search').addEventListener('input', e => { state.q = e.target.value.trim(); render(); });
document.addEventListener('keydown', e => { if (e.key === '/' && document.activeElement !== $('search')) { e.preventDefault(); $('search').focus(); } });

$('meta').textContent = `${things.length} Things · ${DATA.models.length} providers · ${new Date(DATA.generatedAt).toLocaleString()}`;
if (location.hash) state.selected = decodeURIComponent(location.hash.slice(1));
render();
</script>
</body>
</html>
""";
}
