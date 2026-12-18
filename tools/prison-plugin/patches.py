# Changes made on top of the MENUEshop export when the plugin is built (gen.py), so a fresh export keeps them.
# hub_admin (/bca): one calm Rust-like palette, depth (shadow + highlight + lower shade), module cards in a
# scroll view, a 9th card for Piano Man, no ADMIN tag or subtitle, numbers that never get clipped.
import copy, json

ACCENT, GOOD, RED = '0.808 0.376 0.208', '0.553 0.651 0.322', '0.69 0.235 0.18'
TEXT, DIM = '0.906 0.878 0.82 1', '0.62 0.596 0.553 1'
LOUD = {'1 0.478 0.102', '0.961 0.773 0.094', '0.839 0.251 0.204', '0.471 0.549 0.608', '0.345 0.667 0.314'}
P = 'bcp.hub_admin.'

def comp(e, t): return next((c for c in e['components'] if c['type'] == t), None)
def rt(e): return comp(e, 'RectTransform')
def xy(s): return [float(v) for v in s.split()]
def fmt(*v): return ' '.join(('%.2f' % x).rstrip('0').rstrip('.') for x in v)

def recolor(name, col):
    rgb, a = col.rsplit(' ', 1)
    if rgb not in LOUD: return col
    if any(k in name for k in ('status', 'loaded_dot')): return GOOD + ' ' + a
    return ACCENT + ' ' + a

def el(name, parent, comps): return {'name': P + name, 'parent': P + parent, 'components': comps}
def img(color, omin, omax, amin='0 1', amax='0 1'):
    return [{'type': 'UnityEngine.UI.Image', 'color': color}, {'type': 'RectTransform', 'anchormin': amin, 'anchormax': amax, 'offsetmin': omin, 'offsetmax': omax}]

