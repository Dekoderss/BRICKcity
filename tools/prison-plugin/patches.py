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

# HUD menus: the /bca palette (warm dark panels, burnt orange, brass, olive, muted red), black drop shadows instead of
# white glow outlines, a thin top highlight for depth, Rust's own condensed font for numbers, calmer hazard tape.
HUDS = {'aps_prompt', 'aps_evict_warning', 'build_hud', 'hud_main', 'npc_guard_stop', 'npc_wanted', 'npc_tracker', 'prof_levelup',
        'prop_prompt', 'prop_progress', 'quest_hud', 'zone_banner', 'crime_alert', 'zone_airlock'}
PANEL, CARD, GOLD = '0.094 0.09 0.082', '0.149 0.141 0.129', '0.851 0.706 0.38'
HUD_MAP = {'1 0.478 0.102': ACCENT, '0.961 0.773 0.094': GOLD, '0.839 0.251 0.204': '0.749 0.278 0.212', '0.91 0.345 0.298': '0.8 0.345 0.27',
           '0.345 0.667 0.314': GOOD, '0.471 0.549 0.608': '0.5 0.565 0.592', '0.925 0.914 0.886': TEXT[:-2], '0.627 0.62 0.588': DIM[:-2],
           '0.431 0.424 0.4': '0.45 0.427 0.39', '0.431 0.416 0.384': '0.33 0.31 0.282', '0.91 0.894 0.855': '0.86 0.835 0.78',
           '0.047 0.047 0.051': PANEL, '0.055 0.055 0.059': PANEL, '0.165 0.169 0.173': CARD, '0.078 0.047 0.016': '0.1 0.055 0.035',
           '0.071 0.039 0.039': '0.12 0.055 0.045', '0.098 0.098 0.102': CARD, '0.118 0.118 0.125': CARD}

def hud(menu_id, els):
    root = els[0]['name']; out = []
    for e in els:
        for c in e['components']:
            t = c['type']
            if 'color' in c and t != 'RectTransform':
                rgb, a = c['color'].rsplit(' ', 1)
                if t == 'UnityEngine.UI.Outline':
                    c['color'], c['distance'] = '0 0 0 0.6', '1.33 -1.33'
                    continue
                rgb = HUD_MAP.get(rgb, rgb)
                if rgb == PANEL and float(a) > 0.6: a = '0.93'
                if 'tape-' in c.get('png', ''): a = '%.2f' % (float(a) * 0.4)
                c['color'] = rgb + ' ' + a
            if t == 'UnityEngine.UI.Text' and c.get('font') in ('lcd.ttf', 'droidsansmono.ttf'): c['font'] = 'robotocondensed-bold.ttf'
        raw = next((c for c in e['components'] if c['type'] == 'UnityEngine.UI.RawImage' and c.get('png')), None)
        if raw and any(c['type'] == 'UnityEngine.UI.Outline' for c in e['components']):
            # Outline drew a hard square edge at the rounded corners: a soft copy of the same shape underneath instead
            e['components'] = [c for c in e['components'] if c['type'] != 'UnityEngine.UI.Outline']
            r = rt(e); a, b = xy(r['offsetmin']), xy(r['offsetmax'])
            out.append({'name': e['name'] + '_sh', 'parent': e['parent'], 'components': [{'type': 'UnityEngine.UI.RawImage', 'color': '0 0 0 0.55', 'png': raw['png']},
                        {'type': 'RectTransform', 'anchormin': r['anchormin'], 'anchormax': r['anchormax'], 'offsetmin': fmt(a[0] + 1.33, a[1] - 2), 'offsetmax': fmt(b[0] + 1.33, b[1] - 2)}]})
        out.append(e)
        img = next((c for c in e['components'] if c['type'] in ('UnityEngine.UI.RawImage', 'UnityEngine.UI.Image')), None)
        if e['parent'] == root and img and img['color'].startswith(PANEL):   # depth: a hairline of light along the top edge
            out.append({'name': e['name'] + '.hi', 'parent': e['name'], 'components': [{'type': 'UnityEngine.UI.Image', 'color': '1 1 1 0.07'},
                        {'type': 'RectTransform', 'anchormin': '0 1', 'anchormax': '1 1', 'offsetmin': '6 -1', 'offsetmax': '-6 0'}]})
    for e in out:   # accent bars sat on the rounded edge and looked detached: inset them like the main HUD's
        n = e['name'][len(root) + 1:]
        if menu_id == 'quest_hud' and n.startswith('accent_'): r = rt(e); r['offsetmin'], r['offsetmax'] = '4 -106.67', '6.67 -12'
        if menu_id == 'aps_prompt' and n.startswith('prompt_box_') is False and n.startswith('accent_'): r = rt(e); r['offsetmin'], r['offsetmax'] = '4 -59.33', '6.67 -10'
    if menu_id == 'quest_hud':   # the level row repeats the main HUD: drop it, shorten the card
        drop = ('line_', 'level_', 'rep_track', 'rep_fill', 'rep_label', 'rep_value')
        out = [e for e in out if not e['name'][len(root) + 1:].startswith(drop)]
        for e in out:
            if e['name'].startswith(root + '.tracker_') and e['parent'] == root:
                r = rt(e); r['offsetmin'] = '1.33 -120.67' if e['name'].endswith('_sh') else '0 -118.67'
    return out

