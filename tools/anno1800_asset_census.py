"""Anno 1800: census of every asset and template in the user's extracted source XML, joined with the viewer source.

Usage: python -I tools/anno1800_asset_census.py <source_xml_dir> <templates_dir> <repo_src_dir> <out_dir>

Reads every <Asset> of assets.xml (streamed) and every template file, and writes:
  sections.tsv   - each <Values> property section: assets using it, templates declaring it, whether the viewer
                   source names it (a string-literal lead, not proof of consumption)
  fields.tsv     - each leaf field path under a section: assets, distinct values (first 5), viewer names it
  files.tsv      - each asset value that is a data/ path: GUID, template, field path, path
  assets.tsv     - GUID, template, name, sections
The XML is a cross-reference index only; the viewer reads <game>/maindata.
"""
import os
import re
import sys
import xml.etree.ElementTree as ET
from collections import defaultdict


def main():
    source_dir, templates_dir, src_dir, out_dir = sys.argv[1:5]
    os.makedirs(out_dir, exist_ok=True)

    # Viewer source literals (identifiers and strings), for the "viewer names it" lead.
    names = set()
    for root, _, files in os.walk(src_dir):
        if os.sep + 'bin' in root or os.sep + 'obj' in root:
            continue
        for f in files:
            if f.endswith('.cs'):
                with open(os.path.join(root, f), encoding='utf-8', errors='replace') as h:
                    names.update(re.findall(r'[A-Za-z_][A-Za-z0-9_]{2,}', h.read()))

    section_assets = defaultdict(int)
    section_templates = defaultdict(set)
    field_assets = defaultdict(int)
    field_values = defaultdict(set)
    assets_rows = []
    files_rows = []
    assets = 0

    def walk(node, path, guid, template, seen):
        children = list(node)
        if not children:
            text = (node.text or '').strip()
            if path not in seen:
                seen.add(path)
                field_assets[path] += 1
            if len(field_values[path]) < 5 and text:
                field_values[path].add(text[:60])
            if re.match(r'(?i)^data[/\\]', text):
                files_rows.append((guid, template, path, text.replace('\\', '/')))
            return
        for child in children:
            walk(child, path + '/' + child.tag, guid, template, seen)

    path = os.path.join(source_dir, 'assets.xml')
    for event, elem in ET.iterparse(path, events=('end',)):
        if elem.tag != 'Asset':
            continue
        values = elem.find('Values')
        if values is None:
            elem.clear()
            continue
        template = (elem.findtext('Template') or '').strip()
        guid = (values.findtext('Standard/GUID') or '').strip()
        name = (values.findtext('Standard/Name') or '').strip()
        sections = [child.tag for child in values]
        for s in sections:
            section_assets[s] += 1
        seen = set()
        for child in values:
            walk(child, child.tag, guid, template, seen)
        assets_rows.append((guid, template, name, ' '.join(sections)))
        assets += 1
        elem.clear()

    templates = 0
    for f in sorted(os.listdir(templates_dir)):
        if not f.endswith('.xml'):
            continue
        try:
            root = ET.parse(os.path.join(templates_dir, f)).getroot()
        except ET.ParseError as e:
            print(f'PARSE ERROR {f}: {e}')
            continue
        templates += 1
        tname = (root.findtext('Name') or f[:-4]).strip()
        props = root.find('Properties')
        if props is not None:
            for child in props:
                section_templates[child.tag].add(tname)

    def named(path):
        return 'yes' if path.split('/')[-1] in names else 'no'

    all_sections = set(section_assets) | set(section_templates)
    with open(os.path.join(out_dir, 'sections.tsv'), 'w', encoding='utf-8') as h:
        h.write('section\tassets\ttemplates\tviewerNames\ttemplateList\n')
        for s in sorted(all_sections, key=lambda s: -section_assets.get(s, 0)):
            ts = sorted(section_templates.get(s, ()))
            h.write(f"{s}\t{section_assets.get(s, 0)}\t{len(ts)}\t{named(s)}\t{' '.join(ts[:40])}\n")
    with open(os.path.join(out_dir, 'fields.tsv'), 'w', encoding='utf-8') as h:
        h.write('field\tassets\tviewerNames\tvalues\n')
        for p in sorted(field_assets, key=lambda p: (p.split('/')[0], -field_assets[p])):
            h.write(f"{p}\t{field_assets[p]}\t{named(p)}\t{' | '.join(sorted(field_values[p]))}\n")
    with open(os.path.join(out_dir, 'files.tsv'), 'w', encoding='utf-8') as h:
        h.write('guid\ttemplate\tfield\tpath\n')
        for row in files_rows:
            h.write('\t'.join(row) + '\n')
    with open(os.path.join(out_dir, 'assets.tsv'), 'w', encoding='utf-8') as h:
        h.write('guid\ttemplate\tname\tsections\n')
        for row in assets_rows:
            h.write('\t'.join(row) + '\n')
    print(f'assets {assets}, templates {templates}, sections {len(all_sections)}, fields {len(field_assets)}, file references {len(files_rows)}')
    print(f'out {out_dir}')


if __name__ == '__main__':
    main()
