"""inventory_view.py - turn `ghidra.ps1 inventory` output into something a person or agent can see.

    python inventory_view.py build [dir]          -> <dir>/tree.txt and <dir>/explorer.html
    python inventory_view.py find <term> [--regex] [--in strings,named,imports,functions,sections]
                                                  -> instant search over the inventory (no Ghidra)

The tree has five roots: the PE sections (with how many functions each holds), the PE data
directories, the engine's own class tree rebuilt from its `namespace::Class::Method` log strings,
the `data/...` file paths the exe references (as folders), and the imports grouped by DLL.
"""

from __future__ import annotations

import csv
import html
import json
import os
import re
import sys
from collections import Counter

def _default_dir():
    """The inventory directory: per game, so 117 never reads the 1800 inventory.

    ANNO_INVENTORY_DIR wins; otherwise ANNO_GAME (set by ghidra.ps1 --game) selects
    `inventory` for Anno 1800 and `inventory-117` for Anno 117.
    """
    explicit = os.environ.get("ANNO_INVENTORY_DIR")
    if explicit:
        return explicit
    root = os.environ.get("ANNO_PROJECT_ROOT") or os.path.join(
        os.environ.get("TEMP", "."), "opencode", "annore")
    game = (os.environ.get("ANNO_GAME") or "1800").strip().lower()
    return os.path.join(root, "inventory-117" if game in ("117", "anno117", "anno 117") else "inventory")


DEFAULT_DIR = _default_dir()
# The page names the executable the inventory was built from. ANNO_PROGRAM is set by ghidra.ps1
# (--program / --game), so the same viewer serves either game without a typed-in name.
PROGRAM = os.path.basename(os.environ.get("ANNO_PROGRAM") or "Anno1800.exe")
NS_RX = re.compile(r"^[A-Za-z_]\w*(::[\w~<>]+)+$")


def _rows(d, name):
    path = os.path.join(d, name)
    if not os.path.exists(path):
        return []
    with open(path, encoding="utf-8", newline="") as fh:
        return list(csv.DictReader(fh, delimiter="\t", quoting=csv.QUOTE_NONE))


def _insert(tree, parts, leaf):
    node = tree
    for p in parts[:-1]:
        node = node.setdefault(p, {})
    node.setdefault(parts[-1], {}).setdefault("\0", []).append(leaf)


def _count(node):
    if not isinstance(node, dict):
        return 1
    return sum(len(v) if k == "\0" else _count(v) for k, v in node.items())


def build_model(d):
    sections = _rows(d, "sections.tsv")
    datadirs = _rows(d, "datadirs.tsv")
    imports = _rows(d, "imports.tsv")
    strings = _rows(d, "strings.tsv")
    funcs = _rows(d, "functions.tsv")
    named = _rows(d, "named.tsv")

    per_section = Counter(f["section"] for f in funcs)
    stubs = Counter(f["section"] for f in funcs if f["stub"] == "1")
    sec_tree = {}
    for s in sections:
        label = f"{s['name']}  {s['start']}..{s['end']}  {int(s['size']):,} B  {s['perm']}"
        n = per_section.get(s["name"], 0)
        sec_tree[label] = {"\0": [f"{n:,} function(s), {stubs.get(s['name'], 0):,} stub(s)" if n else "no functions"]}

    dd_tree = {f"{r['index']} {r['name']}": {"\0": [f"{r['va_start']}..{r['va_end']}  {int(r['size']):,} B"]}
               for r in datadirs}

    ns_tree = {}
    path_tree = {}
    for s in strings:
        t = s["text"]
        if NS_RX.match(t):
            _insert(ns_tree, t.split("::"), s["address"])
        elif t.startswith("data/") and "/" in t and len(t) < 200:
            _insert(path_tree, t.split("/"), s["address"])

    imp_tree = {}
    for r in imports:
        imp_tree.setdefault(r["library"], {}).setdefault(r["function"], {"\0": [r["iat_slots"]]})

    named_tree = {}
    for r in named:
        parts = r["name"].split("::") if "::" in r["name"] else [r["section"], r["name"]]
        _insert(named_tree, parts, r["entry"])

    return {
        "Sections": sec_tree,
        "PE data directories": dd_tree,
        "Engine class tree (log strings)": ns_tree,
        "Named functions": named_tree,
        "Data paths referenced": path_tree,
        "Imports by DLL": imp_tree,
    }, strings, named, imports, funcs