def aps_rent(els):
    # the rent window body is drawn in code (FillApsRent in 20_aps.cs): taped note, rounded BCA-style buttons, day picker.
    # Kept from the export: window, header with badge + title, and the room summary card.
    P2 = els[0]['name'] + '.'; out = []
    keep = ('outside', 'frame', 'window_', 'concrete_', 'header_', 'title_badge_', 'icon_key_round_49j4', 'title_', 'summary_', 'thumb_', 'kind_', 'specs_', 'price_per_day_', 'per_day_')
    for e in els:
        n = e['name'][len(P2):]
        if e is els[0] or n.startswith(keep) and not n.startswith('title_badge_x'): out.append(e)
    for e in out:
        if e['name'].startswith(P2 + 'title_') and comp(e, 'UnityEngine.UI.Text'): rt(e)['offsetmin'], rt(e)['offsetmax'] = '58.67 -39', '440 -11'   # no subtitle; 19 pt needs > 22 px
        for c in e['components']:
            if 'color' not in c or c['type'] == 'RectTransform': continue
            if c['type'] == 'UnityEngine.UI.Outline': c['color'] = '0 0 0 0.6'; continue
            rgb, a = c['color'].rsplit(' ', 1); c['color'] = HUD_MAP.get(rgb, rgb) + ' ' + a
    return out

def prof_skills(els):
    # the Skills tab body is drawn in code (FillSkills in 55_prof.cs): keep the window, header and tabs, drop the rest
    P2 = els[0]['name'] + '.'; gone = set(); out = []
    for e in els:
        if e['parent'] in gone or (e['parent'] == P2 + 'frame' and e['name'][len(P2):].startswith(('tree_', 'points_box_'))):
            gone.add(e['name']); continue
        out.append(e)
    return out

