        // APARTMENTS ADMIN (/aps admin): the door table is drawn here in code on top of the exported window (patches.py drops
        // the exported tabs, rows and pager). One FILTER button (filters + sort), SELECT mode, DELETE, RELOAD, an ACTIONS menu
        // (bulk tools + backups of deleted/reloaded rooms), a scroll list, and the RENT SINCE WIPE stat with the top payer.
        class AptBackup { public int Id, Door, Apt, Things, ItemCount; public long At; public string Why = "", Label = "", OwnerName = "", Note = ""; public ulong Owner; public List<string> Items = new List<string>(); public bool Done; }
        partial class ApsFile
        {
            public List<AptBackup> Backups = new List<AptBackup>(); public int NextBackup = 1;
            public string WipeKey = ""; public long WipeStart, WipeRent; public Dictionary<ulong, long> WipePaid = new Dictionary<ulong, long>();
            public Dictionary<ulong, int> WipeTimes = new Dictionary<ulong, int>(); public Dictionary<ulong, string> WipeNames = new Dictionary<ulong, string>();
        }
        partial class ApsView { public bool SelMode, Dd, Acts, Backups, Profile, Desc; public string Sort = "id"; public HashSet<int> Sel = new HashSet<int>(); public int Last, Shown = 80; }

        const string AaGold = "0.851 0.706 0.38 1", AaPanel = "0.094 0.09 0.082 1", AaRowA = "0.133 0.126 0.116 0.96", AaRowB = "0.112 0.106 0.098 0.96";
        const string AaL = "bcp.aps_admin.L", AaFrame = "bcp.aps_admin.frame";
        const float AaRowH = 32f;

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
        static readonly string[][] AaSorts = { new[] { "id", "ID" }, new[] { "label", "APARTMENT" }, new[] { "block", "BLOCK" }, new[] { "owner", "OWNER" }, new[] { "status", "STATUS" }, new[] { "rent", "RENT" }, new[] { "paid", "PAID LEFT" } };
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
            v.Text("5phl95", "Look at a map door, then add it as a\nrentable door. Exit spot = where you stand.\nNPC HOMES marks the selected door as an NPC home.");

            AaStat(o, s);
            AaToolbar(o, s);
            var list = AaList(s);
            AaHeader(o, s);
            AaRows(o, s, list);
            AaFooter(o, s, list.Count);
            if (s.Dd) AaDropdown(o, s);
            if (s.Acts) AaActions(o, s);
            if (s.Profile) AaProfile(o, p);
        }

        void AaStat(List<string> o, ApsView s)
        {
            const string n = AaL + ".wipe"; float x = 16 + 5 * 163;
            o.Add(E(n, AaFrame, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"0.122 0.125 0.129 1\",\"png\":\"__PNG_shape-19wpxj51k9a2cj.png__\"}," + Rt(x, 66.67f, x + 153, 125.33f)));
            if (s.Profile) o.Add(E(n + ".on", n, Img(PmAcc) + "," + Rt(6, 55, 147, 57)));
            o.Add(E(n + ".bd", n, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"0.851 0.706 0.38 0.18\",\"png\":\"__PNG_shape-5a5z5eit7lv4.png__\"}," + Rt(10.67f, 13.33f, 42.67f, 45.33f)));
            o.Add(E(n + ".ic", n, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + AaGold + "\",\"png\":\"__PNG_shape-1m2ku4u1wc38vy.png__\"}," + Rt(18.67f, 21.33f, 34.67f, 37.33f)));
            o.Add(E(n + ".l", n, Tx("RENT SINCE WIPE", 9, PmDim) + "," + Rt(53, 8, 148, 20)));
            o.Add(E(n + ".v", n, Tx(Money(apsData.WipeRent), 18, AaGold) + "," + Rt(53, 19, 148, 40)));
            var top = apsData.WipePaid.OrderByDescending(x => x.Value).FirstOrDefault();
            o.Add(E(n + ".t", n, Tx(top.Key != 0 ? "TOP: " + WipeName(top.Key) : "no rent paid yet", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(53, 39, 148, 52)));
            o.Add(E(n + ".b", n, Bt("bcp.c aps admin profile", "0 0 0 0") + "," + Full()));
        }

        void AaToolbar(List<string> o, ApsView s)
        {
            const float y0 = 136, y1 = 162; int ns = s.Sel.Count;
            Button(o, AaL + ".f", AaFrame, 16, y0, 166, y1, "bcp.c aps admin dd", s.Dd ? PmAcc : PmBtn, AaName(AaFilters, s.AdminFilter) + "   |   " + AaName(AaSorts, s.Sort) + (s.Desc ? " Z-A" : ""), 10, s.Dd ? "0.08 0.05 0.03 1" : PmText);
            Button(o, AaL + ".s", AaFrame, 170, y0, 262, y1, "bcp.c aps admin selmode", s.SelMode ? PmAcc : PmBtn, s.SelMode ? "SELECT ON" + (ns > 0 ? " (" + ns + ")" : "") : "SELECT", 10, s.SelMode ? "0.08 0.05 0.03 1" : PmText);
            bool armD = AaArmed(s, "delete"), armR = AaArmed(s, "reload");
            Button(o, AaL + ".d", AaFrame, 266, y0, 358, y1, "bcp.c aps admin delete", armD ? PmRed : ns > 0 ? "0.36 0.15 0.12 1" : "0.16 0.15 0.14 1", armD ? "SURE? CLICK" : "DELETE" + (ns > 0 ? " (" + ns + ")" : ""), 10, ns > 0 ? PmText : "1 1 1 0.3");
            int nr = s.Sel.Count(id => apsData.Doors.ContainsKey(id) && apsData.Doors[id].Apt != 0);
            Button(o, AaL + ".r", AaFrame, 362, y0, 454, y1, "bcp.c aps admin reapt", armR ? PmAcc : nr > 0 ? "0.25 0.2 0.12 1" : "0.16 0.15 0.14 1", armR ? "SURE? CLICK" : "RELOAD" + (nr > 0 ? " (" + nr + ")" : ""), 10, nr > 0 ? PmText : "1 1 1 0.3");
            o.Add(E(AaL + ".q", AaFrame, Img(PmBox) + "," + Rt(458, y0, 616, y1)));
            if (s.AdminSearch == "") o.Add(E(AaL + ".qh", AaL + ".q", Tx("search label, owner, #id", 10, "1 1 1 0.25", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 150, 26)));
            o.Add(E(AaL + ".qi", AaL + ".q", PmInput(s.AdminSearch, "bcp.c aps admin search", 10, "MiddleLeft", 30) + "," + Rt(8, 0, 150, 26)));
            Button(o, AaL + ".a", AaFrame, 620, y0, 725.33f, y1, "bcp.c aps admin acts", s.Acts ? PmAcc : PmBtn, "ACTIONS" + (apsData.Backups.Any(b => !b.Done) ? "  (" + apsData.Backups.Count(b => !b.Done) + ")" : ""), 10, s.Acts ? "0.08 0.05 0.03 1" : PmText);
        }
        bool AaArmed(ApsView s, string what) { return s.ArmWhat == "bulk" + what && Now() - s.ArmAt <= 5; }

        // column x positions inside a row (rows are 699 wide; the scroll bar takes the rest)
        static readonly float[] AaCol = { 22, 60, 194, 274, 390, 460, 516, 612 };
        void AaHeader(List<string> o, ApsView s)
        {
            o.Add(E(AaL + ".h", AaFrame, Img(AaPanel) + "," + Rt(16, 168, 725.33f, 189)));
            string[] keys = { "id", "label", "block", "owner", "status", "rent", "paid" }, txt = { "ID", "APARTMENT", "BLOCK", "OWNER", "STATUS", "RENT", "PAID" };
            for (int i = 0; i < keys.Length; i++)
            {
                bool on = s.Sort == keys[i]; var n = AaL + ".h" + i;
                o.Add(E(n, AaL + ".h", Bt("bcp.c aps admin sort " + keys[i], "0 0 0 0") + "," + Rt(AaCol[i] - 2, 0, AaCol[i + 1] - 4, 21)));
                o.Add(E(n + ".t", n, Tx(txt[i] + (on ? (s.Desc ? "  -" : "  +") : ""), 9, on ? PmAcc : PmDim) + "," + Rt(2, 0, 120, 21)));
            }
            o.Add(E(AaL + ".hx", AaL + ".h", Tx(s.SelMode ? "CLICK ROWS TO SELECT" : "ACTIONS", 9, s.SelMode ? PmAcc : PmDim, "MiddleRight") + "," + Rt(520, 0, 694, 21)));
        }

        void AaRows(List<string> o, ApsView s, List<AptDoor> list)
        {
            int shown = Math.Min(list.Count, s.Shown); bool more = list.Count > shown;
            float ch = Math.Max(322, shown * AaRowH + (more ? 40 : 4));
            const string sv = AaL + ".sv";
            o.Add(E(sv, AaFrame, Img("0 0 0 0.18") + "," + PmScroll(ch) + "," + Rt(16, 192, 725.33f, 514)));
            if (list.Count == 0) o.Add(E(sv + ".none", sv, Tx(apsData.Doors.Count == 0 ? "No doors yet: look at a map door and press ADD DOOR I LOOK AT." : "Nothing matches this filter or search.", 11, PmDim, "MiddleCenter") + "," + Rt(0, 20, 699, 60)));
            for (int i = 0; i < shown; i++) AaRow(o, s, list[i], i);
            if (more) Button(o, sv + ".more", sv, 250, shown * AaRowH + 6, 450, shown * AaRowH + 32, "bcp.c aps admin more", PmBtn, "SHOW " + Math.Min(80, list.Count - shown) + " MORE  (" + (list.Count - shown) + " hidden)", 10, PmText);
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
            o.Add(E(name, parent, Bt(cmd, "0.2 0.188 0.173 1") + "," + Rt(x, 3, x + 24, 27)));
            o.Add(E(name + ".i", name, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"" + color + "\",\"png\":\"__PNG_" + png + "__\"}," + Rt(5.33f, 5.33f, 18.67f, 18.67f)));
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
            o.Add(E(AaL + ".ft", AaFrame, Tx(t, 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(16, 518, 725.33f, 544)));
        }

        void AaDropdown(List<string> o, ApsView s)
        {
            const string n = AaL + ".dd"; var all = apsData.Doors.Values.ToList();
            float h = 30 + AaFilters.Length * 24 + 8;
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(18, 166, 378, 166 + h + 2)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(16, 164, 376, 164 + h)));
            o.Add(E(n + ".hi", n, Img("1 1 1 0.07") + "," + Rt(6, 0, 354, 1)));
            o.Add(E(n + ".t1", n, Tx("SHOW", 9, PmDim) + "," + Rt(12, 8, 180, 24)));
            o.Add(E(n + ".t2", n, Tx("SORT BY  (click again: flip)", 9, PmDim) + "," + Rt(196, 8, 350, 24)));
            for (int i = 0; i < AaFilters.Length; i++)
            {
                var f = AaFilters[i]; bool on = s.AdminFilter == f[0]; float y = 30 + i * 24;
                Button(o, n + ".f" + i, n, 8, y, 184, y + 22, "bcp.c aps admin filter " + f[0], on ? "0.2 0.149 0.11 1" : "1 1 1 0.03", "", 10, PmText);
                o.Add(E(n + ".f" + i + ".l", n + ".f" + i, Tx(f[1], 10, on ? PmAcc : PmText) + "," + Rt(8, 0, 130, 22)));
                o.Add(E(n + ".f" + i + ".c", n + ".f" + i, Tx(all.Count(x => AaMatch(x, f[0], s)).ToString(), 10, PmDim, "MiddleRight") + "," + Rt(120, 0, 168, 22)));
            }
            for (int i = 0; i < AaSorts.Length; i++)
            {
                var f = AaSorts[i]; bool on = s.Sort == f[0]; float y = 30 + i * 24;
                Button(o, n + ".s" + i, n, 192, y, 352, y + 22, "bcp.c aps admin sort " + f[0], on ? "0.2 0.149 0.11 1" : "1 1 1 0.03", "", 10, PmText);
                o.Add(E(n + ".s" + i + ".l", n + ".s" + i, Tx(f[1] + (on ? (s.Desc ? "   Z-A / HIGH-LOW" : "   A-Z / LOW-HIGH") : ""), 10, on ? PmAcc : PmText) + "," + Rt(8, 0, 160, 22)));
            }
        }

        static readonly string[][] AaActs = {
            new[] { "selall", "Select everything in the list" }, new[] { "selnone", "Clear the selection" },
            new[] { "bulk enable", "Enable / disable selected" }, new[] { "bulk gift", "Give selected renters +1 day" },
            new[] { "bulk rent", "Set RENT PER DAY on selected" }, new[] { "bulk evict", "Evict selected renters" },
            new[] { "rules", "Open the DOORS rules for selected" }, new[] { "goto", "Teleport to the last clicked door" },
            new[] { "backups", "Backups of removed rooms" } };
        void AaActions(List<string> o, ApsView s)
        {
            const string n = AaL + ".ac"; float x0 = 485, x1 = 725.33f;
            if (s.Backups) { AaBackups(o, s); return; }
            float h = 30 + AaActs.Length * 26 + 8;
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 166, x1 + 2, 166 + h + 2)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 164, x1, 164 + h)));
            o.Add(E(n + ".hi", n, Img("1 1 1 0.07") + "," + Rt(6, 0, x1 - x0 - 6, 1)));
            o.Add(E(n + ".t", n, Tx(s.Sel.Count > 0 ? s.Sel.Count + " SELECTED" : "NOTHING SELECTED: TURN ON SELECT", 9, s.Sel.Count > 0 ? PmAcc : PmDim) + "," + Rt(12, 8, 230, 24)));
            for (int i = 0; i < AaActs.Length; i++)
            {
                var a = AaActs[i]; float y = 30 + i * 26; bool armed = s.ArmWhat == "bulk" + a[0].Replace("bulk ", "") && Now() - s.ArmAt <= 5;
                var label = armed ? "SURE? CLICK AGAIN" : a[1];
                if (a[0] == "backups") label += "  (" + apsData.Backups.Count(b => !b.Done) + " open)";
                Button(o, n + ".b" + i, n, 8, y, x1 - x0 - 8, y + 24, "bcp.c aps admin " + a[0], armed ? PmRed : "1 1 1 0.04", "", 10, PmText);
                o.Add(E(n + ".b" + i + ".l", n + ".b" + i, Tx(label, 10, armed ? PmText : PmText) + "," + Rt(10, 0, 220, 24)));
            }
        }
        void AaBackups(List<string> o, ApsView s)
        {
            const string n = AaL + ".bk"; float x0 = 300, x1 = 725.33f;
            var list = apsData.Backups.OrderByDescending(b => b.At).ToList(); float rh = 52, ch = Math.Max(300, list.Count * rh + 4);
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 166, x1 + 2, 512)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 164, x1, 510)));
            o.Add(E(n + ".t", n, Tx("BACKUPS OF DELETED / RELOADED ROOMS", 10, PmText) + "," + Rt(12, 6, 300, 26)));
            Button(o, n + ".back", n, x1 - x0 - 70, 6, x1 - x0 - 8, 26, "bcp.c aps admin backups", PmBtn, "BACK", 9, PmText);
            o.Add(E(n + ".sv", n, Img("0 0 0 0.2") + "," + PmScroll(ch) + "," + Rt(6, 32, x1 - x0 - 6, 340)));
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
                if (b.Done || b.Items.Count == 0) { Button(o, r + ".x", r, 330, 12, 396, 36, "bcp.c aps admin bk " + b.Id + " drop", PmBtn, "DROP", 9, PmDim); continue; }
                Button(o, r + ".me", r, 262, 6, 328, 22, "bcp.c aps admin bk " + b.Id + " me", PmBtn, "GIVE TO ME", 8, PmText);
                if (b.Owner != 0) Button(o, r + ".lk", r, 262, 26, 328, 42, "bcp.c aps admin bk " + b.Id + " locker", PmBtn, "OWNER LOCKER", 8, PmText);
                Button(o, r + ".x", r, 332, 6, 396, 42, "bcp.c aps admin bk " + b.Id + " drop", "0.36 0.15 0.12 1", (s.ArmWhat == "bk" + b.Id && Now() - s.ArmAt <= 5) ? "SURE?" : "DROP", 9, PmText);
            }
        }

        // the top rent payer: CUI has no hover, so a click on the stat opens this card and a second click closes it
        void AaProfile(List<string> o, BasePlayer p)
        {
            const string n = AaL + ".pf"; float x0 = 744, x1 = 984;
            var top = apsData.WipePaid.OrderByDescending(x => x.Value).Take(5).ToList();
            o.Add(E(n + "_sh", AaFrame, Img("0 0 0 0.55") + "," + Rt(x0 + 2, 132, x1 + 2, 352)));
            o.Add(E(n, AaFrame, Img(AaPanel) + "," + Rt(x0, 130, x1, 350)));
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
            Button(o, n + ".cp", n, 12, 100, 228, 120, "bcp.c aps admin copyid " + id, PmAcc, "COPY STEAM64 ID", 10, "0.08 0.05 0.03 1");
            o.Add(E(n + ".tt", n, Tx("TOP 5", 9, PmDim) + "," + Rt(12, 126, 230, 138)));
            for (int i = 0; i < top.Count; i++)
            {
                float y = 140 + i * 15;
                o.Add(E(n + ".t" + i, n, Tx((i + 1) + ".  " + WipeName(top[i].Key), 10, i == 0 ? PmText : PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, y, 160, y + 15)));
                o.Add(E(n + ".tv" + i, n, Tx(Money(top[i].Value), 10, AaGold, "MiddleRight") + "," + Rt(160, y, 228, y + 15)));
            }
        }

        // /apsadmin, /aps admin and the /bca APS card open this window (DOORS rules: /doors or ACTIONS > rules); popups start closed
        void AaOpen(BasePlayer p) { var s = AV(p); s.Dd = s.Acts = s.Backups = s.Profile = false; CuiHelper.DestroyUi(p, "bcp.doors"); Open(p, "aps_admin"); }

        // ---------- commands (from ApsAdmin): true = redraw the window, false = handled (no redraw), null = unknown
        bool? ApsAdminMore(BasePlayer p, ApsView s, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "dd": s.Dd = !s.Dd; s.Acts = false; return true;
                case "acts": s.Acts = !s.Acts; s.Backups = false; s.Dd = false; return true;
                case "filter": s.AdminFilter = Arg(a, 1, "all"); s.Dd = false; s.Shown = 80; return true;
                case "sort": { var k = Arg(a, 1, "id"); if (s.Sort == k) s.Desc = !s.Desc; else { s.Sort = k; s.Desc = k == "paid" ? false : k == "rent"; } s.Dd = false; return true; }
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
            foreach (var nm in new[] { ".f", ".s", ".d", ".r", ".q", ".a", ".ft" }) CuiHelper.DestroyUi(p, AaL + nm);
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
            var ids = new HashSet<ulong>(a.Shell.Values.Concat(a.Pieces.SelectMany(x => new[] { x.Net, x.Net2 })));
            foreach (var n in ids) { var e = BaseNetworkable.serverEntities.Find(new NetworkableId(n)) as BaseEntity; if (e != null) list.Add(e); }
            foreach (var e in list.Distinct())
            {
                if (e == null || e.IsDestroyed || e is BasePlayer || e.HasParent()) continue;
                var q = e.transform.position - from;
                if (q.x < -3f || q.z < -3f || q.x > w + 3f || q.z > w + 3f || q.y < -3f || q.y > hgt + 6f) continue;
                e.transform.position += delta; e.UpdateNetworkGroup(); e.SendNetworkUpdateImmediate();
            }
        }
