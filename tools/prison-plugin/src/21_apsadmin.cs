        // APARTMENTS ADMIN (/aps admin): the door table is drawn here in code on top of the exported window (patches.py drops
        // the exported tabs, rows and pager). One FILTER button (filters + sort), SELECT mode, DELETE, RELOAD, an ACTIONS menu
        // (bulk tools + backups of deleted/reloaded rooms), a scroll list, and the RENT SINCE WIPE stat with the top payer.
        class AptBackup { public int Id, Door, Apt, Things, ItemCount; public long At; public string Why = "", Label = "", OwnerName = "", Note = ""; public ulong Owner; public List<string> Items = new List<string>(); public bool Done; }
        partial class Cfg { public int RentScalePct = 100, HappyPct = 50, HappyMinutes = 60; public bool RentFreeze = false, AutoEvict = true; }
        partial class ApsFile
        {
            public List<AptBackup> Backups = new List<AptBackup>(); public int NextBackup = 1;
            public string WipeKey = ""; public long WipeStart, WipeRent; public Dictionary<ulong, long> WipePaid = new Dictionary<ulong, long>();
            public long HappyUntil; public Dictionary<string, long> Shift = new Dictionary<string, long>();   // "player:door" -> last E-entry (rule once)   // CITY tab: rent happy hour ends here (unix s)
            public Dictionary<ulong, int> WipeTimes = new Dictionary<ulong, int>(); public Dictionary<ulong, string> WipeNames = new Dictionary<ulong, string>();
        }
        partial class ApsView { public string Side = "edit"; public int Floor = 1; public bool SelMode, Acts, Backups, Profile, Desc; public string Sort = "id"; public HashSet<int> Sel = new HashSet<int>(); public int Last, Shown = 80; }

        const string AaGold = "0.851 0.706 0.38 1", AaPanel = "0.094 0.09 0.082 1", AaRowA = "0.133 0.126 0.116 0.96", AaRowB = "0.112 0.106 0.098 0.96";
        const string AaL = "bcp.aps_admin.L", AaFrame = "bcp.aps_admin.frame";
        const float AaRowH = 32f;
        // calm button colours: neutral by default, accent when on; danger and reload are coloured by their text, not by a loud fill
        const string AaBg = "0.18 0.169 0.157 1", AaOff = "0.13 0.124 0.116 1", AaOnText = "0.1 0.06 0.04 1", AaDanger = "0.89 0.45 0.38 1", AaCap = "shape-5a5z5eit7lv4.png";
        static string AaPng(string png, string color) { return "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + color + "\",\"png\":\"__PNG_" + png + "__\"}"; }
        // a rounded button: two rounded-square caps and a plain middle (a stretched rounded png would bend its corners)
        static void AaBtn(List<string> o, string name, string parent, float x0, float y0, float x1, float y1, string cmd, string bg, string text, int size, string tc)
        {
            float h = y1 - y0, w = x1 - x0;
            o.Add(E(name, parent, Img("0 0 0 0") + "," + Rt(x0, y0, x1, y1)));
            o.Add(E(name + ".cl", name, AaPng(AaCap, bg) + "," + Rt(0, 0, Math.Min(h, w), h)));
            if (w > h) { o.Add(E(name + ".cr", name, AaPng(AaCap, bg) + "," + Rt(w - h, 0, w, h))); o.Add(E(name + ".cm", name, Img(bg) + "," + Rt(h / 2, 0, w - h / 2, h))); }
            o.Add(E(name + ".b", name, Bt(cmd, "0 0 0 0") + "," + Full()));
            if (text != "") o.Add(E(name + ".t", name + ".b", Tx(text, size, tc, "MiddleCenter") + "," + Full()));   // under the button: a Text on top of it would catch the click
        }

        // ---------- rent since wipe: every rent payment goes through here
        void RentPaid(ulong who, string name, long n)
        {
            if (n <= 0) return; TakenToday(n); if (who == 0) return;
            apsData.WipeRent += n; long t; apsData.WipePaid.TryGetValue(who, out t); apsData.WipePaid[who] = t + n;
            int c; apsData.WipeTimes.TryGetValue(who, out c); apsData.WipeTimes[who] = c + 1; if (!string.IsNullOrEmpty(name)) apsData.WipeNames[who] = name;
        }
        // a new map save = a wipe: start counting again (the first load ever starts from what renters paid so far)
        void WipeCheck()
        {
            var key = SaveRestore.SaveCreatedTime.Ticks.ToString();
            if (apsData.WipeKey == key) return;
            bool first = apsData.WipeKey == "";
            apsData.WipeKey = key; apsData.WipeStart = Now(); apsData.WipeRent = 0; apsData.WipePaid.Clear(); apsData.WipeTimes.Clear();
            if (first) foreach (var a in apsData.Apts.Values) { apsData.WipeRent += a.TotalPaid; long t; apsData.WipePaid.TryGetValue(a.Owner, out t); apsData.WipePaid[a.Owner] = t + a.TotalPaid; apsData.WipeNames[a.Owner] = a.OwnerName; }
            ApsSave();
        }
        string WipeName(ulong id) { string n; return apsData.WipeNames.TryGetValue(id, out n) ? n : NameOf(id); }

        // ---------- the list
        static readonly string[][] AaFilters = {
            new[] { "all", "ALL" }, new[] { "rented", "RENTED" }, new[] { "free", "FREE" }, new[] { "overdue", "OVERDUE" }, new[] { "due", "DUE IN 24 H" },
            new[] { "disabled", "DISABLED" }, new[] { "npc", "NPC HOMES" }, new[] { "wait", "HAS WAITLIST" }, new[] { "auto", "AUTO-ADDED" },
            new[] { "business", "BUSINESS" }, new[] { "public", "PUBLIC" }, new[] { "selected", "SELECTED" } };
        bool AaMatch(AptDoor x, string f, ApsView s)
        {
            var a = AptOfDoor(x);
            switch (f)
            {
                case "rented": return x.Apt != 0 || x.Owner != 0;
                case "free": return x.Apt == 0 && x.Owner == 0 && x.Enabled && !x.NpcHome;
                case "overdue": return (a != null && a.Overdue > 0) || x.Overdue > 0;
                case "due": return a != null && a.Overdue == 0 && a.PaidUntil - Now() < 86400;
                case "disabled": return !x.Enabled;
                case "npc": return x.NpcHome;
                case "wait": return x.Wait.Count > 0;
                case "auto": return x.Auto;
                case "business": return x.Cat == "business";
                case "public": return x.Cat == "public";
                case "selected": return s.Sel.Contains(x.Id);
                default: return true;
            }
        }
        List<AptDoor> AaList(ApsView s)
        {
            IEnumerable<AptDoor> q = apsData.Doors.Values.Where(x => AaMatch(x, s.AdminFilter, s));
            if (s.AdminSearch != "")
            {
                var f = s.AdminSearch.ToLowerInvariant();
                q = q.Where(x => ("#" + x.Id + " " + x.Label + " " + x.Block + " " + (AptOfDoor(x) != null ? AptOfDoor(x).OwnerName : x.OwnerName)).ToLowerInvariant().Contains(f));
            }
            Func<AptDoor, long> left = x => { var a = AptOfDoor(x); return a == null ? long.MaxValue : a.PaidUntil - Now(); };
            Func<AptDoor, string> owner = x => { var a = AptOfDoor(x); return a != null ? a.OwnerName : x.OwnerName ?? ""; };
            IOrderedEnumerable<AptDoor> o;
            switch (s.Sort)
            {
                case "label": o = s.Desc ? q.OrderByDescending(x => x.Label) : q.OrderBy(x => x.Label); break;
                case "block": o = s.Desc ? q.OrderByDescending(x => x.Block) : q.OrderBy(x => x.Block); break;
                case "owner": o = s.Desc ? q.OrderByDescending(owner) : q.OrderBy(owner); break;
                case "status": o = s.Desc ? q.OrderByDescending(Status) : q.OrderBy(Status); break;
                case "rent": o = s.Desc ? q.OrderByDescending(DoorRent) : q.OrderBy(DoorRent); break;
                case "paid": o = s.Desc ? q.OrderByDescending(left) : q.OrderBy(left); break;
                default: o = s.Desc ? q.OrderByDescending(x => x.Id) : q.OrderBy(x => x.Id); break;
            }
            return o.ThenBy(x => x.Id).ToList();
        }
        static string AaName(string[][] list, string key) { var r = list.FirstOrDefault(x => x[0] == key); return r != null ? r[1] : key.ToUpperInvariant(); }

        // ---------- drawing (called by the aps_admin filler, appended to the exported window)
        void FillApsAdmin(BasePlayer p, View v)
        {
            var s = AV(p); var all = apsData.Doors.Values.ToList(); var o = v.Raw;
            s.Sel.RemoveWhere(id => !apsData.Doors.ContainsKey(id));
            v.Text("id3o4l", all.Count).Text("vovxlp", all.Count(x => x.Apt != 0 || x.Owner != 0)).Text("fhjdvr", all.Count(x => AaMatch(x, "free", s)))
             .Text("y43c3l", all.Count(x => AaMatch(x, "overdue", s))).Text("56zoip", Money(apsData.Apts.Values.Sum(x => (long)RentFor(x))));
            v.Text("omme5u", "RENT / DAY  (today " + Money(apsData.TakenToday) + ")");

            // the right-hand card: create, or edit the last clicked door
            AptDoor sel; apsData.Doors.TryGetValue(s.AdminSel, out sel);
            v.Text("nkkpl4", sel != null ? "EDIT DOOR #" + sel.Id + " (" + TypeName(sel.Type) + ", block " + sel.Block + ")" : "CREATE FROM DESIGN FILE");
            v.Input("buj61z", sel != null ? (designs.FirstOrDefault(x => x.Size == DefaultSize(sel.Type)) ?? new Design()).Name : "cellblock_c_starter");
            v.Input("s6fmwv", sel != null ? DoorRent(sel).ToString() : GetOr(adminInputs, p.userID + "rent"));
            v.Input("kloh0e", sel != null ? sel.Label : GetOr(adminInputs, p.userID + "label"));
            v.Color("27qixh", cfg.DefaultHouses ? PmGood : "0.3 0.3 0.32 1").Text("hwzwks", "Default houses " + (cfg.DefaultHouses ? "ON" : "OFF") + " (map doors within 250 m)");
            v.Text("5n5oon", sel != null ? "             DONE EDITING" : "             CREATE APARTMENT");
            if (sel != null) v.Command("5n5oon", "bcp.c aps admin edit 0");
            v.Text("5phl95", "NEW = add the door you look at (you = its exit). PICK = E toggles doors, ALL = same model, DONE adds.");
            v.Text("uu6h0f", "         NEW").Text("4bknuh", "         RELOAD").Text("446t3a", "         NPC");

            AaBtn(o, AaL + ".bca", AaFrame, 936, 11, 984, 39, "bcp.c bca", AaBg, "BCA", 10, PmText);
            AaStat(o, s);
            AaToolbar(o, s);
            AaSide(o, v, s);
            var list = AaList(s);
            AaHeader(o, s);
            AaRows(o, s, list);
            AaFooter(o, s, list.Count);
            if (s.Acts) AaActions(o, s);
            if (s.Profile) AaProfile(o, p);
        }

        void AaStat(List<string> o, ApsView s)
        {
            const string n = AaL + ".wipe"; float x = 16 + 5 * 163;
            o.Add(E(n, AaFrame, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"0.122 0.125 0.129 1\",\"png\":\"__PNG_shape-19wpxj51k9a2cj.png__\"}," + Rt(x, 58, x + 153, 100)));
            if (s.Profile) o.Add(E(n + ".on", n, Img(PmAcc) + "," + Rt(8, 39, 145, 41)));
            o.Add(E(n + ".bd", n, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"0.851 0.706 0.38 0.18\",\"png\":\"__PNG_shape-5a5z5eit7lv4.png__\"}," + Rt(10.67f, 5, 42.67f, 37)));
            o.Add(E(n + ".ic", n, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + AaGold + "\",\"png\":\"__PNG_shape-1m2ku4u1wc38vy.png__\"}," + Rt(18.67f, 13, 34.67f, 29)));
            o.Add(E(n + ".l", n, Tx("RENT SINCE WIPE", 9, PmDim) + "," + Rt(53, 4, 148, 15)));
            o.Add(E(n + ".v", n, Tx(Money(apsData.WipeRent), 17, AaGold) + "," + Rt(53, 10, 148, 32)));
            var top = apsData.WipePaid.OrderByDescending(x => x.Value).FirstOrDefault();
            o.Add(E(n + ".t", n, Tx(top.Key != 0 ? "TOP: " + WipeName(top.Key) : "no rent paid yet", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(53, 30, 148, 41)));
            o.Add(E(n + ".b", n, Bt("bcp.c aps admin profile", "0 0 0 0") + "," + Full()));
        }

        void AaToolbar(List<string> o, ApsView s)
        {
            const float y0 = 110, y1 = 136; int ns = s.Sel.Count;
            // one button that cycles the filters (the small arrow goes back one)
            int fi = Math.Max(0, Array.FindIndex(AaFilters, x => x[0] == s.AdminFilter)); var all = apsData.Doors.Values.ToList();
            AaBtn(o, AaL + ".f", AaFrame, 16, y0, 146, y1, "bcp.c aps admin filter next", s.AdminFilter == "all" ? AaBg : PmAcc, AaFilters[fi][1] + "  (" + all.Count(x => AaMatch(x, s.AdminFilter, s)) + ")", 10, s.AdminFilter == "all" ? PmText : AaOnText);
            AaBtn(o, AaL + ".fp", AaFrame, 150, y0, 176, y1, "bcp.c aps admin filter prev", AaBg, "<", 11, PmDim);
            AaBtn(o, AaL + ".s", AaFrame, 180, y0, 270, y1, "bcp.c aps admin selmode", s.SelMode ? PmAcc : AaBg, s.SelMode ? "SELECT ON" + (ns > 0 ? " (" + ns + ")" : "") : "SELECT", 10, s.SelMode ? AaOnText : PmText);
            bool armD = AaArmed(s, "delete"), armR = AaArmed(s, "reload");
            AaBtn(o, AaL + ".d", AaFrame, 274, y0, 364, y1, "bcp.c aps admin delete", armD ? PmRed : ns > 0 ? AaBg : AaOff, armD ? "SURE? CLICK" : "DELETE" + (ns > 0 ? " (" + ns + ")" : ""), 10, armD ? PmText : ns > 0 ? AaDanger : "1 1 1 0.25");
            int nr = s.Sel.Count(id => apsData.Doors.ContainsKey(id) && apsData.Doors[id].Apt != 0);
            AaBtn(o, AaL + ".r", AaFrame, 368, y0, 458, y1, "bcp.c aps admin reapt", armR ? PmAcc : nr > 0 ? AaBg : AaOff, armR ? "SURE? CLICK" : "RELOAD" + (nr > 0 ? " (" + nr + ")" : ""), 10, armR ? AaOnText : nr > 0 ? AaGold : "1 1 1 0.25");
            o.Add(E(AaL + ".q", AaFrame, Img(PmBox) + "," + Rt(462, y0, 616, y1)));
            if (s.AdminSearch == "") o.Add(E(AaL + ".qh", AaL + ".q", Tx("search label, owner, #id", 10, "1 1 1 0.25", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 146, 26)));
            o.Add(E(AaL + ".qi", AaL + ".q", PmInput(s.AdminSearch, "bcp.c aps admin search", 10, "MiddleLeft", 30) + "," + Rt(8, 0, 146, 26)));
            int open = apsData.Backups.Count(b => !b.Done);
            AaBtn(o, AaL + ".a", AaFrame, 620, y0, 725.33f, y1, "bcp.c aps admin acts", s.Acts ? PmAcc : AaBg, "ACTIONS" + (open > 0 ? "  (" + open + ")" : ""), 10, s.Acts ? AaOnText : PmText);
        }
        bool AaArmed(ApsView s, string what) { return s.ArmWhat == "bulk" + what && Now() - s.ArmAt <= 5; }

        // column x positions inside a row (rows are 699 wide; the scroll bar takes the rest)
        static readonly float[] AaCol = { 22, 60, 194, 274, 390, 460, 516, 612 };
        void AaHeader(List<string> o, ApsView s)
        {
            o.Add(E(AaL + ".h", AaFrame, Img(AaPanel) + "," + Rt(16, 142, 725.33f, 163)));
            string[] keys = { "id", "label", "block", "owner", "status", "rent", "paid" }, txt = { "ID", "APARTMENT", "BLOCK", "OWNER", "STATUS", "RENT", "PAID" };
            for (int i = 0; i < keys.Length; i++)
            {
                bool on = s.Sort == keys[i]; var n = AaL + ".h" + i;
                o.Add(E(n, AaL + ".h", Bt("bcp.c aps admin sort " + keys[i], "0 0 0 0") + "," + Rt(AaCol[i] - 2, 0, AaCol[i + 1] - 4, 21)));
                o.Add(E(n + ".t", n, Tx(txt[i] + (on ? (s.Desc ? "  -" : "  +") : ""), 9, on ? PmAcc : PmDim) + "," + Rt(2, 0, 120, 21)));
            }
            o.Add(E(AaL + ".hx", AaL + ".h", Tx(s.SelMode ? "CLICK ROWS TO SELECT" : "ACTIONS", 9, s.SelMode ? PmAcc : PmDim, "MiddleRight") + "," + Rt(612, 0, 694, 21)));
        }

        void AaRows(List<string> o, ApsView s, List<AptDoor> list)
        {
            int shown = Math.Min(list.Count, s.Shown); bool more = list.Count > shown;
            float ch = Math.Max(350, shown * AaRowH + (more ? 40 : 4));
            const string sv = AaL + ".sv";
            o.Add(E(sv, AaFrame, Img("0 0 0 0.18") + "," + PmScroll(ch) + "," + Rt(16, 166, 725.33f, 516)));
            if (list.Count == 0) o.Add(E(sv + ".none", sv, Tx(apsData.Doors.Count == 0 ? "No doors yet: look at a map door and press NEW (or PICK to add many)." : "Nothing matches this filter or search.", 11, PmDim, "MiddleCenter") + "," + Rt(0, 20, 699, 60)));
            for (int i = 0; i < shown; i++) AaRow(o, s, list[i], i);
            if (more) AaBtn(o, sv + ".more", sv, 250, shown * AaRowH + 6, 450, shown * AaRowH + 32, "bcp.c aps admin more", PmBtn, "SHOW " + Math.Min(80, list.Count - shown) + " MORE  (" + (list.Count - shown) + " hidden)", 10, PmText);
        }

        // one row; its tick and edge also get redrawn alone when SELECT toggles it, so the list keeps its scroll position
        void AaRow(List<string> o, ApsView s, AptDoor d, int i)
        {
            var n = AaL + ".sv.r" + d.Id; float y = i * AaRowH; var apt = AptOfDoor(d); var st = Status(d); var now = Now();
            o.Add(E(n, AaL + ".sv", Bt("bcp.c aps admin pick " + d.Id, i % 2 == 0 ? AaRowA : AaRowB) + "," + Rt(0, y, 699, y + AaRowH - 2)));
            AaRowMark(o, s, d);
            o.Add(E(n + ".id", n, Tx("#" + d.Id, 10, PmDim) + "," + Rt(AaCol[0], 0, AaCol[1] - 4, 30)));
            var wait = d.Wait.Count > 0 ? "  <size=9><color=#d9b461>+" + d.Wait.Count + " waiting</color></size>" : "";
            o.Add(E(n + ".lb", n, Tx(d.Label + wait, 11, PmText) + "," + Rt(AaCol[1], 0, AaCol[2] - 4, 30)));
            o.Add(E(n + ".bl", n, Tx(d.Block == "" ? "-" : d.Block, 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(AaCol[2], 0, AaCol[3] - 4, 30)));
            ulong ownerId = apt != null ? apt.Owner : d.Owner; var ownerName = apt != null ? apt.OwnerName : d.Owner != 0 ? d.OwnerName : "-";
            bool online = ownerId != 0 && BasePlayer.FindByID(ownerId) != null;
            if (ownerId != 0) o.Add(E(n + ".on", n, Img(online ? PmGood : "1 1 1 0.15") + "," + Rt(AaCol[3], 12, AaCol[3] + 5, 17)));
            o.Add(E(n + ".ow", n, Tx(ownerName, 10, ownerId != 0 ? PmText : PmDim) + "," + Rt(AaCol[3] + (ownerId != 0 ? 9 : 0), 0, AaCol[4] - 4, 30)));
            var sc = AaStatusColor(st);
            o.Add(E(n + ".pl", n, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + sc + " 0.16\",\"png\":\"__PNG_shape-nyonx5we83gt.png__\"}," + Rt(AaCol[4], 7, AaCol[4] + 64, 23)));
            o.Add(E(n + ".pt", n + ".pl", Tx(st, 9, sc + " 1", "MiddleCenter") + "," + Full()));
            o.Add(E(n + ".rn", n, Tx(Money(DoorRent(d)), 10, AaGold) + "," + Rt(AaCol[5], 0, AaCol[6] - 4, 30)));
            long left = apt != null ? apt.PaidUntil - now : d.Owner != 0 ? d.PaidUntil - now : 0;
            bool has = apt != null || d.Owner != 0;
            o.Add(E(n + ".pd", n, Tx(!has ? "-" : left > 0 ? Dur(left) : "-" + Dur(-left), 10, !has ? PmDim : left < 0 ? PmRed : left < 6 * 3600 ? AaGold : PmText, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(AaCol[6], 0, AaCol[7] - 6, 30)));
            // actions: edit always, evict and rebuild-empty only when somebody rents it
            AaIcon(o, n + ".e", n, 616, "bcp.c aps admin edit " + d.Id, "shape-ai89sb6zaj2b.png", PmText);
            if (apt != null)
            {
                AaIcon(o, n + ".x", n, 642, "bcp.c aps admin evict " + d.Id, "shape-zj4txu29wf70.png", "0.749 0.278 0.212 1");
                AaIcon(o, n + ".z", n, 668, "bcp.c aps admin reset " + d.Id, "shape-1aoavp11wvny1n.png", AaGold);
            }
        }
        void AaRowMark(List<string> o, ApsView s, AptDoor d)
        {
            var n = AaL + ".sv.r" + d.Id; bool on = s.Sel.Contains(d.Id), last = s.Last == d.Id;
            var apt = AptOfDoor(d); bool late = (apt != null && apt.Overdue > 0) || d.Overdue > 0;
            var m = n + ".m";
            o.Add(E(m, n, Img("0 0 0 0") + "," + Full()));
            if (on) o.Add(E(m + ".bg", m, Img("0.808 0.376 0.208 0.13") + "," + Full()));
            o.Add(E(m + ".edge", m, Img(on || last ? PmAcc : late ? PmRed : "0 0 0 0") + "," + Rt(0, 0, last ? 4 : 3, 30)));
            if (s.SelMode) { o.Add(E(m + ".bx", m, Img(on ? PmAcc : "0 0 0 0.5") + "," + Rt(7, 9, 19, 21))); if (on) o.Add(E(m + ".tk", m + ".bx", Tx("x", 10, "0.08 0.05 0.03 1", "MiddleCenter") + "," + Full())); }
        }
        static void AaIcon(List<string> o, string name, string parent, float x, string cmd, string png, string color)
        {
            o.Add(E(name, parent, AaPng(AaCap, AaBg) + "," + Rt(x, 3, x + 24, 27))); o.Add(E(name + ".b", name, Bt(cmd, "0 0 0 0") + "," + Full()));
            o.Add(E(name + ".i", name + ".b", "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + color + "\",\"png\":\"__PNG_" + png + "__\"}," + Rt(5.33f, 5.33f, 18.67f, 18.67f)));
        }
        static string AaStatusColor(string s) { return s == "FREE" ? "0.553 0.651 0.322" : s == "VIP" ? "0.851 0.706 0.38" : s == "OVERDUE" ? "0.749 0.278 0.212" : s == "BUILDING" ? "0.5 0.565 0.592" : s == "RENTED" ? "0.808 0.376 0.208" : "0.45 0.427 0.39"; }

        void AaFooter(List<string> o, ApsView s, int count)
        {
            AptDoor last; apsData.Doors.TryGetValue(s.Last, out last);
            var t = count + " door" + (count == 1 ? "" : "s") + (s.Sel.Count > 0 ? "   -   " + s.Sel.Count + " selected" : "");
            if (last != null)
            {
                var a = AptOfDoor(last);
                t += "   -   LAST CLICKED: #" + last.Id + " " + last.Label + " (" + Status(last) + (a != null ? ", " + a.OwnerName + ", paid " + (a.PaidUntil > Now() ? Dur(a.PaidUntil - Now()) : "-" + Dur(Now() - a.PaidUntil)) + ", " + Money(a.TotalPaid) + " in total" : "") + ")";
            }
            o.Add(E(AaL + ".ft", AaFrame, Tx(t, 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(16, 520, 725.33f, 544)));
        }

        static readonly string[][] AaActs = {
            new[] { "selall", "Select everything in the list" }, new[] { "selnone", "Clear the selection" },
            new[] { "bulk enable", "Enable / disable selected" }, new[] { "bulk gift", "Give selected renters +1 day" },
            new[] { "bulk rent", "Set RENT PER DAY on selected" }, new[] { "bulk evict", "Evict selected renters" },
            new[] { "rules", "Open the DOORS rules for selected" }, new[] { "goto", "Teleport to the last clicked door" },
            new[] { "adddoor", "Add the map door I look at" }, new[] { "reload", "Reload design files" }, new[] { "homes", "NPC home on / off (edited door)" },
            new[] { "backups", "Backups of removed rooms" } };
        void AaActions(List<string> o, ApsView s)
        {
            const string n = AaL + ".ac"; float x0 = 485, x1 = 725.33f;
            if (s.Backups) { AaBackups(o, s); return; }
            float h = 30 + AaActs.Length * 26 + 8;
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 140, x1 + 2, 140 + h + 2)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 138, x1, 138 + h)));
            o.Add(E(n + ".hi", n, Img("1 1 1 0.07") + "," + Rt(6, 0, x1 - x0 - 6, 1)));
            o.Add(E(n + ".t", n, Tx(s.Sel.Count > 0 ? s.Sel.Count + " SELECTED" : "NOTHING SELECTED: TURN ON SELECT", 9, s.Sel.Count > 0 ? PmAcc : PmDim) + "," + Rt(12, 8, 230, 24)));
            for (int i = 0; i < AaActs.Length; i++)
            {
                var a = AaActs[i]; float y = 30 + i * 26; bool armed = s.ArmWhat == "bulk" + a[0].Replace("bulk ", "") && Now() - s.ArmAt <= 5;
                var label = armed ? "SURE? CLICK AGAIN" : a[1];
                if (a[0] == "backups") label += "  (" + apsData.Backups.Count(b => !b.Done) + " open)";
                AaBtn(o, n + ".b" + i, n, 8, y, x1 - x0 - 8, y + 24, "bcp.c aps admin " + a[0], armed ? PmRed : AaBg, "", 10, PmText);
                o.Add(E(n + ".b" + i + ".l", n + ".b" + i, Tx(label, 10, armed ? PmText : PmText) + "," + Rt(10, 0, 220, 24)));
            }
        }
        void AaBackups(List<string> o, ApsView s)
        {
            const string n = AaL + ".bk"; float x0 = 300, x1 = 725.33f;
            var list = apsData.Backups.OrderByDescending(b => b.At).ToList(); float rh = 52, ch = Math.Max(340, list.Count * rh + 4);
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 140, x1 + 2, 518)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 138, x1, 516)));
            o.Add(E(n + ".t", n, Tx("BACKUPS OF DELETED / RELOADED ROOMS", 10, PmText) + "," + Rt(12, 6, 300, 26)));
            AaBtn(o, n + ".back", n, x1 - x0 - 70, 6, x1 - x0 - 8, 26, "bcp.c aps admin backups", PmBtn, "BACK", 9, PmText);
            o.Add(E(n + ".sv", n, Img("0 0 0 0.2") + "," + PmScroll(ch) + "," + Rt(6, 32, x1 - x0 - 6, 372)));
            if (list.Count == 0) o.Add(E(n + ".sv.none", n + ".sv", Tx("Nothing saved yet. DELETE and RELOAD save what was inside here.", 10, PmDim, "MiddleCenter") + "," + Rt(0, 10, 400, 40)));
            for (int i = 0; i < list.Count; i++)
            {
                var b = list[i]; var r = n + ".sv.r" + b.Id; float y = 2 + i * rh;
                o.Add(E(r, n + ".sv", Img(i % 2 == 0 ? AaRowA : AaRowB) + "," + Rt(2, y, 404, y + rh - 4)));
                o.Add(E(r + ".a", r, Img(b.Done ? "1 1 1 0.1" : b.Why == "deleted" ? PmRed : PmAcc) + "," + Rt(0, 0, 3, rh - 4)));
                float tw = b.Done || b.Items.Count == 0 ? 324 : 256;
                o.Add(E(r + ".l", r, Tx(Up(b.Why) + "  " + b.Label + "  (#" + b.Door + ")  -  " + (b.OwnerName == "" ? "no renter" : b.OwnerName), 10, b.Done ? PmDim : PmText) + "," + Rt(10, 2, tw, 17)));
                o.Add(E(r + ".s", r, Tx(Date(b.At) + "  -  " + b.ItemCount + " items, " + b.Things + " things" + (b.Done ? "  -  " + (b.Why == "reload" && b.Note.EndsWith("OK") ? "all back" : "handed out") : ""), 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(10, 17, tw, 31)));
                if (b.Note != "") o.Add(E(r + ".n", r, Tx(b.Note, 8, b.Note.EndsWith("OK") ? PmGood : AaGold, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(10, 31, tw, 45)));
                if (b.Done || b.Items.Count == 0) { AaBtn(o, r + ".x", r, 330, 12, 396, 36, "bcp.c aps admin bk " + b.Id + " drop", PmBtn, "DROP", 9, PmDim); continue; }
                AaBtn(o, r + ".me", r, 262, 6, 328, 22, "bcp.c aps admin bk " + b.Id + " me", PmBtn, "GIVE TO ME", 8, PmText);
                if (b.Owner != 0) AaBtn(o, r + ".lk", r, 262, 26, 328, 42, "bcp.c aps admin bk " + b.Id + " locker", PmBtn, "OWNER LOCKER", 8, PmText);
                AaBtn(o, r + ".x", r, 332, 6, 396, 42, "bcp.c aps admin bk " + b.Id + " drop", AaBg, (s.ArmWhat == "bk" + b.Id && Now() - s.ArmAt <= 5) ? "SURE?" : "DROP", 9, PmText);
            }
        }

        // the top rent payer: CUI has no hover, so a click on the stat opens this card and a second click closes it
        void AaProfile(List<string> o, BasePlayer p)
        {
            const string n = AaL + ".pf"; float x0 = 744, x1 = 984;
            var top = apsData.WipePaid.OrderByDescending(x => x.Value).Take(5).ToList();
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 106, x1 + 2, 326)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 104, x1, 324)));
            o.Add(E(n + ".hi", n, Img("1 1 1 0.07") + "," + Rt(6, 0, 234, 1)));
            o.Add(E(n + ".a", n, Img(AaGold) + "," + Rt(0, 10, 3, 46)));
            if (top.Count == 0) { o.Add(E(n + ".no", n, Tx("No rent paid since the wipe yet.", 11, PmDim, "MiddleCenter") + "," + Rt(0, 0, 240, 220))); return; }
            var id = top[0].Key; var apt = AptOf(id); var on = BasePlayer.FindByID(id) != null; int times; apsData.WipeTimes.TryGetValue(id, out times);
            o.Add(E(n + ".k", n, Tx("TOP RENT PAYER SINCE WIPE", 9, PmDim) + "," + Rt(12, 8, 230, 20)));
            o.Add(E(n + ".nm", n, Tx(WipeName(id), 15, PmText) + "," + Rt(12, 20, 200, 40)));
            o.Add(E(n + ".dot", n, Img(on ? PmGood : "1 1 1 0.15") + "," + Rt(218, 27, 226, 35)));
            o.Add(E(n + ".v", n, Tx(Money(top[0].Value) + "  in " + times + " payment" + (times == 1 ? "" : "s") + "  -  " + (on ? "online" : "offline"), 10, AaGold) + "," + Rt(12, 40, 230, 54)));
            o.Add(E(n + ".ap", n, Tx(apt != null ? "Rents " + DoorOf(apt).Label + ", paid " + (apt.PaidUntil > Now() ? Dur(apt.PaidUntil - Now()) : "OVERDUE") : "No apartment right now", 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 54, 230, 68)));
            o.Add(E(n + ".sb", n, Img(PmBox) + "," + Rt(12, 74, 228, 96)));
            o.Add(E(n + ".si", n + ".sb", "{\"type\":\"UnityEngine.UI.InputField\",\"text\":\"" + id + "\",\"fontSize\":11,\"font\":\"droidsansmono.ttf\",\"align\":\"MiddleCenter\",\"color\":\"0.906 0.878 0.82 1\",\"readOnly\":true,\"characterLimit\":20,\"lineType\":\"SingleLine\",\"needsKeyboard\":true}," + Full()));
            AaBtn(o, n + ".cp", n, 12, 100, 228, 120, "bcp.c aps admin copyid " + id, PmAcc, "COPY STEAM64 ID", 10, "0.08 0.05 0.03 1");
            o.Add(E(n + ".tt", n, Tx("TOP 5", 9, PmDim) + "," + Rt(12, 126, 230, 138)));
            for (int i = 0; i < top.Count; i++)
            {
                float y = 140 + i * 15;
                o.Add(E(n + ".t" + i, n, Tx((i + 1) + ".  " + WipeName(top[i].Key), 10, i == 0 ? PmText : PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, y, 160, y + 15)));
                o.Add(E(n + ".tv" + i, n, Tx(Money(top[i].Value), 10, AaGold, "MiddleRight") + "," + Rt(160, y, 228, y + 15)));
            }
        }

        // ---------- right column: EDIT (the exported create / map door cards), LAYOUT (2D room plan), RULES (admin rule buttons)
        void AaSide(List<string> o, View v, ApsView s)
        {
            string[][] tabs = { new[] { "edit", "EDIT" }, new[] { "layout", "LAYOUT" }, new[] { "rules", "RULES" }, new[] { "city", "CITY" } }; float x = 736;
            foreach (var tb in tabs) { bool on = s.Side == tb[0]; AaBtn(o, AaL + ".tab" + tb[0], AaFrame, x, 110, x + 59, 136, "bcp.c aps admin side " + tb[0], on ? PmAcc : AaBg, tb[1], 10, on ? AaOnText : PmText); x += 63; }
            if (s.Side == "edit")
            {
                // the map door card: NEW / RELOAD / NPC come from the export, the rest is drawn here
                AaBtn(o, AaL + ".mp", AaFrame, 810, 450, 866, 476, "bcp.c aps select", AaBg, "PICK", 9, PmText);
                AaBtn(o, AaL + ".ma", AaFrame, 870, 450, 918, 476, "bcp.c aps select all", AaBg, "ALL", 9, PmText);
                AaBtn(o, AaL + ".md", AaFrame, 922, 450, 973.33f, 476, "bcp.c aps select done", AaBg, "DONE", 9, PmGood);
                AaBtn(o, AaL + ".mw", AaFrame, 890, 482, 973.33f, 508, "bcp.c aps doors", AaBg, "DOOR RULES", 9, PmText);
                AaBtn(o, AaL + ".mn", AaFrame, 746.67f, 514, 826, 540, "bcp.c aps select near 30", AaBg, "NEAR 30 M", 9, PmText);
                AaBtn(o, AaL + ".ml", AaFrame, 830, 514, 900, 540, "bcp.c aps admin fixlocks", AaBg, s.Sel.Count > 1 ? "LOCK x" + s.Sel.Count : "FIX LOCK", 9, PmText);
                AaBtn(o, AaL + ".mt", AaFrame, 904, 514, 973.33f, 540, "bcp.c aps admin goto", AaBg, "TP DOOR", 9, PmText);
                return;
            }
            v.Hidden("jxaadd").Hidden("7p8yld");
            o.Add(E(AaL + ".sd", AaFrame, AaPng("shape-lk4gxr1u6bgxb.png", "0.122 0.125 0.129 1") + "," + Rt(736, 140, 984, 544)));
            if (s.Side == "layout") AaLayout(o, s); else if (s.Side == "city") AaCity(o, s); else AaRules(o, s);
        }

        // the room seen from above: foundations, the gate to the street (south), bought exits (north), the airlock and built pieces
        void AaLayout(List<string> o, ApsView s)
        {
            const string n = AaL + ".sd";
            AptDoor d; apsData.Doors.TryGetValue(s.Last, out d);
            if (d == null) { o.Add(E(n + ".no", n, Tx("Click a door in the list\nto see its room from above.", 11, PmDim, "MiddleCenter") + "," + Rt(10, 0, 238, 404))); return; }
            var a = AptOfDoor(d); var size = a != null ? a.Size : DefaultSize(d.Type); int w = SizeW(size), floors = SizeFloors(size), gx = w / 2;
            s.Floor = Mathf.Clamp(s.Floor, 1, floors);
            o.Add(E(n + ".t", n, Tx("#" + d.Id + "  " + Up(d.Label), 13, PmText) + "," + Rt(12, 8, 236, 26)));
            o.Add(E(n + ".s", n, Tx(SizeName(size) + "  " + w + "x" + w + ", " + floors + " floor" + (floors > 1 ? "s" : "") + (a != null ? "  -  " + a.OwnerName + "  -  sky slot " + a.Slot : "  -  free: the room it gets"), 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 25, 236, 39)));
            for (int f = 1; f <= floors; f++) AaBtn(o, n + ".fl" + f, n, 12 + (f - 1) * 48, 44, 56 + (f - 1) * 48, 62, "bcp.c aps admin floor " + f, f == s.Floor ? PmAcc : AaBg, "FLOOR " + f, 8, f == s.Floor ? AaOnText : PmText);
            // grid: north at the top, the street gate at the bottom
            float g = 200f / w, gx0 = 24, gy0 = 74;
            o.Add(E(n + ".g", n, Img("0.06 0.058 0.054 1") + "," + Rt(gx0 - 4, gy0 - 4, gx0 + 204, gy0 + 204)));
            var pieces = a != null ? a.Pieces.Where(bp => bp.F == s.Floor).ToList() : new List<BPiece>();
            for (int cx = 0; cx < w; cx++)
                for (int row = 0; row < w; row++)
                {
                    int z = w - 1 - row; bool air = s.Floor == 1 && cx == gx && z == 0;
                    float px = gx0 + cx * g, py = gy0 + row * g;
                    o.Add(E(n + ".c" + cx + "_" + row, n, Img(air ? "0.808 0.376 0.208 0.35" : "0.2 0.19 0.175 1") + "," + Rt(px + 1, py + 1, px + g - 1, py + g - 1)));
                }
            foreach (var bp in pieces)
            {
                if (bp.X < 0 || bp.X >= w || bp.Y < 0 || bp.Y >= w) continue;
                float px = gx0 + bp.X * g, py = gy0 + bp.Y * g; var col = bp.Tier == "wood" ? "0.55 0.4 0.25 1" : bp.Tier == "metal" ? "0.45 0.47 0.5 1" : bp.Tier == "hqm" ? "0.4 0.5 0.62 1" : "0.62 0.6 0.56 1";
                o.Add(E(n + ".p" + bp.X + "_" + bp.Y + "_" + bp.Rot, n, Img(col) + "," + Rt(px + g * 0.25f, py + g * 0.25f, px + g * 0.75f, py + g * 0.75f)));
                o.Add(E(n + ".p" + bp.X + "_" + bp.Y + "_" + bp.Rot + ".t", n + ".p" + bp.X + "_" + bp.Y + "_" + bp.Rot, Tx(Up(bp.Piece.Length > 0 ? bp.Piece.Substring(0, 1) : "?"), 8, "0.08 0.07 0.06 1", "MiddleCenter") + "," + Full()));
            }
            if (s.Floor == 1)
            {
                float bx = gx0 + gx * g;
                o.Add(E(n + ".gate", n, Img(PmAcc) + "," + Rt(bx + 2, gy0 + 200, bx + g - 2, gy0 + 205)));
                o.Add(E(n + ".gt", n, Tx("GATE", 8, PmAcc, "MiddleCenter") + "," + Rt(bx - 20, gy0 + 206, bx + g + 20, gy0 + 218)));
                int exits = a != null ? a.Exits : 0;
                for (int i = 0, k = 0; i < w && k < exits; i++) { if (i == gx) continue; k++; float ex = gx0 + i * g; o.Add(E(n + ".ex" + i, n, Img(AaGold) + "," + Rt(ex + 2, gy0 - 5, ex + g - 2, gy0))); }
            }
            // legend + numbers
            float ly = 302; string[][] leg = { new[] { PmAcc, "Gate to the street door" }, new[] { AaGold, "Emergency exit" }, new[] { "0.808 0.376 0.208 0.35", "Airlock (nothing can be placed)" }, new[] { "0.62 0.6 0.56 1", "Built piece (letter = kind)" } };
            for (int i = 0; i < leg.Length; i++) { o.Add(E(n + ".lg" + i, n, Img(leg[i][0]) + "," + Rt(14, ly + i * 15 + 4, 22, ly + i * 15 + 12))); o.Add(E(n + ".lt" + i, n, Tx(leg[i][1], 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(28, ly + i * 15, 236, ly + i * 15 + 16))); }
            o.Add(E(n + ".nb", n, Tx(a != null ? a.Pieces.Count + " pieces built  -  " + a.Exits + " exits  -  " + (a.Furnished ? "furnished" : "not furnished") : "Nobody rents it", 9, PmText, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 362, 236, 376)));
            AaBtn(o, n + ".ti", n, 12, 380, 122, 398, "bcp.c aps admin tpin", a != null ? AaBg : AaOff, "TP INSIDE", 9, a != null ? PmText : "1 1 1 0.25");
            AaBtn(o, n + ".ts", n, 126, 380, 236, 398, "bcp.c aps admin goto", AaBg, "TP TO STREET DOOR", 9, PmText);
        }

        // admin-only rules: server-wide apartment settings, then the door rules of the selected doors (or the last clicked one)
        static readonly string[] AaGlobal = {
            "DoorRentCell|Rent: starter cell ($/day)|60,80,100,120,150,200,250", "DoorRentApartment|Rent: loft ($/day)|120,160,200,240,300,400",
            "DoorRentVip|Rent: penthouse ($/day)|200,300,400,500,750,1000", "VipDiscountPct|VIP discount (%)|0,5,10,15,20,25,50",
            "MaxDaysAhead|Pay ahead up to (days)|1,3,5,7,14,30", "GraceHours|Hours to pay before eviction|6,12,24,48,72",
            "WarnHours|Warn renters before due (h)|1,3,6,12,24", "KeysMax|Keys per apartment|1,2,3,4,6,8,10",
            "LockerDays|Storage locker keeps things (days)|1,2,3,5,7,14", "ExitRentPerDay|Emergency exit rent ($/day)|0,10,25,50,100",
            "MaxExits|Emergency exits per room|0,1,2,3,4", "FurnishPrice|Furnishing price ($)|0,250,500,1000,2000",
            "AirlockLoiterSeconds|Airlock loiter time (s)|15,30,60,120,300" };
        List<AptDoor> AaTargets(ApsView s) { var ids = s.Sel.Count > 0 ? s.Sel.ToList() : new List<int> { s.Last }; return ids.Select(id => { AptDoor d; apsData.Doors.TryGetValue(id, out d); return d; }).Where(d => d != null).ToList(); }
        void AaRules(List<string> o, ApsView s)
        {
            const string n = AaL + ".sd"; var ts = AaTargets(s); var rules = DoorRules.Where(r => r.Kind != "text" && ts.Any(d => RuleFits(r, d))).ToList();
            const float rh = 24; float y = 4; int rows = AaGlobal.Length + 2 + (ts.Count > 0 ? rules.Count + 12 : 1);
            o.Add(E(n + ".l", n, Img("0 0 0 0") + "," + PmScroll(Math.Max(384, rows * rh + 30)) + "," + Rt(6, 10, 242, 394)));
            Action<string, string> head = (id, text) => { o.Add(E(n + ".l." + id, n + ".l", Tx(text, 9, PmAcc) + "," + Rt(6, y + 6, 226, y + rh))); y += rh; };
            Action<string, string, string, string, bool> row = (id, label, val, cmd, on) =>
            {
                o.Add(E(n + ".l." + id, n + ".l", Tx(label, 9, PmText, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(6, y, 150, y + rh - 2)));
                AaBtn(o, n + ".l." + id + ".v", n + ".l", 152, y + 2, 226, y + rh - 4, cmd, on ? PmAcc : AaBg, val, 9, on ? AaOnText : PmText); y += rh;
            };
            Action global = () =>
            {
                head("hg", "ALL APARTMENTS (server)");
                row("houses", "Default houses (map doors 250 m)", cfg.DefaultHouses ? "ON" : "OFF", "bcp.c aps admin houses toggle", cfg.DefaultHouses);
                foreach (var g in AaGlobal) { var f = g.Split('|'); var fi = typeof(Cfg).GetField(f[0]); if (fi == null) continue; row("g" + f[0], f[1], fi.GetValue(cfg).ToString(), "bcp.c aps admin grule " + f[0], false); }
            };
            if (ts.Count == 0) { head("hd", "CLICK OR SELECT DOORS FOR DOOR RULES"); global(); return; }
            // door type profile: what the door is (rented doors keep theirs until evicted)
            head("ht", "DOOR TYPE" + (ts.Count > 1 ? "  (" + ts.Count + " doors)" : ""));
            string[][] cats = { new[] { "apartment", "APARTMENT" }, new[] { "business", "SHOP" }, new[] { "public", "PUBLIC" } };
            for (int i = 0; i < cats.Length; i++) { bool on = ts.All(d => d.Cat == cats[i][0]); AaBtn(o, n + ".l.cat" + i, n + ".l", 6 + i * 74, y + 2, 76 + i * 74, y + rh - 4, "bcp.c aps admin dcat " + cats[i][0], on ? PmAcc : AaBg, cats[i][1], 9, on ? AaOnText : PmText); }
            y += rh;
            if (ts.Any(d => d.Cat != "apartment"))
            {
                var sp = ts.Count(d => AaInSpot(d) != null);
                row("inspot", "Inside spot (E takes them here): " + sp + "/" + ts.Count + " set", "SET HERE", "bcp.c aps admin inspot", false);
            }
            AaVenueRows(o, s, ts, t => head("hv", t), row);
            head("hd", (ts.Count == 1 ? "DOOR #" + ts[0].Id + " " + Up(ts[0].Label) : ts.Count + " SELECTED DOORS") + "  (click = next value)");
            foreach (var r in rules)
            {
                var vals = ts.Where(d => RuleFits(r, d)).Select(d => RuleGet(d, r.Key)).Distinct().ToList(); if (vals.Count == 0) continue;
                var val = vals.Count > 1 ? "MIXED" : r.Kind == "bool" ? Up(vals[0]) : vals[0];
                row("r" + r.Key, r.Label, val, "bcp.c aps admin drule " + r.Key, vals.Count == 1 && vals[0] == "on");
            }
            global();
        }
        void AaGlobalRule(BasePlayer p, string key)
        {
            var g = AaGlobal.FirstOrDefault(x => x.StartsWith(key + "|")); var fi = typeof(Cfg).GetField(key); if (g == null || fi == null) return;
            var opts = g.Split('|')[2].Split(',').Select(int.Parse).ToArray(); int cur = (int)fi.GetValue(cfg);
            var next = opts.FirstOrDefault(x => x > cur); if (next == 0 && !opts.Contains(0) || next <= cur) next = opts[0];
            fi.SetValue(cfg, next); SaveConfig(); Log("aps", p.displayName + " set " + key + " to " + next);
        }
        // the same cycling as the DOORS window's rule list, on the selected doors
        void AaDoorRule(BasePlayer p, ApsView s, string key)
        {
            var r = DoorRules.FirstOrDefault(x => x.Key == key); if (r == null || r.Kind == "text") return; int n = 0;
            foreach (var d in AaTargets(s).Where(d => RuleFits(r, d)))
            {
                var cur = RuleGet(d, r.Key); string nv = cur;
                if (r.Kind == "bool") nv = cur == "on" ? "off" : "on";
                else if (r.Opts.Length > 0) { var i = Array.IndexOf(r.Opts, cur); nv = r.Opts[(i + 1) % r.Opts.Length]; }
                RuleSet(d, r.Key, nv); DoorApply(d); n++;
            }
            Log("aps", p.displayName + " set " + key + " on " + n + " door(s)");
        }


        // ---------- CITY tab: server-wide rent controls (sliders = clickable segments), live numbers and one-click events
        bool Happy() { return apsData.HappyUntil > Now(); }
        void AaCity(List<string> o, ApsView s)
        {
            const string n = AaL + ".sd"; float y = 10; long now = Now();
            var apts = apsData.Apts.Values.Where(a => !a.Venue).ToList(); int over = apts.Count(a => a.Overdue > 0), free = apsData.Doors.Values.Count(d => d.Enabled && !d.NpcHome && d.Apt == 0);
            long day = apts.Sum(a => (long)RentFor(a));
            o.Add(E(n + ".hd", n, Tx("CITY RENT CONTROL", 12, PmText) + "," + Rt(12, y, 236, y + 18))); y += 20;
            o.Add(E(n + ".nm", n, Tx(apts.Count + " renters  -  " + over + " overdue  -  " + free + " free  -  " + Money(day) + " / day", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, y, 236, y + 14))); y += 20;
            Action<string, string, string, int[], int> slider = (id, label, key, opts, cur) =>
            {
                o.Add(E(n + "." + id, n, Tx(label, 9, PmText, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, y, 236, y + 14))); y += 15;
                float w = 224f / opts.Length;
                for (int i = 0; i < opts.Length; i++)
                {
                    bool fill = opts[i] <= cur, at = opts[i] == cur; float x0 = 12 + i * w;
                    o.Add(E(n + "." + id + i, n, Bt("bcp.c aps admin city " + key + " " + opts[i], fill ? (at ? PmAcc : "0.808 0.376 0.208 0.45") : AaBg) + "," + Rt(x0 + 1, y, x0 + w - 1, y + 16)));
                    if (at || i == 0 || i == opts.Length - 1) o.Add(E(n + "." + id + i + ".t", n + "." + id + i, Tx(opts[i].ToString(), 8, at ? AaOnText : PmDim, "MiddleCenter") + "," + Full()));
                }
                y += 22;
            };
            Action<string, string, string, bool, string> toggle = (id, label, cmd, on, txt) =>
            {
                o.Add(E(n + "." + id, n, Tx(label, 9, PmText, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, y, 160, y + 20)));
                AaBtn(o, n + "." + id + ".b", n, 162, y + 1, 236, y + 19, cmd, on ? PmAcc : AaBg, txt, 9, on ? AaOnText : PmText); y += 24;
            };
            slider("sc", "Rent price, every door (% of normal)", "scale", new[] { 25, 50, 75, 100, 125, 150, 175, 200, 250, 300 }, cfg.RentScalePct);
            slider("hp", "Happy hour discount (%)", "hpct", new[] { 10, 20, 30, 40, 50, 60, 70, 80, 90 }, cfg.HappyPct);
            slider("hm", "Happy hour length (min)", "hmin", new[] { 15, 30, 60, 90, 120, 180, 240 }, cfg.HappyMinutes);
            bool hh = Happy();
            toggle("hh", hh ? "Happy hour: " + ((apsData.HappyUntil - now) / 60 + 1) + " min left" : "Happy hour (tells everyone)", "bcp.c aps admin city happy", hh, hh ? "STOP" : "START");
            toggle("fz", "Rent freeze (nobody's time runs out)", "bcp.c aps admin city freeze", cfg.RentFreeze, cfg.RentFreeze ? "FROZEN" : "OFF");
            toggle("ae", "Auto evict after " + cfg.GraceHours + " h overdue", "bcp.c aps admin city autoevict", cfg.AutoEvict, cfg.AutoEvict ? "ON" : "OFF");
            y += 4; o.Add(E(n + ".ev", n, Tx("ONE CLICK", 9, PmAcc) + "," + Rt(12, y, 236, y + 14))); y += 16;
            AaBtn(o, n + ".am", n, 12, y, 122, y + 20, "bcp.c aps admin city amnesty", AaBg, "AMNESTY (" + over + ")", 9, PmText);
            AaBtn(o, n + ".gf", n, 126, y, 236, y + 20, "bcp.c aps admin city gift", AaBg, "+1 DAY FOR ALL", 9, PmText); y += 24;
            AaBtn(o, n + ".ad", n, 12, y, 122, y + 20, "bcp.c aps admin city advert", AaBg, "ADVERTISE FREE", 9, PmText);
            bool armed = AaArmed(s, "cityevict");
            AaBtn(o, n + ".eo", n, 126, y, 236, y + 20, "bcp.c aps admin city evict", armed ? AaDanger : AaBg, armed ? "CLICK AGAIN" : "EVICT OVERDUE", 9, armed ? AaOnText : AaDanger);
        }
        bool AaCityCmd(BasePlayer p, ApsView s, string[] a)
        {
            var now = Now(); var what = Arg(a, 1);
            Action<string> all = m => { foreach (var x in BasePlayer.activePlayerList) x.ChatMessage("<color=#f5c518>[CITY] " + m + "</color>"); };
            switch (what)
            {
                case "scale": cfg.RentScalePct = Mathf.Clamp(ArgInt(a, 2, 100), 10, 500); break;
                case "hpct": cfg.HappyPct = Mathf.Clamp(ArgInt(a, 2, 50), 0, 90); break;
                case "hmin": cfg.HappyMinutes = Mathf.Clamp(ArgInt(a, 2, 60), 5, 1440); break;
                case "happy":
                    if (Happy()) { apsData.HappyUntil = 0; all("Rent happy hour is over."); }
                    else { apsData.HappyUntil = now + cfg.HappyMinutes * 60L; all("RENT HAPPY HOUR: " + cfg.HappyPct + "% off all apartment rent for " + cfg.HappyMinutes + " min. /aps"); }
                    break;
                case "freeze": cfg.RentFreeze = !cfg.RentFreeze; all(cfg.RentFreeze ? "Rent is frozen: nobody's paid time runs out for now." : "Rent runs again."); break;
                case "autoevict": cfg.AutoEvict = !cfg.AutoEvict; break;
                case "amnesty":
                {
                    int k = 0; foreach (var x in apsData.Apts.Values.Where(x => x.Overdue > 0)) { x.Overdue = 0; x.PaidUntil = now + cfg.GraceHours * 3600L; AptLog(x, "Amnesty: " + cfg.GraceHours + " h to pay"); k++; }
                    if (k > 0) all("Rent amnesty: " + k + " late renter(s) got " + cfg.GraceHours + " h more."); Msg(p, k + " overdue renter(s) cleared."); break;
                }
                case "gift":
                {
                    foreach (var x in apsData.Apts.Values) { x.PaidUntil = Math.Max(x.PaidUntil, now) + 86400; x.Overdue = 0; AptLog(x, "Admin gave everyone +1 day"); }
                    all("Every renter got a free day of rent."); break;
                }
                case "advert":
                {
                    var fr = apsData.Doors.Values.Where(d => d.Enabled && !d.NpcHome && d.Apt == 0 && d.Cat != "public").ToList();
                    if (fr.Count == 0) { Msg(p, "No free doors to advertise."); return false; }
                    all(fr.Count + " apartment(s) free to rent from " + Money(fr.Min(d => DoorRent(d) * cfg.RentScalePct / 100)) + " / day. Find a door and type /aps."); return false;
                }
                case "evict":
                {
                    if (!AaArm(s, "cityevict")) return true;
                    var ls = apsData.Apts.Values.Where(x => x.Overdue > 0).ToList(); foreach (var x in ls) Evict(x, "evicted by an admin (overdue)");
                    Msg(p, ls.Count + " overdue renter(s) evicted."); break;
                }
                default: return true;
            }
            SaveConfig(); Log("aps", p.displayName + " city " + what + " " + Arg(a, 2)); return true;
        }

        // ---------- door rule "tpin": E on the door teleports to its inside spot (e.g. a restaurant shift), only in opening hours,
        // with "once" only once per 24 h per player. Outside the hours E does nothing at all.
        Vector3? AaInSpot(AptDoor d) { var v = RuleGet(d, "in").Split(' '); float x, y, z; return v.Length == 3 && float.TryParse(v[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) && float.TryParse(v[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) && float.TryParse(v[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z) ? new Vector3(x, y, z) : (Vector3?)null; }
        bool AaTryEnter(BasePlayer p)
        {
            var e = LookAt(p, 3f) as global::Door; int id; AptDoor d;
            if (e == null || e.net == null || !doorByNet.TryGetValue(e.net.ID.Value, out id) || !apsData.Doors.TryGetValue(id, out d) || d.Cat == "apartment" || !RB(d, "tpin")) return false;
            bool admin = IsAdmin(p);
            if (!admin && RB(d, "hours") && !InHours(d)) return true;   // closed: E does nothing
            var ven = VenueOf(d); var spot = AaInSpot(d) ?? (ven != null && ven.Shell.Count > 0 ? InsideSpot(ven) : (Vector3?)null); if (spot == null) { if (admin) Msg(p, d.Label + " has no room or inside spot: APARTMENTS ADMIN > RULES > BUILD room or SET INSIDE SPOT."); return true; }
            var key = p.userID + ":" + d.Id; long t; var now = Now();
            if (!admin && RB(d, "once") && apsData.Shift.TryGetValue(key, out t) && now - t < 86400) { Msg(p, "You already had your shift at " + d.Label + " today. Again in " + ((86400 - (now - t)) / 3600 + 1) + " h."); return true; }
            var why = DoorDeny(p, d); if (why != null && why != "FREE") { DoorRefused(p, d, why); return true; }
            apsData.Shift[key] = now; DoorAllowed(p, d); Teleport(p, spot.Value);
            if (apsData.Shift.Count > 5000) foreach (var k in apsData.Shift.Where(x => now - x.Value > 86400).Select(x => x.Key).ToList()) apsData.Shift.Remove(k);
            return true;
        }

        // ---------- door rule "pickable": E on a city door you can't open, with a lockpick, starts the lockpick minigame
        bool AaTryPick(BasePlayer p)
        {
            var e = LookAt(p, 3f) as global::Door; int id; AptDoor d;
            if (e == null || e.net == null || !doorByNet.TryGetValue(e.net.ID.Value, out id) || !apsData.Doors.TryGetValue(id, out d) || !RB(d, "pickable")) return false;
            var apt = AptOfDoor(d); if (picks.ContainsKey(p.userID) || (apt != null && CanEnter(apt, p.userID)) || (d.Owner != 0 && (d.Owner == p.userID || d.Keys.Contains(p.userID)))) return false;
            if (PicksLeft(p) == 0) { Msg(p, "This lock can be picked, but you have no lockpick."); return true; }
            var spot = new PropSpot { Net = e.net.ID.Value, Where = d.Label, X = d.X, Y = d.Y, Z = d.Z };
            PickStart(p, spot, new PropDef { Id = "citydoor", Name = d.Label, Level = Mathf.Clamp(RI(d, "picklevel"), 1, 3), HoldSeconds = 40, CooldownMin = 0 });
            if (RB(d, "pickalarm")) { var o = BasePlayer.FindByID(apt != null ? apt.Owner : d.Owner); if (o != null && o != p) Msg(o, "Someone is picking the lock of " + d.Label + "!"); }
            return true;
        }
        void AaPicked(BasePlayer p, PropSpot s)
        {
            int id; AptDoor d; if (!doorByNet.TryGetValue(s.Net, out id) || !apsData.Doors.TryGetValue(id, out d)) return;
            var apt = AptOfDoor(d); Log("aps", p.displayName + " picked the lock of " + d.Label);
            if (apt != null && RB(d, "pickin") && apt.Shell.Count > 0) { AptLog(apt, p.displayName + " picked the lock"); Teleport(p, InsideSpot(apt)); return; }
            global::Door e; if (doorEnt.TryGetValue(d.Id, out e) && e != null && !e.IsDestroyed && apt == null) { e.SetOpen(true); timer.Once(5f, () => { if (e != null && !e.IsDestroyed) e.SetOpen(false); }); }
            Msg(p, "Click. The lock of " + d.Label + " gives.");
        }

        // /apsadmin, /aps admin and the /bca APS card open this window (DOORS rules: /doors or ACTIONS > rules); popups start closed
        void AaOpen(BasePlayer p) { var s = AV(p); s.Acts = s.Backups = s.Profile = false; CuiHelper.DestroyUi(p, "bcp.doors"); Open(p, "aps_admin"); }

        // ---------- commands (from ApsAdmin): true = redraw the window, false = handled (no redraw), null = unknown
        bool? ApsAdminMore(BasePlayer p, ApsView s, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "acts": s.Acts = !s.Acts; s.Backups = false; return true;
                case "filter":
                {
                    int i = Math.Max(0, Array.FindIndex(AaFilters, x => x[0] == s.AdminFilter)), n = AaFilters.Length;
                    s.AdminFilter = Arg(a, 1) == "next" ? AaFilters[(i + 1) % n][0] : Arg(a, 1) == "prev" ? AaFilters[(i + n - 1) % n][0] : Arg(a, 1, "all");
                    s.Shown = 80; return true;
                }
                case "sort": { var k = Arg(a, 1, "id"); if (s.Sort == k) s.Desc = !s.Desc; else { s.Sort = k; s.Desc = k == "paid" ? false : k == "rent"; } return true; }
                case "side": s.Side = Arg(a, 1, "edit"); return true;
                case "fixlocks":
                {
                    // with doors picked in the list (or one door open on the right): move the lock of all of them at once
                    var pick = s.Sel.Where(id => apsData.Doors.ContainsKey(id)).ToList(); if (pick.Count == 0 && apsData.Doors.ContainsKey(s.AdminSel)) pick.Add(s.AdminSel);
                    if (pick.Count > 0) { var u = DU(p); u.Sel = new HashSet<int>(pick); u.Focus = pick[0]; PlaceStart(p, apsData.Doors[pick[0]], true); return false; }
                }
                { int k = 0; foreach (var d in apsData.Doors.Values) { DoorApply(d); k++; } Msg(p, "Locks and rules put back on " + k + " door(s)."); return false; }
                case "city": return AaCityCmd(p, s, a);
                case "venue": return AaVenueCmd(p, s, Arg(a, 1));
                case "inspot":
                {
                    var pos = p.transform.position; var v = pos.x.ToString(CultureInfo.InvariantCulture) + " " + pos.y.ToString(CultureInfo.InvariantCulture) + " " + pos.z.ToString(CultureInfo.InvariantCulture); int k = 0;
                    foreach (var d in AaTargets(s).Where(d => d.Cat != "apartment")) { d.R["in"] = v; k++; }
                    Msg(p, "Inside spot set to where you stand on " + k + " door(s). Turn on the rule \"E takes them inside\"."); return true;
                }
                case "floor": s.Floor = Math.Max(1, ArgInt(a, 1, 1)); return true;
                case "tpin": { AptDoor d; Apt ap; if (!apsData.Doors.TryGetValue(s.Last, out d) || (ap = AptOfDoor(d)) == null) { Msg(p, "Click a rented apartment first."); return false; } CloseTop(p); Teleport(p, InsideSpot(ap)); return false; }
                case "grule": AaGlobalRule(p, Arg(a, 1)); return true;
                case "drule": AaDoorRule(p, s, Arg(a, 1)); return true;
                case "dcat":
                {
                    var c = Arg(a, 1); if (!new[] { "apartment", "public", "business" }.Contains(c)) return true; int skip = 0;
                    foreach (var d in AaTargets(s)) { if (d.Apt != 0 || d.Owner != 0) { skip++; continue; } d.Cat = c; DoorApply(d); }
                    if (skip > 0) Msg(p, skip + " door(s) are rented and kept their type. Evict or release them first.");
                    return true;
                }
                case "search": s.AdminSearch = Rest(a, 1); s.Shown = 80; return true;
                case "more": s.Shown += 80; return true;
                case "profile": s.Profile = !s.Profile; return true;
                case "copyid":
                    // the server can't write the clipboard: the id goes to chat and F1 console, and the card's field can be selected and Ctrl+C'd
                    Msg(p, "Steam64 ID of " + WipeName(ulong.Parse(Arg(a, 1, "0"))) + ": " + Arg(a, 1) + "  (also in your F1 console; or click the box on the card, Ctrl+A, Ctrl+C)");
                    p.ConsoleMessage(Arg(a, 1)); return false;
                case "selmode": s.SelMode = !s.SelMode; return true;
                case "pick":
                {
                    int id = ArgInt(a, 1); AptDoor d; if (!apsData.Doors.TryGetValue(id, out d)) return true;
                    int prev = s.Last; s.Last = id;
                    if (!s.SelMode) { s.AdminSel = id; return true; }   // not selecting: a click picks the door to edit
                    if (!s.Sel.Add(id)) s.Sel.Remove(id);
                    AaPartial(p, s, id, prev); return false;
                }
                case "selall": foreach (var d in AaList(s)) s.Sel.Add(d.Id); s.SelMode = true; return true;
                case "selnone": s.Sel.Clear(); return true;
                case "delete":
                    if (s.Sel.Count == 0) { Msg(p, "Turn on SELECT and click the doors to delete first."); return false; }
                    if (!AaArm(s, "delete")) return true;
                    AaDelete(p, s.Sel.ToList()); s.Sel.Clear(); return true;
                case "reapt":
                {
                    var ids = s.Sel.Where(id => apsData.Doors.ContainsKey(id) && apsData.Doors[id].Apt != 0).ToList();
                    if (ids.Count == 0) { Msg(p, "Select rented apartments to reload (free doors have no room to rebuild)."); return false; }
                    if (!AaArm(s, "reload")) return true;
                    foreach (var id in ids) AaReload(p, AptOfDoor(apsData.Doors[id]));
                    return true;
                }
                case "bulk": return AaBulk(p, s, Arg(a, 1));
                case "rules":
                {
                    var u = DU(p); var ids = s.Sel.Count > 0 ? s.Sel.ToList() : s.Last != 0 ? new List<int> { s.Last } : new List<int>();
                    if (ids.Count == 0) { Msg(p, "Select doors first."); return false; }
                    u.Sel = new HashSet<int>(ids); u.Focus = ids[0]; CloseTop(p); DoorsDraw(p); return false;
                }
                case "goto": { AptDoor d; if (!apsData.Doors.TryGetValue(s.Last, out d)) { Msg(p, "Click a door in the list first."); return false; } CloseTop(p); Teleport(p, d.Exit); return false; }
                case "backups": s.Backups = !s.Backups; s.Acts = true; return true;
                case "bk": AaBackupCmd(p, s, ArgInt(a, 1), Arg(a, 2)); return true;
            }
            return null;
        }
        bool AaArm(ApsView s, string what)
        {
            if (s.ArmWhat == "bulk" + what && Now() - s.ArmAt <= 5) { s.ArmWhat = ""; return true; }
            s.ArmWhat = "bulk" + what; s.ArmAt = Now(); return false;
        }
        // SELECT clicks redraw only the clicked row's mark (and the last one's), the toolbar and footer: the scroll list stays put
        void AaPartial(BasePlayer p, ApsView s, int id, int prev)
        {
            var o = new List<string>();
            foreach (var d in new[] { id, prev }.Distinct())
            {
                AptDoor x; if (d == 0 || !apsData.Doors.TryGetValue(d, out x)) continue;
                CuiHelper.DestroyUi(p, AaL + ".sv.r" + d + ".m"); AaRowMark(o, s, x);
            }
            foreach (var nm in new[] { ".f", ".fp", ".s", ".d", ".r", ".q", ".a", ".ft" }) CuiHelper.DestroyUi(p, AaL + nm);
            AaToolbar(o, s); AaFooter(o, s, AaList(s).Count);
            CuiHelper.AddUi(p, PngRx.Replace("[" + string.Join(",", o) + "]", x => PngId(x.Groups[1].Value)));
            Dictionary<string, string> last; if (sent.TryGetValue(p.userID, out last)) last.Remove("aps_admin");   // the cached full draw is out of date now
        }

        bool AaBulk(BasePlayer p, ApsView s, string what)
        {
            var ds = s.Sel.Select(id => { AptDoor d; apsData.Doors.TryGetValue(id, out d); return d; }).Where(d => d != null).ToList();
            if (ds.Count == 0) { Msg(p, "Nothing selected: turn on SELECT and click rows (or ACTIONS > select everything)."); return true; }
            switch (what)
            {
                case "enable": { bool on = ds.Any(d => !d.Enabled); foreach (var d in ds) d.Enabled = on; Msg(p, ds.Count + " door(s) " + (on ? "enabled." : "disabled.")); break; }
                case "gift":
                {
                    int n = 0; foreach (var d in ds) { var a = AptOfDoor(d); if (a == null) continue; a.PaidUntil = Math.Max(a.PaidUntil, Now()) + 86400; a.Overdue = 0; AptLog(a, "Admin gave +1 day"); n++; var o = BasePlayer.FindByID(a.Owner); if (o != null) Msg(o, "An admin gave you a free day of rent on " + d.Label + "."); }
                    Msg(p, "+1 day for " + n + " renter(s)."); break;
                }
                case "rent":
                {
                    // the RENT PER DAY box: the door being edited, or the number typed while creating
                    int r; AptDoor ed;
                    if (apsData.Doors.TryGetValue(s.AdminSel, out ed)) r = DoorRent(ed);
                    else if (!int.TryParse(GetOr(adminInputs, p.userID + "rent"), out r) || r < 0) { Msg(p, "Type a number in RENT PER DAY first."); break; }
                    foreach (var d in ds) d.Rent = r; Msg(p, "Rent " + Money(r) + " / day on " + ds.Count + " door(s)."); break;
                }
                case "evict":
                {
                    if (!AaArm(s, "evict")) return true;
                    int n = 0; foreach (var d in ds) { var a = AptOfDoor(d); if (a != null) { Evict(a, "evicted by an admin"); n++; } if (d.Owner != 0) { BizRelease(d, "released by an admin"); n++; } }
                    Log("aps", p.displayName + " evicted " + n + " renter(s)"); Msg(p, n + " renter(s) evicted."); break;
                }
            }
            return true;
        }

        // ---------- DELETE: people out, what was inside saved as a backup, the room and the city lock gone, the door no longer an apartment
        void AaDelete(BasePlayer p, List<int> ids)
        {
            int n = 0;
            foreach (var id in ids)
            {
                AptDoor d; if (!apsData.Doors.TryGetValue(id, out d)) continue;
                var apt = AptOfDoor(d);
                var b = new AptBackup { Id = apsData.NextBackup++, At = Now(), Why = "deleted", Door = d.Id, Label = d.Label };
                if (apt != null)
                {
                    foreach (var x in BasePlayer.activePlayerList.Where(x => AptAt(x.transform.position) == apt).ToList()) { Teleport(x, d.Exit); Msg(x, d.Label + " was removed by an admin."); }
                    var things = ThingsIn(apt); b.Things = things.Count; foreach (var e in things) CollectInto(e, b.Items);
                    b.Apt = apt.Id; b.Owner = apt.Owner; b.OwnerName = apt.OwnerName;
                    ClearRoom(apt, false); RemoveAutoZones(apt); apsData.Apts.Remove(apt.Id); pinGuests.Remove(apt.Id);
                    var o = BasePlayer.FindByID(apt.Owner); if (o != null) Msg(o, "Your apartment " + d.Label + " was removed by an admin. Your things are kept; ask an admin.");
                }
                if (d.Owner != 0) BizRelease(d, "door removed by an admin");
                VenueRemove(d);
                b.ItemCount = b.Items.Sum(AaAmount);
                apsData.Backups.Add(b);
                d.R["lock"] = "off"; DoorApply(d);   // takes the city code lock off the door
                apsData.Doors.Remove(d.Id); doorEnt.Remove(d.Id);
                foreach (var k in doorByNet.Where(x => x.Value == d.Id).Select(x => x.Key).ToList()) { doorByNet.Remove(k); protectedNet.Remove(k); }
                Log("aps", p.displayName + " deleted door #" + d.Id + " " + d.Label + " (" + b.ItemCount + " items to backup #" + b.Id + ")");
                n++;
            }
            AaTrimBackups();
            Msg(p, n + " door(s) deleted. What was inside is in ACTIONS > BACKUPS.");
        }
        static int AaAmount(string s) { var x = s.Split(':'); int n; return x.Length > 1 && int.TryParse(x[1], out n) ? n : 1; }
        void AaTrimBackups() { while (apsData.Backups.Count > 60) { var old = apsData.Backups.Where(b => b.Done).OrderBy(b => b.At).FirstOrDefault() ?? apsData.Backups.OrderBy(b => b.At).First(); apsData.Backups.Remove(old); } }

        void AaBackupCmd(BasePlayer p, ApsView s, int id, string what)
        {
            var b = apsData.Backups.FirstOrDefault(x => x.Id == id); if (b == null) return;
            switch (what)
            {
                case "me": if (b.Done) return; foreach (var it in b.Items) { var x = it.Split(':'); ulong sk; ulong.TryParse(x.Length > 2 ? x[2] : "0", out sk); Give(p, x[0], AaAmount(it), sk); } b.Done = true; Msg(p, "You got the " + b.ItemCount + " items of " + b.Label + "."); break;
                case "locker":
                    if (b.Done || b.Owner == 0) return;
                    apsData.Lockers.Add(new Locker { Owner = b.Owner, Until = Now() + cfg.LockerDays * 86400L, From = b.Label, Items = new List<string>(b.Items) }); b.Done = true;
                    var o = BasePlayer.FindByID(b.Owner); if (o != null) Msg(o, "Your things from " + b.Label + " are in your storage locker: /aps locker");
                    Msg(p, "Sent to " + b.OwnerName + "'s storage locker (" + cfg.LockerDays + " days)."); break;
                case "drop":
                    if (!b.Done && b.Items.Count > 0 && !(s.ArmWhat == "bk" + id && Now() - s.ArmAt <= 5)) { s.ArmWhat = "bk" + id; s.ArmAt = Now(); return; }
                    apsData.Backups.Remove(b); break;
            }
            Log("aps", p.displayName + " backup #" + b.Id + " " + what);
        }

        // ---------- RELOAD: everyone out, a backup of what is inside, the room moved to a free sky spot (with its zone and gates),
        // missing walls/floors/gates rebuilt, then checked; the owner goes back into the airlock if they were inside
        void AaReload(BasePlayer admin, Apt a)
        {
            if (a == null) return;
            var d = DoorOf(a);
            if (buildRoutines.ContainsKey(a.Id)) { Msg(admin, d.Label + " is still being built, try again in a moment."); return; }
            var inside = BasePlayer.activePlayerList.Where(x => AptAt(x.transform.position) == a).ToList();
            var owner = inside.FirstOrDefault(x => x.userID == a.Owner);
            foreach (var x in inside) { Teleport(x, d.Exit); Msg(x, "An admin is reloading " + d.Label + ". One moment."); }

            var things = ThingsIn(a);
            var b = new AptBackup { Id = apsData.NextBackup++, At = Now(), Why = "reload", Door = d.Id, Label = d.Label, Apt = a.Id, Owner = a.Owner, OwnerName = a.OwnerName, Things = things.Count };
            foreach (var e in things) CollectInto(e, b.Items);
            b.ItemCount = b.Items.Sum(AaAmount); apsData.Backups.Add(b); AaTrimBackups(); ApsSave();

            var thingIds = new HashSet<ulong>(things.Where(e => e.net != null).Select(e => e.net.ID.Value));
            var from = Origin(a); RemoveAutoZones(a);
            a.Slot = FreeSlot(); a.SkyV = 2;   // FreeSlot skips this room's own slot, so it is always a new spot
            MoveRoom(a, from, Origin(a));
            BuildShell(a, owner);   // respawns any missing part, re-links the gates, zones and airlock, and takes the owner back in
            Log("aps", admin.displayName + " reloaded " + d.Label + " to sky slot " + a.Slot + " (backup #" + b.Id + ")");
            Msg(admin, "Reloading " + d.Label + ": moved to sky slot " + a.Slot + ", checking in 10 s.");
            timer.Once(10f, () => AaReloadCheck(admin, a.Id, b.Id, thingIds, 0));
        }
        void AaReloadCheck(BasePlayer admin, int aptId, int backupId, HashSet<ulong> thingIds, int tries)
        {
            Apt a; var b = apsData.Backups.FirstOrDefault(x => x.Id == backupId);
            if (!apsData.Apts.TryGetValue(aptId, out a) || b == null) return;
            if (buildRoutines.ContainsKey(a.Id) && tries < 5) { timer.Once(5f, () => AaReloadCheck(admin, aptId, backupId, thingIds, tries + 1)); return; }
            var want = ShellParts(a); int shellOk = want.Count(sp => { ulong n; return a.Shell.TryGetValue(sp.Key, out n) && BaseNetworkable.serverEntities.Find(new NetworkableId(n)) != null; });
            var now = ThingsIn(a); var items = new List<string>(); foreach (var e in now) CollectInto(e, items);
            int thingsOk = now.Count(e => e.net != null && thingIds.Contains(e.net.ID.Value)), itemsNow = items.Sum(AaAmount);
            bool zone = zones.Any(z => z.Auto && z.AptId == a.Id && z.Type == "apartment");
            bool ok = shellOk == want.Count && thingsOk >= thingIds.Count && itemsNow >= b.ItemCount && zone;
            b.Note = "check: walls " + shellOk + "/" + want.Count + ", things " + thingsOk + "/" + thingIds.Count + ", items " + itemsNow + "/" + b.ItemCount + (zone ? "" : ", NO ZONE") + (ok ? " OK" : "");
            if (ok) b.Done = true;   // all back: the backup stays as a record only
            ApsSave();
            if (admin != null && admin.IsConnected) Msg(admin, DoorOf(a).Label + (ok ? " reloaded, all OK (" : " reloaded with problems: backup kept in ACTIONS > BACKUPS (") + b.Note + ").");
        }
        // moves the shell, built pieces and everything inside by (to - from); children (locks on boxes) follow their parent
        void MoveRoom(Apt a, Vector3 from, Vector3 to)
        {
            var delta = to - from; float w = SizeW(a.Size) * 3f, hgt = SizeFloors(a.Size) * 3f;
            var list = new List<BaseEntity>(); Vis.Entities(from + new Vector3(w / 2f, hgt / 2f, w / 2f), w * 0.75f + hgt, list);
            var ids = new HashSet<ulong>(a.Shell.Values.Concat(a.Pieces.SelectMany(x => new[] { x.Net, x.Net2, x.Net3, x.Net4 })));
            foreach (var n in ids) { var e = BaseNetworkable.serverEntities.Find(new NetworkableId(n)) as BaseEntity; if (e != null) list.Add(e); }
            foreach (var e in list.Distinct())
            {
                if (e == null || e.IsDestroyed || e is BasePlayer || e.HasParent()) continue;
                var q = e.transform.position - from;
                if (q.x < -3f || q.z < -3f || q.x > w + 3f || q.z > w + 3f || q.y < -3f || q.y > hgt + 6f) continue;
                e.transform.position += delta; e.UpdateNetworkGroup(); e.SendNetworkUpdateImmediate();
            }
        }
