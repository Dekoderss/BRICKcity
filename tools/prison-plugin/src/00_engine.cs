        // Menu engine. Every menu comes from the editor export; the backend never edits the JSON by hand. Before a menu is drawn
        // its filler fills a View for that player: texts, colours, hidden parts, input texts and button commands, each keyed by the
        // editor's 6-letter part id. Untouched parts are sent as exported (cached strings), touched ones are patched copies.
        const string Prefix = "bcp";
        const string PermUse = "brickcityprison.use", PermVip = "brickcityprison.vip", PermAdmin = "brickcityprison.admin",
                     PermGuard = "brickcityprison.guard", PermBypassLimits = "brickcityprison.bypass.limits", PermBypassRent = "brickcityprison.bypass.rent";
        const string ImageUrl = "https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/images/";
        [PluginReference] Plugin ImageLibrary;

        class El { public string Name, Parent, Id, Role, Raw, RawNoFade; public JObject Obj; public float W = -1, ParentW = -1; }
        class MenuDef { public string Id, Layer; public List<El> Els = new List<El>(); public Dictionary<string, List<El>> ById = new Dictionary<string, List<El>>(); public bool Hud { get { return Layer == "Hud"; } } }

        // what a filler sets for one draw
        class View
        {
            public readonly Dictionary<string, string> T = new Dictionary<string, string>(), C = new Dictionary<string, string>(),
                TC = new Dictionary<string, string>(), Cmd = new Dictionary<string, string>(), In = new Dictionary<string, string>();
            public readonly Dictionary<string, float> W = new Dictionary<string, float>();
            public readonly Dictionary<string, string> It = new Dictionary<string, string>();
            // swap the item picture of an item icon part
            public View Item(string id, string shortname) { if (id != null) It[id] = shortname ?? ""; return this; }
            public readonly Dictionary<string, Vector2> M = new Dictionary<string, Vector2>();
            // move a part by dx, dy pixels (y up)
            public View Move(string id, float dx, float dy = 0) { if (id != null) M[id] = new Vector2(dx, dy); return this; }
            public readonly List<string[]> Extra = new List<string[]>();
            // whole CUI elements (JSON) drawn after the exported parts, for bodies built in code
            public readonly List<string> Raw = new List<string>();
            // a text drawn on top of a part (parent id, text, colour, font size)
            public View Label(string parentId, string text, string color = "1 1 1 0.9", int size = 12) { if (parentId != null) Extra.Add(new[] { parentId, text ?? "", color, size.ToString() }); return this; }
            // a clickable button inside a part: full size when no offsets are given (an invisible click area), else at offsets from the part's top-left
            public View Button(string parentId, string text, string cmd, string bg = "0 0 0 0", string textColor = "1 1 1 0.95", int size = 12, string offMin = null, string offMax = null)
            { if (parentId != null) Extra.Add(new[] { parentId, text ?? "", textColor, size.ToString(), cmd ?? "", bg, offMin ?? "", offMax ?? "" }); return this; }
            public readonly HashSet<string> Hide = new HashSet<string>(), Show = new HashSet<string>();
            public View Text(string id, object text) { if (id != null) T[id] = text == null ? "" : text.ToString(); return this; }
            public View Color(string id, string rgba) { if (id != null) C[id] = rgba; return this; }
            public View TextColor(string id, string rgba) { if (id != null) TC[id] = rgba; return this; }
            public View Command(string id, string cmd) { if (id != null) Cmd[id] = cmd; return this; }
            public View Input(string id, string text) { if (id != null) In[id] = text ?? ""; return this; }
            public View Bar(string id, double frac) { if (id != null) W[id] = Mathf.Clamp01((float)frac); return this; }
            public View Hidden(string id, bool hide = true) { if (id != null) { if (hide) Hide.Add(id); else Hide.Remove(id); } return this; }
            public View HideAll(IEnumerable<string> ids) { foreach (var i in ids) Hide.Add(i); return this; }
            public bool Touches(string id) { return T.ContainsKey(id) || C.ContainsKey(id) || TC.ContainsKey(id) || Cmd.ContainsKey(id) || In.ContainsKey(id) || W.ContainsKey(id) || M.ContainsKey(id) || It.ContainsKey(id); }
        }

        readonly Dictionary<string, MenuDef> menus = new Dictionary<string, MenuDef>();
        readonly Dictionary<string, Action<BasePlayer, View>> fillers = new Dictionary<string, Action<BasePlayer, View>>();
        readonly Dictionary<ulong, List<string>> open = new Dictionary<ulong, List<string>>();
        readonly Dictionary<ulong, HashSet<string>> huds = new Dictionary<ulong, HashSet<string>>();
        readonly Dictionary<ulong, Dictionary<string, string>> sent = new Dictionary<ulong, Dictionary<string, string>>();
        readonly Dictionary<string, string> png = new Dictionary<string, string>();
        static readonly Regex PngRx = new Regex("__PNG_(.+?)__"), ItemRx = new Regex("__ITEM_(.+?)__"), LangRx = new Regex("\\{L:([^{}\"]+)\\}"),
                              FadeRx = new Regex(",\"fadeIn\":[0-9.]+"), IdRx = new Regex("^[a-z0-9]{6}$");
        static Dictionary<string, string[]> Named;

        void Def(string id, string layer, string json)
        {
            var m = new MenuDef { Id = id, Layer = layer }; var first = true;
            foreach (JObject o in JArray.Parse(json))
            {
                // fade-in only on the menu's background: a fade on the parts (buttons above all) can leave them black until hovered
                if (!first) foreach (JObject c in (JArray)o["components"]) c.Remove("fadeIn");
                first = false;
                var name = (string)o["name"];
                var el = new El { Name = name, Parent = (string)o["parent"], Obj = o, Role = "" };
                var parts = name.Split('.');
                if (parts.Length >= 3)
                {
                    var seg = parts[2]; var us = seg.LastIndexOf('_');
                    var tail = us >= 0 ? seg.Substring(us + 1) : seg;
                    if (IdRx.IsMatch(tail)) { el.Id = tail; el.Role = parts.Length >= 4 ? parts[3] : ""; }
                }
                el.Raw = o.ToString(Formatting.None);
                el.RawNoFade = FadeRx.Replace(el.Raw, "");
                m.Els.Add(el);
                if (el.Id != null && !name.Contains(".rcap")) { List<El> l; if (!m.ById.TryGetValue(el.Id, out l)) m.ById[el.Id] = l = new List<El>(); l.Add(el); }
            }
            // rounded-button caps (patches.py bca_round) share their button's id but come after it, so ById[id][0] stays the button
            foreach (var el in m.Els) if (el.Id != null && el.Name.Contains(".rcap")) { List<El> l; if (!m.ById.TryGetValue(el.Id, out l)) m.ById[el.Id] = l = new List<El>(); l.Add(el); }
            // widths, so a fill bar can be stretched to its track (the export holds a sample fill)
            var widths = new Dictionary<string, float>();
            foreach (var el in m.Els)
                foreach (JObject c in (JArray)el.Obj["components"])
                    if ((string)c["type"] == "RectTransform")
                    {
                        float a0, a1; var mn = ((string)c["offsetmin"] ?? "0 0").Split(' '); var mx = ((string)c["offsetmax"] ?? "0 0").Split(' ');
                        if (float.TryParse(mn[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a0) && float.TryParse(mx[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a1)) { el.W = a1 - a0; widths[el.Name] = el.W; }
                    }
            foreach (var el in m.Els) { float pw; if (el.Parent != null && widths.TryGetValue(el.Parent, out pw)) el.ParentW = pw; }
            menus[id] = m;
        }

        // part ids by editor name ("menu|Name"), top-to-bottom then left-to-right
        static string[] N(string menu, string name) { string[] r; return Named.TryGetValue(menu + "|" + name, out r) ? r : new string[0]; }
        static string N1(string menu, string name) { var r = N(menu, name); return r.Length > 0 ? r[0] : null; }
        // the top part of each list row: the highest ancestor of ids[i] that holds no other id of the list
        string[] RowRoots(string menu, string[] ids)
        {
            var m = menus[menu]; var byName = new Dictionary<string, El>(); foreach (var e in m.Els) byName[e.Name] = e;
            var idSet = new HashSet<string>(ids); var res = new string[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                List<El> l; if (!m.ById.TryGetValue(ids[i], out l)) { res[i] = ids[i]; continue; }
                var cur = l[0]; var best = cur;
                while (cur.Parent != null && byName.ContainsKey(cur.Parent))
                {
                    var par = byName[cur.Parent];
                    if (par.Id == null || par.Role != "") break;
                    // the parent holds another list member?
                    bool shared = false;
                    foreach (var other in ids) { if (other == ids[i]) continue; List<El> ol; if (m.ById.TryGetValue(other, out ol) && IsUnder(m, byName, ol[0], par.Name)) { shared = true; break; } }
                    if (shared) break;
                    best = par; cur = par;
                }
                res[i] = best.Id;
            }
            return res;
        }
        static bool IsUnder(MenuDef m, Dictionary<string, El> byName, El e, string ancestor)
        {
            var cur = e; int guard = 0;
            while (cur != null && cur.Parent != null && guard++ < 64) { if (cur.Parent == ancestor) return true; El p; if (!byName.TryGetValue(cur.Parent, out p)) return false; cur = p; }
            return false;
        }
        // every part id under a part (for hiding sample decorations)
        readonly Dictionary<string, string[]> rowCache = new Dictionary<string, string[]>();
        string[] Rows(string menu, string name) { var k = menu + "|" + name; string[] r; if (!rowCache.TryGetValue(k, out r)) rowCache[k] = r = RowRoots(menu, N(menu, name)); return r; }

        // the part id of a part's parent (null when the parent has no id)
        string ParentOf(string menu, string id)
        {
            List<El> l; if (!menus[menu].ById.TryGetValue(id, out l) || l[0].Parent == null) return null;
            var par = menus[menu].Els.FirstOrDefault(e => e.Name == l[0].Parent); return par != null && par.Role == "" ? par.Id : null;
        }
        void Fill(string menu, Action<BasePlayer, View> f) { fillers[menu] = f; }

        List<string> Stack(BasePlayer p) { List<string> s; if (!open.TryGetValue(p.userID, out s)) open[p.userID] = s = new List<string>(); return s; }
        HashSet<string> Huds(BasePlayer p) { HashSet<string> h; if (!huds.TryGetValue(p.userID, out h)) huds[p.userID] = h = new HashSet<string>(); return h; }
        string Top(BasePlayer p) { var s = Stack(p); return s.Count > 0 ? s[s.Count - 1] : null; }
        bool IsOpen(BasePlayer p, string id) { return p != null && (Top(p) == id || Huds(p).Contains(id)); }
        bool AnyMenu(BasePlayer p) { return Top(p) != null; }

        string Render(BasePlayer p, string id, bool fade)
        {
            var m = menus[id]; var v = new View();
            Action<BasePlayer, View> f;
            if (fillers.TryGetValue(id, out f)) { try { f(p, v); } catch (Exception e) { PrintError("Filling " + id + " for " + p.displayName + ": " + e); } }
            var sb = new StringBuilder(16384); sb.Append('[');
            var hidden = new HashSet<string>(); bool first = true;
            foreach (var el in m.Els)
            {
                if ((el.Parent != null && hidden.Contains(el.Parent)) || (el.Id != null && el.Role == "" && v.Hide.Contains(el.Id))) { hidden.Add(el.Name); continue; }
                string s;
                if (el.Id != null && v.Touches(el.Id)) s = Patch(el, v, fade);
                else s = fade ? el.Raw : el.RawNoFade;
                if (!first) sb.Append(','); first = false;
                sb.Append(s.IndexOf("{L:", StringComparison.Ordinal) >= 0 ? Translate(s, p) : s);
            }
            int xi = 0;
            foreach (var x in v.Extra)
            {
                List<El> pl; if (!m.ById.TryGetValue(x[0], out pl)) continue;
                var parent = pl[0].Name; if (hidden.Contains(parent)) continue;
                if (x.Length > 4)
                {
                    var bn = parent + ".b" + (xi++); var full = x[6] == "";
                    sb.Append(",{\"name\":\"").Append(bn).Append("\",\"parent\":\"").Append(parent)
                      .Append("\",\"components\":[{\"type\":\"UnityEngine.UI.Button\",\"command\":\"").Append(Esc(x[4])).Append("\",\"color\":\"").Append(x[5])
                      .Append("\"},{\"type\":\"RectTransform\",\"anchormin\":\"").Append(full ? "0 0" : "0 1").Append("\",\"anchormax\":\"").Append(full ? "1 1" : "0 1")
                      .Append("\",\"offsetmin\":\"").Append(full ? "0 0" : x[6]).Append("\",\"offsetmax\":\"").Append(full ? "0 0" : x[7]).Append("\"}]}");
                    if (x[1] != "")
                        sb.Append(",{\"name\":\"").Append(bn).Append(".t\",\"parent\":\"").Append(bn)
                          .Append("\",\"components\":[{\"type\":\"UnityEngine.UI.Text\",\"text\":\"").Append(Esc(x[1])).Append("\",\"fontSize\":").Append(x[3])
                          .Append(",\"font\":\"robotocondensed-bold.ttf\",\"align\":\"MiddleCenter\",\"color\":\"").Append(x[2])
                          .Append("\"},{\"type\":\"RectTransform\",\"anchormin\":\"0 0\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 0\",\"offsetmax\":\"0 0\"}]}");
                    continue;
                }
                sb.Append(",{\"name\":\"").Append(parent).Append(".x").Append(xi++).Append("\",\"parent\":\"").Append(parent)
                  .Append("\",\"components\":[{\"type\":\"UnityEngine.UI.Text\",\"text\":\"").Append(Esc(x[1])).Append("\",\"fontSize\":").Append(x[3])
                  .Append(",\"font\":\"robotocondensed-bold.ttf\",\"align\":\"MiddleCenter\",\"color\":\"").Append(x[2])
                  .Append("\"},{\"type\":\"RectTransform\",\"anchormin\":\"0 0\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 0\",\"offsetmax\":\"0 0\"}]}");
            }
            foreach (var r in v.Raw) sb.Append(',').Append(r);
            sb.Append(']');
            var json = PngRx.Replace(sb.ToString(), x => PngId(x.Groups[1].Value));
            if (json.IndexOf("__ITEM_", StringComparison.Ordinal) >= 0)
                json = ItemRx.Replace(json, x => { var def = ItemManager.FindItemDefinition(x.Groups[1].Value.Split('|').FirstOrDefault(s => s != "") ?? ""); return def != null ? def.itemid.ToString() : "0"; });
            return json;
        }

        string Patch(El el, View v, bool fade)
        {
            var o = (JObject)el.Obj.DeepClone(); string val; float w;
            foreach (JObject c in (JArray)o["components"])
            {
                var type = (string)c["type"];
                if (!fade) c.Remove("fadeIn");
                Vector2 mv;
                if (type == "RectTransform" && el.Role == "" && v.M.TryGetValue(el.Id, out mv))
                {
                    Func<string, string> sh = s0 => { var q = (s0 ?? "0 0").Split(' '); float a0, b0; if (q.Length != 2 || !float.TryParse(q[0], NumberStyles.Float, CultureInfo.InvariantCulture, out a0) || !float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out b0)) return s0; return F(a0 + mv.x) + " " + F(b0 + mv.y); };
                    c["offsetmin"] = sh((string)c["offsetmin"]); c["offsetmax"] = sh((string)c["offsetmax"]);
                }
                if (type == "RectTransform" && el.Role == "" && v.W.TryGetValue(el.Id, out w))
                {
                    var mn = ((string)c["offsetmin"] ?? "0 0").Split(' '); var mx = ((string)c["offsetmax"] ?? "0 0").Split(' ');
                    float x0, x1;
                    if (mn.Length == 2 && mx.Length == 2 && float.TryParse(mn[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x0) && float.TryParse(mx[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x1))
                    {
                        var full = el.ParentW > 0 && x0 >= 0 && x0 < el.ParentW / 2 ? el.ParentW - 2 * x0 : x1 - x0;
                        c["offsetmax"] = F(x0 + full * Math.Max(0.001f, w)) + " " + mx[1];
                    }
                }
                if (type == "UnityEngine.UI.Text")
                {
                    if (v.T.TryGetValue(el.Id, out val)) c["text"] = val;
                    if (v.TC.TryGetValue(el.Id, out val) || (el.Role == "" && v.C.TryGetValue(el.Id, out val))) c["color"] = val;
                }
                else if (type == "UnityEngine.UI.Button" && el.Role == "")
                {
                    if (v.Cmd.TryGetValue(el.Id, out val)) c["command"] = val;
                    if (v.C.TryGetValue(el.Id, out val) && (string)c["normalColor"] != "0 0 0 0") { if (c["normalColor"] != null) { c["normalColor"] = val; c["selectedColor"] = val; c["highlightedColor"] = Lighter(val); c["pressedColor"] = Lighter(val); } else c["color"] = val; }
                }
                else if (type == "UnityEngine.UI.InputField")
                {
                    if (v.In.TryGetValue(el.Id, out val)) c["text"] = val;
                    if (v.Cmd.TryGetValue(el.Id, out val)) c["command"] = val;
                    if (v.TC.TryGetValue(el.Id, out val)) c["color"] = val;
                }
                else if ((type == "UnityEngine.UI.Image" || type == "UnityEngine.UI.RawImage") && el.Role == "")
                {
                    if (v.C.TryGetValue(el.Id, out val)) c["color"] = el.Name.Contains(".rcap") ? Opaque(val) : val;
                    if (c["itemid"] != null && v.It.TryGetValue(el.Id, out val)) c["itemid"] = "__ITEM_" + val + "__";
                }
            }
            return o.ToString(Formatting.None);
        }

        // rounded-button caps overlap a little: a see-through colour is blended onto the card colour so the overlap doesn't show
        static string Opaque(string rgba)
        {
            var q = rgba.Split(' '); float r, g, b, a; if (q.Length < 4 || !float.TryParse(q[3], NumberStyles.Float, CultureInfo.InvariantCulture, out a) || a >= 0.99f) return rgba;
            if (!float.TryParse(q[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r) || !float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g) || !float.TryParse(q[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return rgba;
            return F(r * a + 0.122f * (1 - a)) + " " + F(g * a + 0.125f * (1 - a)) + " " + F(b * a + 0.129f * (1 - a)) + " 1";
        }
        static string Lighter(string rgba)
        {
            var p = rgba.Split(' '); if (p.Length < 3) return rgba;
            Func<string, string> up = s => { float f; return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? Math.Min(1f, f + 0.08f).ToString("0.###", CultureInfo.InvariantCulture) : s; };
            return up(p[0]) + " " + up(p[1]) + " " + up(p[2]) + (p.Length > 3 ? " " + p[3] : "");
        }

        string Translate(string json, BasePlayer p)
        {
            return LangRx.Replace(json, x => Esc(lang.GetMessage(x.Groups[1].Value, this, p.UserIDString).Replace("{player}", p.displayName)));
        }
        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t"); }

        void Draw(BasePlayer p, string id, bool fade)
        {
            if (p == null || !p.IsConnected) return;
            var json = Render(p, id, fade);
            Dictionary<string, string> last; if (!sent.TryGetValue(p.userID, out last)) sent[p.userID] = last = new Dictionary<string, string>();
            string old;
            if (!fade && last.TryGetValue(id, out old) && old == json) return;   // HUD/menu unchanged: nothing to send
            last[id] = json;
            CuiHelper.DestroyUi(p, Prefix + "." + id);
            CuiHelper.AddUi(p, json);
        }
        void Hide(BasePlayer p, string id) { CuiHelper.DestroyUi(p, Prefix + "." + id); Dictionary<string, string> last; if (sent.TryGetValue(p.userID, out last)) last.Remove(id); }

        const int MaxBack = 20;
        // a HUD just shows; a normal menu replaces the one on screen, which waits for Back
        void Open(BasePlayer p, string id)
        {
            if (p == null || !menus.ContainsKey(id)) return;
            var m = menus[id];
            if (m.Hud) { bool was = Huds(p).Contains(id); Huds(p).Add(id); Draw(p, id, !was); return; }
            var top = Top(p);
            if (top == id) { Draw(p, id, false); return; }
            if (top != null) Hide(p, top);
            var s = Stack(p); s.Add(id); if (s.Count > MaxBack + 1) s.RemoveAt(0);
            Draw(p, id, true);
        }
        // redraw a menu only if it is on screen
        void Refresh(BasePlayer p, string id) { if (p != null && IsOpen(p, id)) Draw(p, id, false); }
        void RefreshTop(BasePlayer p) { var t = Top(p); if (t != null) Draw(p, t, false); }
        void Back(BasePlayer p)
        {
            var s = Stack(p); if (s.Count == 0) return;
            Hide(p, s[s.Count - 1]); s.RemoveAt(s.Count - 1);
            if (s.Count > 0) Draw(p, s[s.Count - 1], true);
        }
        void CloseTop(BasePlayer p) { var top = Top(p); if (top != null) { Hide(p, top); OnMenuClosed(p, top); } Stack(p).Clear(); }
        void Close(BasePlayer p, string id)
        {
            if (p == null || !menus.ContainsKey(id)) return;
            if (menus[id].Hud) { if (Huds(p).Remove(id)) Hide(p, id); }
            else if (Top(p) == id) CloseTop(p);
            else Stack(p).RemoveAll(x => x == id);
        }
        void CloseAll(BasePlayer p) { CloseTop(p); foreach (var id in Huds(p).ToList()) Hide(p, id); open.Remove(p.userID); huds.Remove(p.userID); sent.Remove(p.userID); }
        // a HUD that shows for a few seconds (one timer per player and HUD, a new show replaces it)
        readonly Dictionary<string, Timer> popTimers = new Dictionary<string, Timer>();
        void Popup(BasePlayer p, string id, float seconds)
        {
            Open(p, id); Refresh(p, id);
            var k = p.userID + id; Timer t; if (popTimers.TryGetValue(k, out t)) t?.Destroy();
            popTimers[k] = timer.Once(seconds, () => { popTimers.Remove(k); if (p != null) Close(p, id); });
        }

        // ---------- pictures (ImageLibrary downloads them from the repo)
        void AddToImageLibrary()
        {
            var list = new Dictionary<string, string>();
            foreach (var name in Images) list[Prefix + "_" + name] = ImageUrl + Uri.EscapeDataString(name);
            ImageLibrary.Call("ImportImageList", Name, list, 0UL, false, new Action(ImagesReady));
        }
        void ImagesReady()
        {
            Puts("Pictures ready.");
            foreach (var p in BasePlayer.activePlayerList) { foreach (var h in Huds(p).ToList()) Draw(p, h, false); RefreshTop(p); }
        }
        string PngId(string name)
        {
            string id;
            if (png.TryGetValue(name, out id)) return id;
            if (ImageLibrary == null) return "";
            var ready = ImageLibrary.Call("HasImage", Prefix + "_" + name, 0UL);
            if (!(ready is bool && (bool)ready)) return "";
            id = ImageLibrary.Call("GetImage", Prefix + "_" + name, 0UL) as string;
            png[name] = id ?? "";
            return png[name];
        }
        void OnPluginLoaded(Plugin pl) { if (pl != null && pl.Name == OldMenus) NextTick(UnloadOldMenus); if (pl != null && pl.Name == "ImageLibrary") { ImageLibrary = pl; png.Clear(); AddToImageLibrary(); } }

        // ---------- commands: every button runs "bcp.c <words>" (silent console command); the same words work as chat commands
        readonly Dictionary<string, Action<BasePlayer, string[]>> routes = new Dictionary<string, Action<BasePlayer, string[]>>();
        readonly HashSet<string> adminRoutes = new HashSet<string>();
        void Route(string word, Action<BasePlayer, string[]> a, bool admin = false) { routes[word] = a; if (admin) adminRoutes.Add(word); cmd.AddChatCommand(word, this, nameof(ChatRoute)); }
        void ChatRoute(BasePlayer p, string command, string[] args) { Run(p, command.ToLowerInvariant(), args); }
        readonly Dictionary<ulong, float> cmdSpam = new Dictionary<ulong, float>();
        void CcC(ConsoleSystem.Arg arg)
        {
            var p = arg.Connection == null ? null : arg.Connection.player as BasePlayer; if (p == null) return;
            int n = arg.Args == null ? 0 : arg.Args.Length; if (n == 0) return;
            var a = new string[n - 1]; for (int i = 1; i < n; i++) a[i - 1] = arg.GetString(i);
            Run(p, arg.GetString(0).ToLowerInvariant(), a);
        }
        void Run(BasePlayer p, string word, string[] args)
        {
            Action<BasePlayer, string[]> a;
            if (!routes.TryGetValue(word, out a)) return;
            if (!Real(p)) return;
            if (adminRoutes.Contains(word) && !IsAdmin(p)) { Msg(p, "Admins only."); return; }
            if (!IsAdmin(p) && !permission.UserHasPermission(p.UserIDString, PermUse)) { Msg(p, "You don't have access yet (brickcityprison.use)."); return; }
            float now = Time.realtimeSinceStartup, last;
            if (cmdSpam.TryGetValue(p.userID, out last) && now - last < 0.12f) return;   // double clicks
            cmdSpam[p.userID] = now;
            try { a(p, args ?? new string[0]); }
            catch (Exception e) { PrintError("Command /" + word + " " + string.Join(" ", args ?? new string[0]) + " by " + p.displayName + ": " + e); Msg(p, "That didn't work (error logged)."); }
        }
        void CcUi(ConsoleSystem.Arg arg)
        {
            var p = arg.Connection == null ? null : arg.Connection.player as BasePlayer; if (p == null) return;
            var a = new string[arg.Args == null ? 0 : arg.Args.Length]; for (var i = 0; i < a.Length; i++) a[i] = arg.GetString(i); if (a.Length == 0) return;
            if (a[0] == "open" && a.Length > 1 && a[1] == "aps_mine") { CloseTop(p); MyDoorsDraw(p, 0); return; }   // the hub cards open the new door windows
            if (a[0] == "open" && a.Length > 1 && menus.ContainsKey(a[1])) { if (CanOpenMenu(p, a[1])) Open(p, a[1]); }
            else if (a[0] == "back") Back(p);
            else if (a[0] == "close") CloseTop(p);
            else if (a[0] == "hide" && a.Length > 1 && menus.ContainsKey(a[1])) Close(p, a[1]);
            else if (a[0] == "input" && a.Length > 1) { var text = string.Join(" ", a.Skip(2).ToArray()); try { MenuInput(p, a[1], text); } catch (Exception e) { PrintError("Input " + a[1] + ": " + e); } }
        }
        static readonly HashSet<string> AdminMenus = new HashSet<string> { "aps_admin", "build_admin", "hub_admin", "npc_admin", "prof_admin", "prop_admin", "limits_admin", "quest_admin", "zone_admin" };
        bool CanOpenMenu(BasePlayer p, string id) { return !AdminMenus.Contains(id) || IsAdmin(p); }
        static string Arg(string[] a, int i, string def = "") { return a != null && i < a.Length ? a[i] : def; }
        static int ArgInt(string[] a, int i, int def = 0) { int v; return a != null && i < a.Length && int.TryParse(a[i], out v) ? v : def; }
        static string Rest(string[] a, int from) { return a == null || from >= a.Length ? "" : string.Join(" ", a.Skip(from).ToArray()).Trim(); }

        // ---------- small helpers
        static bool Real(BasePlayer p) { return p != null && !p.IsNpc && p.userID > 76561197960265728UL; }
        bool IsAdmin(BasePlayer p) { return p != null && (p.IsAdmin || permission.UserHasPermission(p.UserIDString, PermAdmin)); }
        bool IsVip(BasePlayer p) { return p != null && permission.UserHasPermission(p.UserIDString, PermVip); }
        static long Now() { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); }
        void Msg(BasePlayer p, string text) { if (p != null && p.IsConnected) p.ChatMessage("<color=#ff7a1a>Brick City</color>  " + text); }
        static string Money(long n) { return "$" + n.ToString("N0", CultureInfo.InvariantCulture); }
        static string Dur(long seconds)
        {
            if (seconds <= 0) return "0 m";
            var d = seconds / 86400; var h = seconds % 86400 / 3600; var m = seconds % 3600 / 60;
            if (d > 0) return d + " d " + h + " h";
            if (h > 0) return h + " h " + m + " m";
            if (m > 0) return m + " m";
            return seconds + " s";
        }
        static string Clock(long seconds) { if (seconds < 0) seconds = 0; return (seconds / 60) + ":" + (seconds % 60).ToString("00"); }
        static string Up(string s) { return (s ?? "").ToUpperInvariant(); }
        static string Cut(string s, int n) { s = s ?? ""; return s.Length <= n ? s : s.Substring(0, Math.Max(0, n - 1)) + "…"; }
        static string Pct(double f) { return Mathf.Clamp01((float)f).ToString("0.###", CultureInfo.InvariantCulture); }
        static string F(float f) { return f.ToString("0.##", CultureInfo.InvariantCulture); }
        static string Stars(int n, int max = 5) { return new string('★', Mathf.Clamp(n, 0, max)) + new string('☆', Mathf.Clamp(max - n, 0, max)); }
        static string Date(long unix) { return DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("MMM d HH:mm", CultureInfo.InvariantCulture); }
        static string Ago(long unix) { var s = Now() - unix; return s < 60 ? "just now" : Dur(s) + " ago"; }

        // colours used by the fillers (the menus' own palette)
        const string CGreen = "0.239 0.863 0.518 1", CRed = "0.937 0.267 0.267 1", CYellow = "0.961 0.773 0.094 1", COrange = "1 0.478 0.102 1",
                     CGrey = "0.545 0.573 0.612 1", CWhite = "0.925 0.914 0.886 1", CDim = "1 1 1 0.04", COn = "1 0.478 0.102 0.9", CBlue = "0.302 0.639 1 1",
                     CGreenBg = "0.239 0.863 0.518 0.25", CRedBg = "0.937 0.267 0.267 0.25", CYellowBg = "0.961 0.773 0.094 0.25", CTextDark = "0.094 0.094 0.094 1";
        static string Tab(bool on) { return on ? COn : CDim; }

        BasePlayer FindOnline(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            ulong id; if (ulong.TryParse(text, out id)) return BasePlayer.FindByID(id);
            var t = text.ToLowerInvariant();
            return BasePlayer.activePlayerList.FirstOrDefault(x => x.displayName.ToLowerInvariant() == t)
                ?? BasePlayer.activePlayerList.FirstOrDefault(x => x.displayName.ToLowerInvariant().Contains(t));
        }
        static float Dist(Vector3 a, Vector3 b) { return Vector3.Distance(a, b); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        // what the player looks at (3-6 m)
        static BaseEntity LookAt(BasePlayer p, float range)
        {
            RaycastHit hit;
            if (!Physics.Raycast(p.eyes.HeadRay(), out hit, range, LookMask, QueryTriggerInteraction.Ignore)) return null;
            return hit.GetEntity();
        }
        static readonly int LookMask = LayerMask.GetMask("Construction", "Deployed", "Default", "World", "Player (Server)", "AI", "Prevent Building", "Tree", "Resource");
        static bool LookPoint(BasePlayer p, float range, out Vector3 point)
        {
            RaycastHit hit; point = Vector3.zero;
            if (!Physics.Raycast(p.eyes.HeadRay(), out hit, range, LookMask, QueryTriggerInteraction.Ignore)) return false;
            point = hit.point; return true;
        }

        void Teleport(BasePlayer p, Vector3 to)
        {
            if (p == null || !p.IsConnected) return;
            try
            {
                if (p.isMounted) p.EnsureDismounted();
                p.EndLooting();
                p.Teleport(to);
                p.SendNetworkUpdateImmediate();
            }
            catch (Exception e) { PrintWarning("Teleport failed: " + e.Message); }
        }

        void Give(BasePlayer p, string shortname, int amount, ulong skin = 0, string name = null)
        {
            if (p == null || amount <= 0) return;
            var it = ItemManager.CreateByName(shortname, amount, skin);
            if (it == null) { PrintWarning("Unknown item " + shortname); return; }
            if (!string.IsNullOrEmpty(name)) it.name = name;
            if (!it.MoveToContainer(p.inventory.containerMain) && !it.MoveToContainer(p.inventory.containerBelt)) it.Drop(p.eyes.position, p.eyes.BodyForward() * 2f);
        }
        static int CountItem(BasePlayer p, string shortname)
        {
            var def = ItemManager.FindItemDefinition(shortname); if (def == null || p == null) return 0;
            return p.inventory.GetAmount(def.itemid);
        }
        static bool TakeItem(BasePlayer p, string shortname, int amount)
        {
            var def = ItemManager.FindItemDefinition(shortname); if (def == null || p == null) return false;
            if (p.inventory.GetAmount(def.itemid) < amount) return false;
            p.inventory.Take(null, def.itemid, amount); return true;
        }
        static List<Item> AllItems(BasePlayer p)
        {
            var l = new List<Item>();
            if (p?.inventory == null) return l;
            foreach (var c in new[] { p.inventory.containerMain, p.inventory.containerBelt, p.inventory.containerWear })
                if (c != null) foreach (var it in c.itemList) { l.Add(it); if (it.contents != null) l.AddRange(it.contents.itemList); }
            return l;
        }

        // ---------- data files (oxide/data/BrickCityPrison/...)
        T Load<T>(string file) where T : new()
        {
            try { var d = Interface.Oxide.DataFileSystem.ReadObject<T>("BrickCityPrison/" + file); if (d != null) return d; }
            catch (Exception e) { PrintError("Could not read data/BrickCityPrison/" + file + ".json (" + e.Message + "); a backup is kept and a fresh file used."); try { File.Copy(Path.Combine(Interface.Oxide.DataDirectory, "BrickCityPrison/" + file + ".json"), Path.Combine(Interface.Oxide.DataDirectory, "BrickCityPrison/" + file + ".broken-" + Now() + ".json"), true); } catch { } }
            return new T();
        }
        void Save<T>(string file, T data) { Interface.Oxide.DataFileSystem.WriteObject("BrickCityPrison/" + file, data); }
        bool DataExists(string file) { return Interface.Oxide.DataFileSystem.ExistsDatafile("BrickCityPrison/" + file); }

        // admin log: data/BrickCityPrison/log/admin-YYYY-MM-DD.txt + control room feed
        readonly List<string> alerts = new List<string>();
        void Log(string area, string text)
        {
            var line = DateTime.Now.ToString("HH:mm") + "  " + text;
            alerts.Insert(0, line); if (alerts.Count > 30) alerts.RemoveAt(alerts.Count - 1);
            try
            {
                var dir = Path.Combine(Interface.Oxide.DataDirectory, "BrickCityPrison/log"); Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "admin-" + DateTime.Now.ToString("yyyy-MM-dd") + ".txt"), DateTime.Now.ToString("HH:mm:ss") + " [" + area + "] " + text + Environment.NewLine);
            }
            catch { }
        }
        static string GetOr(Dictionary<string, string> d, string k, string def = "") { string v; return d.TryGetValue(k, out v) ? v : def; }