def write_tree(model, path):
    lines = []

    def walk(node, depth):
        for k in sorted(node, key=lambda x: (x == "\0", x.lower())):
            v = node[k]
            if k == "\0":
                for leaf in v[:6]:
                    lines.append("  " * depth + "@ " + leaf)
                if len(v) > 6:
                    lines.append("  " * depth + f"@ ... +{len(v) - 6} more")
                continue
            lines.append("  " * depth + f"{k}  ({_count(v)})")
            walk(v, depth + 1)

    for root, node in model.items():
        lines.append(f"{root}  ({_count(node)})")
        walk(node, 1)
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("\n".join(lines) + "\n")
    return len(lines)


def write_html(model, strings, named, imports, path):
    data = {
        "tree": model,
        "strings": [[s["address"], s["section"], s["text"]] for s in strings],
        "named": [[r["entry"], r["name"]] for r in named],
        "imports": [[r["library"], r["function"], r["iat_slots"]] for r in imports],
    }
    page = """<!doctype html><html><head><meta charset="utf-8"><title>__PROGRAM__ explorer</title>
<meta name="viewport" content="width=device-width,initial-scale=1">
<style>
:root{--bg:#fbfaf7;--fg:#22211e;--mut:#6b675f;--line:#e2ddd3;--acc:#9a4d1c;--hit:#fff1c2}
@media (prefers-color-scheme:dark){:root{--bg:#1c1b19;--fg:#ece8e0;--mut:#a39d92;--line:#36332e;--acc:#e3955c;--hit:#4a3c13}}
body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.45 system-ui,sans-serif}
header{position:sticky;top:0;background:var(--bg);border-bottom:1px solid var(--line);padding:12px 16px;z-index:2}
h1{font-size:16px;margin:0 0 8px}
#q{width:100%;box-sizing:border-box;padding:9px 11px;font:inherit;border:1px solid var(--line);border-radius:8px;background:transparent;color:inherit}
.row{display:flex;gap:12px;flex-wrap:wrap;margin-top:8px;color:var(--mut);font-size:12px}
main{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);gap:0}
@media (max-width:900px){main{grid-template-columns:1fr}}
section{padding:12px 16px;border-right:1px solid var(--line);overflow:auto;max-height:calc(100vh - 110px)}
h2{font-size:13px;text-transform:uppercase;letter-spacing:.04em;color:var(--mut);margin:4px 0 8px}
details{margin-left:14px}summary{cursor:pointer}summary .n{color:var(--mut);font-size:12px}
.leaf{margin-left:28px;color:var(--mut);font-family:ui-monospace,monospace;font-size:12px}
table{border-collapse:collapse;width:100%;font-size:12.5px}td{padding:3px 6px;border-bottom:1px solid var(--line);vertical-align:top}
td.a{font-family:ui-monospace,monospace;color:var(--acc);white-space:nowrap;cursor:copy}td.k{color:var(--mut);white-space:nowrap}
mark{background:var(--hit);color:inherit}
</style></head><body>
<header><h1>__PROGRAM__ explorer</h1>
<input id="q" placeholder="Search strings, class names, functions, imports, sections ... (regex: /pattern/)">
<div class="row"><span id="stat"></span><span>Click an address to copy it. Then: ghidra.ps1 refs / recover / callargs / stores.</span></div></header>
<main><section><h2>Tree</h2><div id="tree"></div></section><section><h2>Matches</h2><div id="res"></div></section></main>
<script>
const D=__DATA__;
const esc=s=>s.replace(/[&<>]/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;'}[c]));
function cnt(n){if(Array.isArray(n))return n.length;let t=0;for(const k in n)t+=k==='\\u0000'?n[k].length:cnt(n[k]);return t}
function render(node,el,depth){const keys=Object.keys(node).sort((a,b)=>(a==='\\u0000')-(b==='\\u0000')||a.toLowerCase().localeCompare(b.toLowerCase()));
 for(const k of keys){const v=node[k];if(k==='\\u0000'){for(const leaf of v.slice(0,50)){const d=document.createElement('div');d.className='leaf';d.textContent='@ '+leaf;el.appendChild(d)}continue}
  const det=document.createElement('details');const sum=document.createElement('summary');sum.innerHTML=esc(k)+' <span class="n">('+cnt(v)+')</span>';det.appendChild(sum);
  det.addEventListener('toggle',()=>{if(det.open&&!det.dataset.done){det.dataset.done=1;render(v,det,depth+1)}},{once:false});el.appendChild(det)}}
render(D.tree,document.getElementById('tree'),0);
const all=[];for(const s of D.strings)all.push(['string',s[0],s[2],s[1]]);for(const n of D.named)all.push(['function',n[0],n[1],'']);for(const i of D.imports)all.push(['import',i[2].split(',')[0],i[0]+'!'+i[1],'']);
document.getElementById('stat').textContent=D.strings.length.toLocaleString()+' strings, '+D.named.length+' named functions, '+D.imports.length+' imports';
let t;document.getElementById('q').addEventListener('input',e=>{clearTimeout(t);t=setTimeout(()=>search(e.target.value.trim()),150)});
function search(q){const res=document.getElementById('res');if(q.length<2){res.innerHTML='';return}
 let rx;try{rx=q.startsWith('/')&&q.endsWith('/')&&q.length>2?new RegExp(q.slice(1,-1),'i'):new RegExp(q.replace(/[.*+?^${}()|[\\]\\\\]/g,'\\\\$&'),'i')}catch{res.textContent='bad regex';return}
 const hits=[];for(const r of all){if(rx.test(r[2])||rx.test(r[1])){hits.push(r);if(hits.length>=800)break}}
 res.innerHTML='<div class="row">'+(hits.length>=800?'800+ matches (refine)':hits.length+' match(es)')+'</div><table>'+hits.map(r=>'<tr><td class="a">'+r[1]+'</td><td class="k">'+r[0]+(r[3]?' '+r[3]:'')+'</td><td>'+esc(r[2]).replace(new RegExp(rx.source,'gi'),m=>'<mark>'+m+'</mark>')+'</td></tr>').join('')+'</table>';
 res.querySelectorAll('td.a').forEach(td=>td.onclick=()=>navigator.clipboard&&navigator.clipboard.writeText(td.textContent))}
</script></body></html>"""
    page = page.replace("__DATA__", json.dumps(data, separators=(",", ":")).replace("</", "<\\/"))
    page = page.replace("__PROGRAM__", html.escape(PROGRAM))
    with open(path, "w", encoding="utf-8", newline="\n") as fh:
        fh.write(page)
    return os.path.getsize(path)