def aps_admin(els):
    # the door list, its tabs and pager are drawn in code (FillApsAdmin in 21_apsadmin.cs): scroll list, one FILTER button,
    # SELECT / DELETE / RELOAD / ACTIONS. Five stat cards make room for a sixth (rent since wipe), calm /bca colours.
    P2 = els[0]['name'] + '.'; gone = set(); out = []
    drop = ('tab_', 'table_header_', 'row_', 'table_footer_', 'prev_page_', 'next_page_', 'subtitle_',
            'hazard_stripe_', 'tag_', 'close_')   # header clutter; the close X is now the code-drawn BACK TO BCA button
    for e in els:
        n = e['name'][len(P2):]
        head_text = e['parent'] == P2 + 'frame' and n.startswith('text_') and rt(e)['offsetmin'].endswith('-188')
        if e['parent'] in gone or n.startswith(drop) or head_text:
            gone.add(e['name']); continue
        out.append(e)
    stats = [e for e in out if e['parent'] == P2 + 'frame' and e['name'][len(P2):].startswith('stat_')]
    for i, e in enumerate(stats):
        r = rt(e); x = 16 + i * 163; r['offsetmin'], r['offsetmax'] = fmt(x, -100), fmt(x + 153, -58)   # shorter, closer to the title
        for c in out:
            if c['parent'] != e['name']: continue
            cn, cr = c['name'][len(P2):], rt(c); x0, x1 = xy(cr['offsetmin'])[0], xy(cr['offsetmax'])[0]
            y0, y1 = (-17, -5) if cn.startswith('text_') else (-39, -15) if cn.startswith('value_') else (-37, -5) if cn.startswith('badge_') else (-29, -13)
            if comp(c, 'UnityEngine.UI.Text'): x1 = 145
            cr['offsetmin'], cr['offsetmax'] = fmt(x0, y0), fmt(x1, y1)
    for e in out:
        if e['name'] == P2 + 'title_v2xzy2': rt(e)['offsetmin'], rt(e)['offsetmax'] = '58.67 -39', '866.67 -11'   # no subtitle: centre the title (19 pt needs > 22 px or Rust hides it)
        for c in e['components']:
            if 'color' not in c or c['type'] == 'RectTransform': continue
            if c['type'] == 'UnityEngine.UI.Outline': c['color'] = '0 0 0 0.6'; continue
            rgb, a = c['color'].rsplit(' ', 1); c['color'] = HUD_MAP.get(rgb, rgb) + ' ' + a
            for k in ('normalColor', 'highlightedColor', 'pressedColor', 'selectedColor'):
                if k in c: rgb, a = c[k].rsplit(' ', 1); c[k] = HUD_MAP.get(rgb, rgb) + ' ' + a
    # right card 1 sits under the EDIT / LAYOUT / RULES / CITY tabs
    for e in out:
        if e['name'] == P2 + 'card_jxaadd': rt(e)['offsetmin'], rt(e)['offsetmax'] = '736 -393.33', '984 -140'
    # map door card: one-line help, then three rows of 26 px (NEW is short, code-drawn PICK / ALL / DONE etc. fill the rest)
    spots = {'doors_help_': ((10.67, -46), (237.33, -22)), 'add_door_': ((10.67, -76), (70, -50)), 'reload_files_': ((10.67, -108), (80, -82)), 'npc_homes_': ((84, -108), (150, -82))}
    for e in out:
        n = e['name'][len(P2):]
        for k, ((a, b), (c, d)) in spots.items():
            if n.startswith(k) and e['parent'] == P2 + 'card_7p8yld': rt(e)['offsetmin'], rt(e)['offsetmax'] = fmt(a, b), fmt(c, d)
        if e['parent'] == P2 + 'card_7p8yld' or not n.startswith(tuple(spots)): continue
        if comp(e, 'UnityEngine.UI.RawImage'): rt(e)['offsetmin'], rt(e)['offsetmax'] = '6 -20', '20 -6'   # button icons, centred in 26 px
    # rounded buttons: two rounded-square caps + a plain middle under a see-through button (like AaBtn in 21_apsadmin.cs)
    ACC, BG, TXT = '0.808 0.376 0.208 1', '0.18 0.169 0.157 1', '0.925 0.914 0.886 1'
    res = []
    for e in out:
        n = e['name'][len(P2):]
        if e['parent'] != P2 + 'frame' and n.startswith(('create_apartment_', 'add_door_', 'reload_files_', 'npc_homes_')) and e['name'].count('.') == 2 and comp(e, 'UnityEngine.UI.Button'):
            col = ACC if n.startswith('create_') else BG
            (x0, y0), (x1, y1) = xy(rt(e)['offsetmin']), xy(rt(e)['offsetmax']); h = y1 - y0
            def piece(k, a, b, png):
                c = {'type': 'UnityEngine.UI.RawImage', 'color': col}
                if png: c['png'] = '__PNG_shape-5a5z5eit7lv4.png__'
                res.append({'name': e['name'] + '_r' + k, 'parent': e['parent'], 'components': [c, {'type': 'RectTransform', 'anchormin': '0 1', 'anchormax': '0 1', 'offsetmin': fmt(a, y0), 'offsetmax': fmt(b, y1)}]})
            piece('l', x0, x0 + h, True); piece('r', x1 - h, x1, True); piece('m', x0 + h / 2, x1 - h / 2, False)
            b = comp(e, 'UnityEngine.UI.Button'); b['color'] = b['normalColor'] = b['selectedColor'] = '0 0 0 0'; b['highlightedColor'] = b['pressedColor'] = '1 1 1 0.06'   # see-through: the caps show
        if n.startswith('add_door_') and e['name'].count('.') == 3:   # ADD DOOR goes neutral: light text and icon
            for c in e['components']:
                if 'color' in c and c['type'] != 'RectTransform': c['color'] = TXT
        res.append(e)
    return res