def hub_admin(els):
    by = {e['name']: e for e in els}
    out = []
    for e in els:
        n = e['name'][len(P):]
        if n.startswith(('tag_d8s1g1', 'tag_text_6skb0f', 'subtitle_t3em0p')): continue
        for c in e['components']:
            if 'color' in c and c['type'] != 'RectTransform': c['color'] = recolor(n, c['color'])
            if c['type'] == 'UnityEngine.UI.Text':
                c['verticalOverflow'] = 'Overflow'
                if c['color'] == '0.925 0.914 0.886 1': c['color'] = TEXT
                elif c['color'] == '0.627 0.62 0.588 1': c['color'] = DIM
            if c['type'] == 'UnityEngine.UI.Button':
                if n.startswith('restart'): c['normalColor'], c['highlightedColor'], c['pressedColor'], c['selectedColor'] = RED + ' 1', '0.78 0.29 0.22 1', '0.78 0.29 0.22 1', RED + ' 1'
                elif n.startswith('broadcast'): c['normalColor'], c['highlightedColor'], c['pressedColor'], c['selectedColor'] = ACCENT + ' 1', '0.88 0.44 0.26 1', '0.88 0.44 0.26 1', ACCENT + ' 1'
                elif c.get('normalColor') == '0.188 0.192 0.2 1': c['normalColor'], c['highlightedColor'], c['pressedColor'], c['selectedColor'] = '0.22 0.208 0.188 1', '0.3 0.282 0.255 1', '0.3 0.282 0.255 1', '0.22 0.208 0.188 1'
        if n.startswith('window_'): comp(e, 'UnityEngine.UI.Image')['color'] = '0.094 0.09 0.082 0.97'
        if n.startswith('header_'): comp(e, 'UnityEngine.UI.Image')['color'] = '0.063 0.059 0.055 1'
        if n.startswith('hazard_stripe'): comp(e, 'UnityEngine.UI.RawImage')['color'] = '1 1 1 0.22'
        if e['parent'] == P + 'frame' and n.startswith(('stat_', 'module_', 'card_')):
            for c in e['components']:
                if c['type'] in ('UnityEngine.UI.RawImage', 'UnityEngine.UI.Image'): c['color'] = '0.149 0.141 0.129 0.96'
                if c['type'] == 'UnityEngine.UI.Outline': c['color'], c['distance'] = '0 0 0 0.55', '1.5 -1.5'
        out.append(e)
        if e['parent'] == P + 'frame' and n.startswith(('stat_', 'module_', 'card_')):   # depth: lower shade + top highlight, under the card's own parts
            out.append(el(n + '.shade', n, img('0 0 0 0.16', '0 0', '0 0', '0 0', '1 0.45')))
            out.append(el(n + '.hi', n, img('1 1 1 0.06', '0 -1', '0 0', '0 1', '1 1')))

    # module cards into a scroll view, plus the Piano Man card
    mods = [e for e in out if e['parent'] == P + 'frame' and e['name'][len(P):].startswith('module_')]
    x0, top = 16.0, -152.0
    out.insert(out.index(mods[0]), el('cards', 'frame', [
        {'type': 'UnityEngine.UI.Image', 'color': '0 0 0 0.01'},   # catches the mouse wheel between cards too
        {'type': 'UnityEngine.UI.ScrollView', 'vertical': True, 'horizontal': False, 'movementType': 'Clamped', 'inertia': True, 'decelerationRate': 0.2, 'scrollSensitivity': 45,
         'contentTransform': {'anchormin': '0 1', 'anchormax': '1 1', 'offsetmin': '0 -613.33', 'offsetmax': '0 0'},
         'verticalScrollbar': {'size': 5, 'autoHide': False, 'handleColor': ACCENT + ' 0.9', 'highlightColor': '0.88 0.44 0.26 1', 'pressedColor': '0.88 0.44 0.26 1', 'trackColor': '0 0 0 0.35'}},
        {'type': 'RectTransform', 'anchormin': '0 1', 'anchormax': '0 1', 'offsetmin': fmt(x0, -557.33), 'offsetmax': fmt(741, top)}]))
    for m in mods:
        r = rt(m); a, b = xy(r['offsetmin']), xy(r['offsetmax'])
        r['offsetmin'], r['offsetmax'] = fmt(a[0] - x0, a[1] - top), fmt(b[0] - x0, b[1] - top)
        m['parent'] = P + 'cards'
    src = next(m for m in mods if 'module_npcs' in m['name'])
    names = {src['name']}; sub = []
    for e in out:   # the card and everything under it (children come after their parent)
        if e is src or e['parent'] in names: names.add(e['name']); sub.append(e)
    ids = {}
    def rename(nm):
        base = nm[len(P):]; head, dot, rest = base.partition('.')
        stem, _, old = head.rpartition('_')
        if old not in ids: ids[old] = 'pm%04d' % len(ids)
        return P + (stem + '_' + ids[old] if stem else ids[old]) + dot + rest
    clone = []
    for e in sub:
        c = copy.deepcopy(e); c['name'] = rename(e['name'])
        if e is not src: c['parent'] = rename(e['parent'])
        clone.append(c)
    r = rt(clone[0]); r['offsetmin'], r['offsetmax'] = fmt(0, -613.33), fmt(171.33, -416)
    text = {'title': 'PIANO MAN', 'sub': 'Roll call pianist', 'text': None}
    rows = iter(['SONGS', 'ZONES', 'NEXT'])
    for c in clone:
        stem = c['name'][len(P):].split('.')[0].rpartition('_')[0]
        t = comp(c, 'UnityEngine.UI.Text')
        if t and c['name'].endswith('.txt'): t['text'] = 'OPEN'
        elif t and stem in ('title', 'sub'): t['text'] = text[stem]
        elif t and stem == 'text': t['text'] = next(rows)
        elif t and stem not in ('status',): t['text'] = ''   # values: filled by FillHubAdmin
        b = comp(c, 'UnityEngine.UI.Button')
        if b: b['command'] = 'bcp.c pianoman'
    out.extend(clone)
    return out, ids

def apply(menu_id, els):
    if menu_id == 'hub_admin': return hub_admin(els)[0]
    return els