def cmd_build(argv):
    d = argv[0] if argv else DEFAULT_DIR
    model, strings, named, imports, funcs = build_model(d)
    n = write_tree(model, os.path.join(d, "tree.txt"))
    size = write_html(model, strings, named, imports, os.path.join(d, "explorer.html"))
    print(f"tree.txt: {n:,} lines; explorer.html: {size / 1e6:.1f} MB  in {d}")
    for root, node in model.items():
        print(f"  {root}: {_count(node):,}")
    return 0


def cmd_find(argv):
    regex = "--regex" in argv
    which = "strings,named,imports,functions,sections"
    pos = []
    i = 0
    while i < len(argv):
        if argv[i] == "--in":
            which = argv[i + 1]
            i += 2
            continue
        if argv[i] != "--regex":
            pos.append(argv[i])
        i += 1
    if not pos:
        print("usage: find <term> [--regex] [--in strings,named,imports,functions,sections]")
        return 2
    rx = re.compile(pos[0] if regex else re.escape(pos[0]), re.I)
    d = DEFAULT_DIR
    total = 0
    for name in which.split(","):
        path = os.path.join(d, f"{name}.tsv")
        if not os.path.exists(path):
            continue
        with open(path, encoding="utf-8") as fh:
            header = fh.readline()
            hits = [ln.rstrip("\n") for ln in fh if rx.search(ln)]
        if hits:
            print(f"== {name} ({len(hits)} match(es); columns: {header.strip()})")
            for ln in hits[:200]:
                print("  " + ln)
            if len(hits) > 200:
                print(f"  ... {len(hits) - 200} more (narrow the term or use --in)")
            total += len(hits)
    if total == 0:
        print("no match in the inventory; regenerate it with `ghidra.ps1 inventory` if the project changed")
    return 0


if __name__ == "__main__":
    a = sys.argv[1:]
    if not a or a[0] not in ("build", "find"):
        print(__doc__)
        sys.exit(2)
    sys.exit(cmd_build(a[1:]) if a[0] == "build" else cmd_find(a[1:]))