CAP = '__PNG_shape-5a5z5eit7lv4.png__'   # 96 px rounded square (radius 16): two caps + a plain middle make any rounded button
ROUND = ('aps_mine', 'aps_keys', 'aps_upgrade', 'aps_leave', 'aps_browse', 'aps_details', 'build_editor', 'build_confirm', 'build_done', 'build_upgrade', 'build_admin')
def build_editor_layout(els, P2):
    # bigger window (1160 x 640): the pieces, grid, floor tabs, LVL panel and status line are drawn by the plugin (FillBuildEditor);
    # the export keeps the header, the cost box and the bottom buttons, moved to the right column
    drop = ('palette_', 'tiers_', 'canvas_', 'status_strip_', 'tab_floor_', 'tab_roof_')
    gone = set(); out = []
    for e in els:
        n = e['name'][len(P2):]
        if e['parent'] in gone or n.startswith(drop): gone.add(e['name']); continue
        out.append(e)
    W, H = 1160, 640
    for e in out:
        n = e['name'][len(P2):]; r = rt(e)
        if not r: continue
        if e['name'] == P2 + 'frame': r['offsetmin'], r['offsetmax'] = fmt(-W / 2, -H / 2), fmt(W / 2, H / 2); continue
        (x0, y0), (x1, y1) = xy(r['offsetmin']), xy(r['offsetmax'])
        if n.startswith(('concrete_', 'header_')) and x1 >= 999: r['offsetmax'] = fmt(W, y1); r['offsetmin'] = fmt(x0, -H if n.startswith('concrete_') else y0)
        elif n.startswith('close_'): r['offsetmin'], r['offsetmax'] = fmt(x0 + 160, y0), fmt(x1 + 160, y1)
        elif n.startswith(('cost_summary_', 'rotate_', 'undo_', 'clear_', 'review_and_build_')) and e['parent'] == P2 + 'frame':
            r['offsetmin'], r['offsetmax'] = fmt(x0 + 160, y0 - 67), fmt(x1 + 160, y1 - 67)
    return out

