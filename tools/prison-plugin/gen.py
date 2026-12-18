# Builds BrickCityPrison.cs: hand-written backend (src/*.cs, class body fragments) + the 56 menus from the MENUEshop export.
# usage: python3 gen.py <project.json> <export.json> <out.cs>
import json, re, sys, glob, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import patches

proj, exp, out = sys.argv[1], sys.argv[2], sys.argv[3]
P = json.load(open(proj))
E = json.load(open(exp))

def cs(s):  # C# verbatim string body
    return s.replace('"', '""')

def rewrite(cmd):
    m = re.match(r'^chat\.say "/(.*)"$', cmd)
    if m: return 'bcp.c ' + m.group(1)
    if cmd.startswith('bcp.ui say '): return 'bcp.c ' + cmd[len('bcp.ui say '):]
    return cmd

defs = []
for d in E['defs']:
    els = json.loads(d['json'])
    for el in els:
        for c in el['components']:
            if 'command' in c: c['command'] = rewrite(c['command'])
    els = patches.apply(d['id'], els)
    defs.append('            Def("%s", "%s", @"%s");' % (d['id'], d['layer'], cs(json.dumps(els, separators=(',', ':')))))

# names: "menu|Name" -> ids sorted top-to-bottom, left-to-right (editor x/y are absolute)
named = {}
for m in P['menus']:
    groups = {}
    for e in m['els']:
        n = (e.get('name') or '').strip()
        if not n: continue
        groups.setdefault(n, []).append(e)
    for n, lst in groups.items():
        lst.sort(key=lambda e: (round(e['y']), round(e['x'])))
        named[m['id'] + '|' + n] = [e['id'] for e in lst]
named_lines = ['            {"%s", "%s"},' % (k.replace('\\', '\\\\').replace('"', '\\"'), ','.join(v)) for k, v in sorted(named.items())]

lang_lines = ['                ["%s"] = %s,' % (k, json.dumps(v, ensure_ascii=False)) for k, v in sorted(E['lang'].items())]
images = ', '.join(json.dumps(i) for i in E['images'])

src = []
for f in sorted(glob.glob(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'src', '*.cs'))):
    src.append('        // ======================================================================== ' + os.path.basename(f) + '\n' + open(f).read())

tpl = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'template.cs')).read()
res = (tpl.replace('//@@SRC@@', '\n'.join(src))
          .replace('//@@DEFS@@', '\n'.join(defs))
          .replace('//@@NAMED@@', '\n'.join(named_lines))
          .replace('//@@LANG@@', '\n'.join(lang_lines))
          .replace('//@@IMAGES@@', images))
open(out, 'w', newline='\n').write(res)
print('wrote', out, len(res), 'bytes,', len(defs), 'menus,', len(named), 'names,', len(E['lang']), 'texts')