def bca_round(menu_id, els):
    # BCA look for the APS / build windows: calm palette, no hazard stripes or header chips, readable titles, rounded buttons.
    # The caps are named <menu>.rcapX_<id>: the same 6-letter id as their button, so View.Color / Hidden / Move reach them too.
    P2 = els[0]['name'] + '.'; gone = set(); out = []
    drop = ['hazard_stripe_', 'tag_']
    if menu_id == 'aps_mine': drop += ['subtitle_', 'photo_strip_', 'photo_caption_']
    for e in els:
        n = e['name'][len(P2):]
        if e['parent'] in gone or n.startswith(tuple(drop)): gone.add(e['name']); continue
        out.append(e)
    has_sub = any(e['name'][len(P2):].startswith('subtitle_') for e in out)
    if menu_id == 'build_editor': out = build_editor_layout(out, P2)
    if menu_id == 'aps_mine':   # tighter: 4 px between the six tiles and between the pay buttons, tiles a shade lighter than the window
        tiles = sorted([e for e in out if e['name'][len(P2):].startswith('tile_') and e['parent'] == P2 + 'frame'], key=lambda e: (-xy(rt(e)['offsetmin'])[1], xy(rt(e)['offsetmin'])[0]))
        h = (352 - 66.67 - 8) / 3
        for i, e in enumerate(tiles):
            c, r = i % 2, i // 2; y0 = 66.67 + r * (h + 4); x0, x1 = (400, 590) if c == 0 else (594, 784)
            rt(e)['offsetmin'], rt(e)['offsetmax'] = fmt(x0, -(y0 + h)), fmt(x1, -y0)
            b = comp(e, 'UnityEngine.UI.Button'); b['normalColor'] = '0.165 0.158 0.149 1'
        pays = sorted([e for e in out if e['parent'] == P2 + 'card_7hl5bx' and comp(e, 'UnityEngine.UI.Button')], key=lambda e: xy(rt(e)['offsetmin'])[0])
        w = (352 - 8) / 3
        for i, e in enumerate(pays):
            x0 = 10.67 + i * (w + 4); y0, y1 = xy(rt(e)['offsetmin'])[1], xy(rt(e)['offsetmax'])[1]
            rt(e)['offsetmin'], rt(e)['offsetmax'] = fmt(x0, y0), fmt(x0 + w, y1)
    res = []
    for e in out:
        n = e['name'][len(P2):]
        for c in e['components']:
            if c['type'] == 'RectTransform': continue
            if c['type'] == 'UnityEngine.UI.Outline': c['color'] = '0 0 0 0.6'; continue
            for k in ('color', 'normalColor', 'highlightedColor', 'pressedColor', 'selectedColor'):
                if k in c and c[k].count(' ') == 3: rgb, a = c[k].rsplit(' ', 1); c[k] = HUD_MAP.get(rgb, rgb) + ' ' + a
        t = comp(e, 'UnityEngine.UI.Text')
        if n.startswith('title_') and 'header_' in e['parent'] and t and t.get('fontSize', 0) >= 16:
            x0, x1 = xy(rt(e)['offsetmin'])[0], xy(rt(e)['offsetmax'])[0]
            rt(e)['offsetmin'], rt(e)['offsetmax'] = (fmt(x0, -30), fmt(x1, -5)) if has_sub else (fmt(x0, -39), fmt(x1, -11))   # 19 pt needs > 22 px or Rust hides it
        b = comp(e, 'UnityEngine.UI.Button'); r = rt(e)
        if b and r and r.get('anchormin') == '0 1' and r.get('anchormax') == '0 1' and not n.startswith(('outside', 'cell_')) and b.get('normalColor', '').split(' ')[-1] not in ('0', '0.0'):
            (x0, y0), (x1, y1) = xy(r['offsetmin']), xy(r['offsetmax']); h = y1 - y0; w = x1 - x0; col = b['normalColor']; bid = n.rsplit('_', 1)[-1]
            q = [float(v) for v in col.split()]
            if q[3] < 0.99:   # see-through colours would double where caps and middle overlap: pre-blend onto the card colour
                bg = (0.122, 0.125, 0.129); col = fmt(*[q[i] * q[3] + bg[i] * (1 - q[3]) for i in range(3)]) + ' 1'
            def cap(k, a, c2, png):
                comps = [{'type': 'UnityEngine.UI.RawImage', 'color': col, 'png': CAP} if png else {'type': 'UnityEngine.UI.Image', 'color': col},
                         {'type': 'RectTransform', 'anchormin': '0 1', 'anchormax': '0 1', 'offsetmin': fmt(a, y0), 'offsetmax': fmt(c2, y1)}]
                res.append({'name': P2 + 'rcap' + k + '_' + bid, 'parent': e['parent'], 'components': comps})
            hh = min(h, w)
            cap('l', x0, x0 + hh, True)
            if w > h: cap('r', x1 - hh, x1, True); cap('m', x0 + hh / 2, x1 - hh / 2, False)
            b['color'] = b['normalColor'] = b['selectedColor'] = b['highlightedColor'] = b['pressedColor'] = '0 0 0 0'   # see-through: the caps carry the colour
        res.append(e)
    return res

def apply(menu_id, els):
    if menu_id == 'aps_admin': return aps_admin(els)
    if menu_id == 'prof_skills': return prof_skills(els)
    if menu_id == 'aps_rent': return aps_rent(els)
    if menu_id == 'hub_admin': return hub_admin(els)[0]
    if menu_id in HUDS: return hud(menu_id, els)
    if menu_id in ROUND: return bca_round(menu_id, els)
    return els
