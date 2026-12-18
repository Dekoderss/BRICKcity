        // Props: map objects players can search, repair, clean or pick (prop_prompt, prop_action, prop_progress, prop_minigame, prop_admin).
        class LootLine { public string Item = "scrap"; public int Min = 1, Max = 1, Chance = 50; }
        class PropDef
        {
            public string Id = "", Name = "", Verb = "SEARCH", Tag = "", Tool = "", Info = "";
            public List<string> Actions = new List<string>();   // search, hold, minigame, info (empty = search)
            public List<string> Match = new List<string>();                  // prefab name parts (All of type)
            public int HoldSeconds = 4, CooldownMin = 15, Rolls = 3, Level = 1, Cash, Rep;
            public float UseDistance = 2.5f;
            public bool Enabled = true, PerPlayer = true, QuestOnly, AllOfType = true, ToolUsedUp;
            public List<LootLine> Loot = new List<LootLine>();
        }
        class PropSpot { public int Id; public string Def = ""; public float X, Y, Z; public ulong Net; public bool Auto; public string Where = ""; public Vector3 Pos { get { return new Vector3(X, Y, Z); } } }
        class PropFile { public List<PropDef> Defs = new List<PropDef>(); public List<PropSpot> Spots = new List<PropSpot>(); public int NextSpot = 1; }
        PropFile propData;
        readonly Dictionary<int, PropSpot> propSpots = new Dictionary<int, PropSpot>();
        readonly Dictionary<long, List<PropSpot>> propGrid = new Dictionary<long, List<PropSpot>>();
        readonly Dictionary<string, long> propCool = new Dictionary<string, long>();      // "spot|player" or "spot" -> free again at
        readonly Dictionary<ulong, PropSpot> propLooking = new Dictionary<ulong, PropSpot>();

        class PropRun { public PropSpot Spot; public PropDef Def; public string Action; public float Start, Dur; public bool Hold; public Vector3 From; }
        readonly Dictionary<ulong, PropRun> propRuns = new Dictionary<ulong, PropRun>();
        class Lockpick { public PropSpot Spot; public PropDef Def; public int Pins, Active, Tension = 20, Lo, Hi, Lost; public float Ends; public bool[] Set; }
        readonly Dictionary<ulong, Lockpick> picks = new Dictionary<ulong, Lockpick>();
        readonly Dictionary<ulong, string> propSel = new Dictionary<ulong, string>();
        readonly Dictionary<ulong, string> propFind = new Dictionary<ulong, string>();
        readonly Dictionary<ulong, string> propUndo = new Dictionary<ulong, string>();
        readonly Dictionary<ulong, int> propTpIndex = new Dictionary<ulong, int>();
        long propDeleteArm;

        PropDef PDef(string id) { return propData.Defs.FirstOrDefault(x => x.Id == id); }

        void PropsInit()
        {
            Route("prop", CmdProp);
            Route("propadmin", (p, a) => Open(p, "prop_admin"), true);
            Route("propprompt", (p, a) => Popup(p, "prop_prompt", 4f), true);   // admin preview of the popup
            Route("propprogress", (p, a) => Popup(p, "prop_progress", 4f), true);   // admin preview of the popup
            Fill("prop_prompt", FillPropPrompt); Fill("prop_action", FillPropAction); Fill("prop_progress", FillPropProgress);
            Fill("prop_minigame", FillPropMinigame); Fill("prop_admin", FillPropAdmin);
            PropsLoad();
        }
        void PropsLoad()
        {
            propData = DataExists("props") ? Load<PropFile>("props") : new PropFile();
            if (propData.Defs.Count == 0) { propData.Defs = PropPresets(); PropsSave(true); }
            foreach (var d in propData.Defs) if (d.Actions.Count == 0) d.Actions.Add("search");
            propSpots.Clear(); foreach (var s in propData.Spots) propSpots[s.Id] = s;
            PropGridBuild();
        }
        void PropsStart() { PropsScan(); timer.Every(0.5f, PropsHalfTick); }
        void PropsSave(bool force) { propData.Spots = propSpots.Values.ToList(); Save("props", propData); }

        List<PropDef> PropPresets()
        {
            Func<string, int, int, int, LootLine> L = (i, a, b, c) => new LootLine { Item = i, Min = a, Max = b, Chance = c };
            return new List<PropDef>
            {
                new PropDef { Id = "trash-bag", Name = "Trash bag", Verb = "SEARCH", Tag = "trash", HoldSeconds = 4, CooldownMin = 15, Rolls = 2, Match = { "trash_bag", "trashbag", "garbage_bag", "garbage-bag" },
                    Loot = { L("scrap", 2, 6, 80), L("cloth", 2, 6, 70), L("metal.fragments", 5, 20, 40), L("lowgradefuel", 2, 6, 25) } },
                new PropDef { Id = "broken-window", Name = "Broken window", Verb = "REPAIR", Tag = "window", Actions = { "hold" }, Tool = "hammer", HoldSeconds = 4, CooldownMin = 30, Cash = 25, Rep = 5, Rolls = 0, Match = { "window_broken", "broken_window", "brokenwindow" } },
                new PropDef { Id = "cell-door-b", Name = "Cell door B", Verb = "PICK", Tag = "lockpick", Actions = { "minigame" }, HoldSeconds = 20, CooldownMin = 15, Level = 2, Rolls = 1, Match = { "prison_cell_door", "cell_door", "jail_door" },
                    Loot = { L("scrap", 5, 15, 60) } },
                new PropDef { Id = "dirty-floor", Name = "Dirty floor", Verb = "CLEAN", Tag = "dirty", Actions = { "hold" }, HoldSeconds = 6, CooldownMin = 10, Cash = 15, Rep = 3, Rolls = 0, AllOfType = false },
                new PropDef { Id = "notice-board", Name = "Notice board", Verb = "READ", Tag = "notice", Actions = { "info" }, Info = "NOTICE: roll call every 2 hours in the yard. Rent is due daily. Contraband is seized on sight.", CooldownMin = 0, Rolls = 0, Match = { "noticeboard", "notice_board" } },
                new PropDef { Id = "vent-cover", Name = "Vent cover", Verb = "SEARCH", Tag = "vent", Actions = { "search" }, Tool = "metalblade", HoldSeconds = 5, CooldownMin = 45, Rolls = 1, Match = { "vent_cover", "ventilation_cover", "vent_grill" },
                    Loot = { L("metalspring", 1, 1, 35), L("ammo.pistol", 5, 12, 30), L("pistol.eoka", 1, 1, 10), L("scrap", 5, 15, 60) } },
                new PropDef { Id = "m1-stash", Name = "Loose floor panel", Verb = "SEARCH", Tag = "m1-stash", Actions = { "search" }, HoldSeconds = 3, CooldownMin = 0, QuestOnly = true, AllOfType = false, Rolls = 0 },
                new PropDef { Id = "sandbag", Name = "Sandbag pile", Verb = "SEARCH", Tag = "sandbag", Actions = { "search" }, HoldSeconds = 3, CooldownMin = 20, Rolls = 1, Match = { "sandbag" },
                    Loot = { L("cloth", 3, 8, 60), L("scrap", 1, 4, 50) } },
            };
        }

        // ---------- spots: hand-marked ones are kept; "all of type" ones are found on the map at start
        void PropsScan()
        {
            foreach (var s in propSpots.Values.Where(x => x.Auto).ToList()) propSpots.Remove(s.Id);
            var defs = propData.Defs.Where(d => d.AllOfType && d.Match.Count > 0).ToList();
            if (defs.Count == 0) { PropGridBuild(); return; }
            var count = new Dictionary<string, int>();
            Action<string, Vector3, ulong> add = (path, pos, net) =>
            {
                var low = path.ToLowerInvariant();
                foreach (var d in defs)
                {
                    if (!d.Match.Any(m => m != "" && low.Contains(m.ToLowerInvariant()))) continue;
                    int c; count.TryGetValue(d.Id, out c); if (c >= 400) continue;   // shortcut: 400 spots per def, raise if a map needs more
                    count[d.Id] = c + 1;
                    var s = new PropSpot { Id = propData.NextSpot++, Def = d.Id, X = pos.x, Y = pos.y, Z = pos.z, Net = net, Auto = true };
                    propSpots[s.Id] = s; break;
                }
            };
            try
            {
                foreach (var pr in World.Serialization.world.prefabs)
                {
                    var path = StringPool.Get(pr.id); if (string.IsNullOrEmpty(path)) continue;
                    add(path, pr.position, 0);
                }
            }
            catch (Exception e) { PrintWarning("Map prefab scan skipped: " + e.Message); }
            foreach (var ent in BaseNetworkable.serverEntities.OfType<BaseEntity>().ToList())
                if (ent != null && ent.net != null && ent.OwnerID == 0) add(ent.PrefabName ?? "", ent.transform.position, ent.net.ID.Value);
            PropGridBuild();
            Puts("Props: " + propSpots.Count + " usable spots (" + string.Join(", ", count.Select(kv => kv.Key + " " + kv.Value).ToArray()) + ").");
        }
        static long GridKey(Vector3 v) { return ((long)Mathf.FloorToInt(v.x / 8f) << 32) ^ (uint)Mathf.FloorToInt(v.z / 8f); }
        void PropGridBuild()
        {
            propGrid.Clear();
            foreach (var s in propSpots.Values) { var k = GridKey(s.Pos); List<PropSpot> l; if (!propGrid.TryGetValue(k, out l)) propGrid[k] = l = new List<PropSpot>(); l.Add(s); }
        }
        IEnumerable<PropSpot> SpotsNear(Vector3 at)
        {
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
            {
                List<PropSpot> l; if (propGrid.TryGetValue(GridKey(at + new Vector3(dx * 8f, 0, dz * 8f)), out l)) foreach (var s in l) yield return s;
            }
        }
        // the usable prop the player looks at, or null
        PropSpot PropAimed(BasePlayer p)
        {
            var eye = p.eyes.position; PropSpot best = null; float bd = 99f;
            var near = SpotsNear(eye).Where(s => Dist(s.Pos, eye) < 6f).ToList();
            if (near.Count == 0) return null;
            RaycastHit hit;
            if (!Physics.Raycast(p.eyes.HeadRay(), out hit, 4f, LookMask, QueryTriggerInteraction.Ignore)) return null;
            var ent = hit.GetEntity();
            foreach (var s in near)
            {
                var d = PDef(s.Def); if (d == null || !d.Enabled) continue;
                if (Dist(eye, s.Pos) > d.UseDistance + 1.5f) continue;
                if (ent != null && ent.net != null && s.Net == ent.net.ID.Value) return s;
                var dd = Dist(hit.point, s.Pos);
                if (dd < 1.4f && dd < bd) { bd = dd; best = s; }
            }
            return best;
        }
        string CoolKey(PropSpot s, PropDef d, BasePlayer p) { return d.PerPlayer ? s.Id + "|" + p.userID : s.Id.ToString(); }
        long CoolLeft(PropSpot s, PropDef d, BasePlayer p) { long t; return propCool.TryGetValue(CoolKey(s, d, p), out t) ? t - Now() : 0; }
        bool PropUsable(BasePlayer p, PropSpot s, PropDef d)
        {
            if (d == null || !d.Enabled) return false;
            if (d.QuestOnly && !QuestWants(p, "PROP", d.Id, d.Tag)) return false;
            return true;
        }

        void PropLook(BasePlayer p)
        {
            if (propRuns.ContainsKey(p.userID) || AnyMenu(p)) return;
            var s = PropAimed(p); var d = s != null ? PDef(s.Def) : null;
            if (s != null && !PropUsable(p, s, d)) s = null;
            PropSpot was; propLooking.TryGetValue(p.userID, out was);
            if (s == null) { if (was != null) { propLooking.Remove(p.userID); Close(p, "prop_prompt"); } return; }
            propLooking[p.userID] = s;
            if (was != s) Open(p, "prop_prompt"); else Refresh(p, "prop_prompt");
        }
        void FillPropPrompt(BasePlayer p, View v)
        {
            PropSpot s; if (!propLooking.TryGetValue(p.userID, out s)) { v.Text("31hlmk", "SEARCH").Text("wqt4eo", "Look at a prop"); return; }
            var d = PDef(s.Def); var cool = CoolLeft(s, d, p);
            v.Text("31hlmk", cool > 0 ? "WAIT " + Dur(cool) : d.Verb).TextColor("31hlmk", cool > 0 ? CGrey : CWhite);
            v.Text("wqt4eo", d.Name + (s.Where != "" ? "  -  " + s.Where : ""));
        }

        bool PropUse(BasePlayer p)
        {
            PropSpot s; if (!propLooking.TryGetValue(p.userID, out s)) return false;
            var d = PDef(s.Def); if (!PropUsable(p, s, d)) return false;
            var cool = CoolLeft(s, d, p);
            if (cool > 0) { Msg(p, d.Name + " was used recently. Try again in " + Dur(cool) + "."); return true; }
            Close(p, "prop_prompt");
            if (d.Actions.Count == 1) PropStart(p, s, d, d.Actions[0]); else Open(p, "prop_action");
            return true;
        }
        void PropRelease(BasePlayer p) { PropRun r; if (propRuns.TryGetValue(p.userID, out r) && r.Hold) PropCancel(p, "You let go."); }
        void PropsLeft(BasePlayer p) { propRuns.Remove(p.userID); picks.Remove(p.userID); propLooking.Remove(p.userID); }

        string MissingTool(BasePlayer p, PropDef d, string action)
        {
            if (action == "minigame") return cfg.Lockpicks.Any(x => CountItem(p, x) > 0) ? null : "Lockpick";
            if (d.Tool == "" || action == "info") return null;
            return CountItem(p, d.Tool) > 0 ? null : ItemNice(d.Tool);
        }
        static string ItemNice(string shortname) { var def = ItemManager.FindItemDefinition(shortname); return def != null ? def.displayName.english : shortname; }

        void PropStart(BasePlayer p, PropSpot s, PropDef d, string action)
        {
            if (!d.Actions.Contains(action)) return;
            var miss = MissingTool(p, d, action);
            if (miss != null) { Msg(p, "You need: " + miss + "."); return; }
            if (action == "info") { Msg(p, d.Name + ": " + (d.Info != "" ? d.Info : "Nothing written here.")); PropDone(p, s, d, action); return; }
            if (action == "minigame") { PickStart(p, s, d); return; }
            var r = new PropRun { Spot = s, Def = d, Action = action, Start = Time.realtimeSinceStartup, Dur = Mathf.Clamp(d.HoldSeconds, 1, 60), Hold = action == "hold", From = p.transform.position };
            propRuns[p.userID] = r;
            CloseTop(p);
            Open(p, "prop_progress");
        }
        void PropCancel(BasePlayer p, string why) { if (propRuns.Remove(p.userID)) { Close(p, "prop_progress"); if (why != null) Msg(p, why); } }
        void PropsHalfTick()
        {
            foreach (var kv in propRuns.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var r = kv.Value;
                if (p == null || !p.IsConnected || p.IsDead()) { propRuns.Remove(kv.Key); continue; }
                if (Dist(p.transform.position, r.Spot.Pos) > r.Def.UseDistance + 2f || Dist(p.transform.position, r.From) > 1.5f) { PropCancel(p, "Cancelled: you moved away."); continue; }
                if (Time.realtimeSinceStartup - r.Start >= r.Dur) { propRuns.Remove(kv.Key); Close(p, "prop_progress"); PropDone(p, r.Spot, r.Def, r.Action); continue; }
                Refresh(p, "prop_progress");
            }
        }
        void PropsTick1()
        {
            foreach (var kv in picks.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var g = kv.Value;
                if (p == null || !p.IsConnected) { picks.Remove(kv.Key); continue; }
                if (Time.realtimeSinceStartup > g.Ends) { Msg(p, "Time is up. The lock holds."); PickEnd(p, false); continue; }
                // the wrench drifts: tension creeps up while you work
                g.Tension = Mathf.Clamp(g.Tension + UnityEngine.Random.Range(-3, 7 + g.Def.Level * 2), 0, 100);
                if (g.Tension >= 96) { PickLose(p, g, "Too much tension: the pick snapped."); continue; }
                Refresh(p, "prop_minigame");
            }
        }
        void FillPropProgress(BasePlayer p, View v)
        {
            PropRun r; if (!propRuns.TryGetValue(p.userID, out r)) { v.Bar("12uxye", 0.4); return; }
            var el = Time.realtimeSinceStartup - r.Start;
            var verb = r.Def.Verb.ToUpperInvariant(); verb = verb.EndsWith("E") ? verb.Substring(0, verb.Length - 1) : verb;
            v.Text("2nh61r", verb + "ING...").Text("ver5nf", r.Def.Name + (r.Hold ? "  (hold E)" : "")).Text("zvz9rg", Mathf.CeilToInt(Mathf.Max(0, r.Dur - el)) + "s");
            v.Bar("12uxye", el / r.Dur);
        }

        void PropDone(BasePlayer p, PropSpot s, PropDef d, string action)
        {
            if (d.CooldownMin > 0) propCool[CoolKey(s, d, p)] = Now() + d.CooldownMin * 60;
            if (action == "search" || action == "minigame") ToolWear(p, d, action);
            var got = new List<string>();
            if (action != "info")
            {
                int given = 0;
                foreach (var l in d.Loot.OrderBy(x => UnityEngine.Random.value))
                {
                    if (given >= Math.Max(1, d.Rolls) || d.Rolls == 0) break;
                    if (UnityEngine.Random.Range(0, 100) >= l.Chance) continue;
                    var n = UnityEngine.Random.Range(l.Min, l.Max + 1); if (n <= 0) continue;
                    Give(p, l.Item, n); got.Add(n + " x " + ItemNice(l.Item)); given++;
                }
                if (d.Cash > 0) { GiveCash(p, d.Cash, d.Name.ToLowerInvariant()); got.Add(Money(d.Cash)); }
                if (d.Rep > 0) { AddRep(p, d.Rep, "prop"); got.Add("+" + d.Rep + " REP"); }
                var verb = action == "search" ? "Searched" : action == "minigame" ? "Picked" : Up(d.Verb.Substring(0, 1)) + d.Verb.Substring(1).ToLowerInvariant() + "ed";
                if (action != "info") Msg(p, verb + " " + d.Name.ToLowerInvariant() + ": " + (got.Count > 0 ? string.Join(", ", got.ToArray()) : "nothing useful") + ".");
            }
            Interface.CallHook("OnBcPropDone", p, d.Id, action, s.Pos);
            QuestEvent(p, "PROP", d.Id, 1); if (d.Tag != "" && d.Tag != d.Id) QuestEvent(p, "PROP", d.Tag, 1);
            LawPropDone(p, d);
        }
        void ToolWear(BasePlayer p, PropDef d, string action)
        {
            if (action == "search" && d.Tool != "" && d.ToolUsedUp) TakeItem(p, d.Tool, 1);
        }

        // ---------- lockpick minigame
        static readonly string[] PinNo = { "u0qxtg", "mx7c2k", "0orx0e", "zg7ogz", "jsyumu" }, Driver = { "nv5l5f", "ltxfzi", "m8px0j", "pw72vj", "l6dwab" },
                                 KeyPin = { "dq1feq", "0nuqvn", "drqbgd", "qmjbia", "9ceyww" }, Spring = { "57smk2", "kkgikv", "uhsd60", "yhlv7e", "12qq33" }, PickIcons = { "5yhexg", "fhk5kt", "nmhiyi" };
        static readonly float[] PinX = { 152, 228, 304, 380, 456 };
        void PickStart(BasePlayer p, PropSpot s, PropDef d)
        {
            var lvl = Mathf.Clamp(d.Level, 1, 3); var pins = lvl == 1 ? 3 : 5;
            var lo = UnityEngine.Random.Range(30, 62); var width = lvl == 1 ? 26 : lvl == 2 ? 21 : 15;
            picks[p.userID] = new Lockpick { Spot = s, Def = d, Pins = pins, Lo = lo, Hi = lo + width, Ends = Time.realtimeSinceStartup + Mathf.Clamp(d.HoldSeconds, 10, 120), Set = new bool[pins], Tension = 15 };
            CloseTop(p); Open(p, "prop_minigame");
            if (IsAptDoorSpot(s)) ReportCrime(p, "act.property.lockpick");
        }
        int PicksLeft(BasePlayer p) { return cfg.Lockpicks.Sum(x => CountItem(p, x)); }
        void PickLose(BasePlayer p, Lockpick g, string why)
        {
            g.Lost++;
            var pick = cfg.Lockpicks.FirstOrDefault(x => CountItem(p, x) > 0);
            if (pick != null) TakeItem(p, pick, 1);
            g.Tension = 15;
            if (PicksLeft(p) == 0) { Msg(p, why + " No lockpicks left."); PickEnd(p, false); return; }
            Msg(p, why); Refresh(p, "prop_minigame");
        }
        void PickEnd(BasePlayer p, bool ok)
        {
            Lockpick g; if (!picks.TryGetValue(p.userID, out g)) return;
            picks.Remove(p.userID);
            if (Top(p) == "prop_minigame") { Hide(p, "prop_minigame"); Stack(p).Clear(); }
            Interface.CallHook("OnBcLockpick", p, g.Def.Id, ok);
            if (g.Def.Id == "citydoor") { if (ok) AaPicked(p, g.Spot); return; }   // a city door picked from the door rules (21_apsadmin.cs)
            if (!ok) { if (g.Def.CooldownMin > 0) propCool[CoolKey(g.Spot, g.Def, p)] = Now() + 60; return; }
            var door = g.Spot.Net != 0 ? BaseNetworkable.serverEntities.Find(new NetworkableId(g.Spot.Net)) as global::Door : null;
            if (door != null) { door.SetFlag(BaseEntity.Flags.Open, true); door.SendNetworkUpdateImmediate(); }
            PropDone(p, g.Spot, g.Def, "minigame");
        }
        void PropMgQuit(BasePlayer p, bool msg) { if (picks.ContainsKey(p.userID)) { if (msg) Msg(p, "You gave up on the lock."); PickEnd(p, false); } }
        void FillPropMinigame(BasePlayer p, View v)
        {
            Lockpick g; if (!picks.TryGetValue(p.userID, out g)) return;
            var where = g.Spot.Where != "" ? g.Spot.Where : g.Def.Name;
            v.Text("p04gna", where + "  -  Level " + g.Def.Level);
            for (int i = 0; i < 5; i++)
            {
                if (i >= g.Pins) { v.Hidden(PinNo[i]).Hidden(Driver[i]).Hidden(KeyPin[i]).Hidden(Spring[i]); continue; }
                var set = g.Set[i]; var active = i == g.Active;
                v.TextColor(PinNo[i], set ? CGreen : active ? COrange : CGrey);
                if (set) { v.Move(Driver[i], 0, 22).Color(Driver[i], CGreen).Move(KeyPin[i], 0, 22); }
                else if (active) v.Color(Driver[i], COrange);
            }
            var tip = g.Active < g.Pins ? PinX[g.Active] - 4 - 300 : 0; v.Move("w2bj9l", tip).Move("nk6d5c", tip);
            // tension needle and the green zone on the 336 px track starting at x 624
            v.Move("of8dij", 624 + g.Tension * 3.36f - 799);
            v.Move("d3cljf", 624 + g.Lo * 3.36f - 765).Bar("d3cljf", Mathf.Clamp01((g.Hi - g.Lo) * 3.36f / 73f));
            var inZone = g.Tension >= g.Lo && g.Tension <= g.Hi;
            v.Text("d3ct1w", g.Tension < g.Lo ? "TOO LOOSE" : g.Tension > g.Hi ? "TOO TIGHT" : "JUST RIGHT").TextColor("d3ct1w", inZone ? CGreen : g.Tension > g.Hi ? CRed : CYellow);
            var left = PicksLeft(p);
            v.Text("0fxa8h", left + (left == 1 ? " lockpick left" : " lockpicks left"));
            for (int i = 0; i < PickIcons.Length; i++) v.Color(PickIcons[i], i < left ? COrange : "1 1 1 0.12");
            v.Text("vji6iu", g.Set.Count(x => x) + "/" + g.Pins);
            v.Text("615ztp", "Time  " + Clock((long)Mathf.Max(0, g.Ends - Time.realtimeSinceStartup)));
            v.Text("4ko3cc", "Hold the needle in the green zone with TENSION and EASE, then LIFT PIN. Wrong tension breaks a pick.");
        }
        void PickCmd(BasePlayer p, string what)
        {
            Lockpick g; if (!picks.TryGetValue(p.userID, out g)) return;
            switch (what)
            {
                case "tension": g.Tension = Mathf.Min(100, g.Tension + 12); break;
                case "ease": g.Tension = Mathf.Max(0, g.Tension - 12); break;
                case "quit": PropMgQuit(p, true); return;
                case "pick":
                    if (g.Tension < g.Lo || g.Tension > g.Hi) { PickLose(p, g, g.Tension < g.Lo ? "Too loose: the pin fell back and the pick slipped." : "Too tight: the pick snapped."); return; }
                    g.Set[g.Active] = true; g.Active++;
                    g.Lo = Mathf.Clamp(g.Lo + UnityEngine.Random.Range(-12, 13), 20, 75); g.Hi = g.Lo + (g.Def.Level == 1 ? 26 : g.Def.Level == 2 ? 21 : 15);
                    if (g.Active >= g.Pins) { Msg(p, "Click. The lock opens."); PickEnd(p, true); return; }
                    break;
            }
            Refresh(p, "prop_minigame");
        }
        bool IsAptDoorSpot(PropSpot s) { return s.Net != 0 && doorByNet.ContainsKey(s.Net) && apsData.Doors[doorByNet[s.Net]].Apt != 0; }

        // ---------- prop_action
        void FillPropAction(BasePlayer p, View v)
        {
            PropSpot s; if (!propLooking.TryGetValue(p.userID, out s)) return;
            var d = PDef(s.Def); if (d == null) return;
            v.Text("hiwjxr", Up(d.Name)).Text("461s2v", s.Where != "" ? s.Where : ZoneName(TopZoneAt(s.Pos) ?? "") ?? "");
            var quest = QuestWants(p, "PROP", d.Id, d.Tag);
            v.Text("wpp8tu", quest ? "QUEST" : "PROP");
            Action<string, string, string, string, string, string> tile = (root, act, verbId, timeId, toolId, verb) =>
            {
                if (!d.Actions.Contains(act)) { v.Hidden(root); return; }
                var miss = MissingTool(p, d, act);
                v.Text(verbId, verb).Text(timeId, act == "minigame" ? Mathf.Clamp(d.HoldSeconds, 10, 120) + "s" : d.HoldSeconds + "s");
                v.Text(toolId, miss != null ? "Need: " + miss : act == "minigame" ? "Lockpick x1" : d.Tool != "" ? ItemNice(d.Tool) : "Bare hands").TextColor(toolId, miss != null ? CRed : CGrey);
                v.Command(root, miss != null ? "bcp.c prop need " + act : "bcp.c prop use " + act);
                if (miss != null) v.Color(root, "0.2 0.2 0.2 0.6");
            };
            tile("22pyzu", "search", "lyfasu", "u9189i", "odk93r", "SEARCH");
            var holdIsClean = d.Verb.ToUpperInvariant() == "CLEAN";
            if (holdIsClean) { v.Hidden("8owu1q"); tile("hwsub8", "hold", "c99saw", "lh6qkw", "mqmata", "CLEAN"); }
            else { v.Hidden("hwsub8"); tile("8owu1q", "hold", "aybb69", "ztgjc7", "fz9vn9", Up(d.Verb)); }
            tile("f0gg9l", "minigame", "rz83b4", "suv2be", "n3wmne", "PICK LOCK");
            v.Text("qpd2qt", (d.CooldownMin > 0 ? "Cooldown " + d.CooldownMin + "m after use" : "No cooldown") + (quest ? "  -  counts for your quest" : ""));
        }

        void CmdProp(BasePlayer p, string[] a)
        {
            var w = Arg(a, 0);
            if (w == "use") { PropSpot s; if (!propLooking.TryGetValue(p.userID, out s)) { Msg(p, "Look at the prop again."); CloseTop(p); return; } PropStart(p, s, PDef(s.Def), Arg(a, 1)); return; }
            if (w == "need") { Msg(p, "You don't have the tool for that yet."); return; }
            if (w == "mg") { PickCmd(p, Arg(a, 1)); return; }
            if (!IsAdmin(p)) { Msg(p, "Look at a prop and press E."); return; }
            PropAdmin(p, a);
        }

        // ---------- prop_admin
        PropDef PropSel(BasePlayer p) { string id; return propSel.TryGetValue(p.userID, out id) ? PDef(id) : null; }
        void PropAdmin(BasePlayer p, string[] a)
        {
            var d = PropSel(p); var w = Arg(a, 0);
            switch (w)
            {
                case "": case "admin": break;
                case "select": if (PDef(Arg(a, 1)) != null) { propSel[p.userID] = Arg(a, 1); propUndo[p.userID] = JsonConvert.SerializeObject(PDef(Arg(a, 1))); } break;
                case "find": propFind[p.userID] = Rest(a, 1).ToLowerInvariant(); break;
                case "new":
                {
                    var n = 1; while (PDef("new-prop-" + n) != null) n++;
                    d = new PropDef { Id = "new-prop-" + n, Name = "New prop " + n, AllOfType = false, Loot = { new LootLine { Item = "scrap", Min = 1, Max = 3, Chance = 60 } } };
                    propData.Defs.Add(d); propSel[p.userID] = d.Id; propUndo[p.userID] = JsonConvert.SerializeObject(d); break;
                }
                case "mark": PropMark(p, Arg(a, 1)); break;
                case "set":
                    if (d == null) { Msg(p, "Select a prop def first."); break; }
                    PropSet(p, d, Arg(a, 1), Rest(a, 2)); break;
                case "toggle":
                    if (d == null) break;
                    switch (Arg(a, 1)) { case "enabled": d.Enabled = !d.Enabled; break; case "perplayer": d.PerPlayer = !d.PerPlayer; break; case "questonly": d.QuestOnly = !d.QuestOnly; break; case "alloftype": d.AllOfType = !d.AllOfType; break; case "toolused": d.ToolUsedUp = !d.ToolUsedUp; break; }
                    break;
                case "loot":
                {
                    if (d == null) break;
                    if (Arg(a, 1) == "add") { if (d.Loot.Count >= 4) Msg(p, "The editor shows 4 loot lines; remove one first."); else d.Loot.Add(new LootLine { Item = "scrap", Min = 1, Max = 1, Chance = 50 }); break; }
                    var i = ArgInt(a, 1) - 1; if (i < 0 || i >= d.Loot.Count) break;
                    var l = d.Loot[i]; var val = Rest(a, 3); int n;
                    switch (Arg(a, 2))
                    {
                        case "remove": d.Loot.RemoveAt(i); break;
                        case "item": if (ItemManager.FindItemDefinition(val) != null) l.Item = val; else Msg(p, "No item called '" + val + "'."); break;
                        case "min": if (int.TryParse(val, out n) && n >= 0 && n <= 10000) l.Min = n; break;
                        case "max": if (int.TryParse(val, out n) && n >= 0 && n <= 10000) l.Max = n; break;
                        case "chance": if (int.TryParse(val, out n) && n >= 0 && n <= 100) l.Chance = n; else Msg(p, "Chance is 0-100."); break;
                    }
                    if (l.Max < l.Min) l.Max = l.Min;
                    break;
                }
                case "tp":
                {
                    if (d == null) break;
                    var list = propSpots.Values.Where(x => x.Def == d.Id).OrderBy(x => x.Id).ToList();
                    if (list.Count == 0) { Msg(p, "No spots for " + d.Name + " yet. Look at one and MARK PROP I LOOK AT."); break; }
                    int i; propTpIndex.TryGetValue(p.userID, out i); i = (i + 1) % list.Count; propTpIndex[p.userID] = i;
                    Teleport(p, list[i].Pos + Vector3.up * 0.2f + (p.transform.position - list[i].Pos).normalized * 1.5f);
                    Msg(p, d.Name + " spot " + (i + 1) + " of " + list.Count + "."); break;
                }
                case "unmark":
                {
                    var s = PropAimed(p); if (s == null) { Msg(p, "Look at a marked prop."); break; }
                    propSpots.Remove(s.Id); PropGridBuild(); Msg(p, "Spot removed."); break;
                }
                case "delete":
                    if (d == null) break;
                    if (Now() - propDeleteArm > 10) { propDeleteArm = Now(); Msg(p, "Click DELETE DEF again within 10 s to delete " + d.Name + " and its spots."); break; }
                    propDeleteArm = 0; propData.Defs.Remove(d);
                    foreach (var s in propSpots.Values.Where(x => x.Def == d.Id).ToList()) propSpots.Remove(s.Id);
                    PropGridBuild(); propSel.Remove(p.userID); PropsSave(true); Log("props", p.displayName + " deleted prop def " + d.Id); break;
                case "revert":
                {
                    string js; if (d == null || !propUndo.TryGetValue(p.userID, out js)) break;
                    var old = JsonConvert.DeserializeObject<PropDef>(js); var i = propData.Defs.IndexOf(d); if (i >= 0) propData.Defs[i] = old; Msg(p, "Reverted."); break;
                }
                case "save":
                    if (d != null) { propUndo[p.userID] = JsonConvert.SerializeObject(d); }
                    PropsScan(); PropsSave(true); Msg(p, "Prop defs saved. " + propSpots.Count + " spots on the map."); Log("props", p.displayName + " saved prop def " + (d != null ? d.Id : "")); break;
                default: Msg(p, "Prop admin: /propadmin"); break;
            }
            Open(p, "prop_admin"); Refresh(p, "prop_admin");
        }
        void PropSet(BasePlayer p, PropDef d, string field, string val)
        {
            int n;
            switch (field)
            {
                case "name": if (val.Length > 0 && val.Length <= 28) d.Name = val; break;
                case "verb": if (val.Length > 0 && val.Length <= 10) d.Verb = val.ToUpperInvariant(); break;
                case "tag": d.Tag = val.ToLowerInvariant().Replace(' ', '-'); break;
                case "tool": d.Tool = val == "-" || val == "none" ? "" : val; break;
                case "info": d.Info = val; break;
                case "hold": if (int.TryParse(val, out n) && n >= 1 && n <= 60) d.HoldSeconds = n; else Msg(p, "Hold seconds: 1-60."); break;
                case "cooldown": if (int.TryParse(val, out n) && n >= 0 && n <= 1440) d.CooldownMin = n; else Msg(p, "Cooldown minutes: 0-1440."); break;
                case "rolls": if (int.TryParse(val, out n) && n >= 0 && n <= 10) d.Rolls = n; else Msg(p, "Loot rolls: 0-10."); break;
                case "cash": if (int.TryParse(val, out n) && n >= 0 && n <= 100000) d.Cash = n; break;
                case "rep": if (int.TryParse(val, out n) && n >= 0 && n <= 10000) d.Rep = n; break;
                case "distance": float f; if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 1 && f <= 6) d.UseDistance = f; else Msg(p, "Distance: 1-6 m."); break;
                case "level": if (int.TryParse(val, out n) && n >= 1 && n <= 3) d.Level = n; break;
                case "action":
                    if (!new[] { "search", "hold", "minigame", "info" }.Contains(val)) break;
                    if (d.Actions.Contains(val)) { if (d.Actions.Count > 1) d.Actions.Remove(val); } else d.Actions.Add(val);
                    break;
            }
        }
        void PropMark(BasePlayer p, string defId)
        {
            RaycastHit hit;
            if (!Physics.Raycast(p.eyes.HeadRay(), out hit, 8f, LookMask, QueryTriggerInteraction.Ignore)) { Msg(p, "Look at a prop within 8 m."); return; }
            var d = defId != "" ? PDef(defId) : PropSel(p);
            if (d == null) { Msg(p, "Select a def first (or /prop mark <def id>)."); return; }
            var ent = hit.GetEntity();
            var name = ent != null ? ent.PrefabName : hit.collider != null ? hit.collider.transform.root.name : "";
            var pos = ent != null ? ent.transform.position : hit.point;
            var s = new PropSpot { Id = propData.NextSpot++, Def = d.Id, X = pos.x, Y = pos.y, Z = pos.z, Net = ent != null && ent.net != null ? ent.net.ID.Value : 0, Where = ZoneName(TopZoneAt(pos) ?? "") ?? "" };
            propSpots[s.Id] = s; PropGridBuild();
            if (d.AllOfType && name != "" && !d.Match.Contains(name)) { d.Match.Add(name.ToLowerInvariant()); PropsScan(); }
            PropsSave(true);
            Msg(p, "Marked " + d.Name + " here" + (name != "" ? " (" + System.IO.Path.GetFileNameWithoutExtension(name) + ")" : "") + ". " + propSpots.Values.Count(x => x.Def == d.Id) + " spots now.");
            Log("props", p.displayName + " marked a " + d.Id + " spot");
        }
        void FillPropAdmin(BasePlayer p, View v)
        {
            string find; propFind.TryGetValue(p.userID, out find); find = find ?? "";
            var list = propData.Defs.Where(x => find == "" || x.Id.Contains(find) || x.Name.ToLowerInvariant().Contains(find)).ToList();
            v.Text("a59dk6", "PROP DEFS (" + propData.Defs.Count + ")").Input("q4u34o", find);
            var rows = new[] { new[] { "wqvw8b", "9u941m", "7085nj", "zdu8bi" }, new[] { "zlxr05", "h1axv6", "b7ai3p", "rhs1za" }, new[] { "2tuzm0", "waqmgz", "6kn3wq", "89z9jy" },
                               new[] { "c2sydp", "wd8xsq", "8qavv6", "c9fudk" }, new[] { "b4v3no", "0uwo17", "xrwguq", "5sodsx" }, new[] { "2b7dk6", "24f0fs", "ibioai", "ia5fg6" } };
            var d = PropSel(p);
            if (d == null && list.Count > 0) { d = list[0]; propSel[p.userID] = d.Id; propUndo[p.userID] = JsonConvert.SerializeObject(d); }
            for (int i = 0; i < rows.Length; i++)
            {
                if (i >= list.Count) { v.Hidden(rows[i][0]); continue; }
                var x = list[i]; var n = propSpots.Values.Count(s => s.Def == x.Id);
                v.Command(rows[i][0], "bcp.c prop select " + x.Id).Color(rows[i][0], d == x ? "1 0.478 0.102 0.25" : "1 1 1 0.04");
                v.Text(rows[i][1], x.Name + (x.Enabled ? "" : "  (off)")).Text(rows[i][2], x.Id).Text(rows[i][3], n + (n == 1 ? " spot" : " spots"));
            }
            if (list.Count > rows.Length) v.Text("a59dk6", "PROP DEFS (" + propData.Defs.Count + ")  -  search to see more");
            if (d == null) { v.Text("k3oz0p", "DETAILS  -  pick a def"); return; }
            v.Text("k3oz0p", "DETAILS  -  " + Up(d.Id));
            v.Input("weimnl", d.Name).Input("1cqkza", d.Verb).Input("xujtg7", d.Tag);
            Action<string, string, bool> tog = (btn, txt, on) => v.Color(btn, on ? CGreen : "0.3 0.3 0.32 1").TextColor(txt, on ? CWhite : CGrey);
            tog("7lxhau", "1e6672", d.Enabled); tog("iwky0s", "u011ha", d.PerPlayer); tog("zm6bbf", "a0n3ft", d.QuestOnly); tog("v2q11w", "l09jwr", d.AllOfType);
            v.Color("9qenxb", Tab(d.Actions.Contains("search"))).Color("hg3b1q", Tab(d.Actions.Contains("hold"))).Color("9wtg5a", Tab(d.Actions.Contains("minigame"))).Color("to9rw5", Tab(d.Actions.Contains("info")));
            v.Text("b2kngr", d.Tool != "" ? "Needs " + ItemNice(d.Tool) : "Repair / clean bar");
            v.Input("zvyfxq", d.HoldSeconds.ToString()).Input("ozo0pf", d.CooldownMin.ToString()).Input("mody8q", d.Rolls.ToString());
            v.Color("hgdh6q", Tab(d.Level == 1)).Color("0jnwjh", Tab(d.Level == 2)).Color("nlgdn3", Tab(d.Level == 3));
            var lines = new[] { new[] { "eraydb", "97o2ql", "0an1dx", "455xig", "jy87kh" }, new[] { "79tr8x", "d7lr3f", "xvku0l", "1xsyre", "o23ko3" }, new[] { "fj65dj", "3plt11", "f6f3xx", "je6fjh", "1ysyvu" }, new[] { "lppvyg", "3yzxee", "lmxzi5", "d9jk7k", "wvpni3" } };
            for (int i = 0; i < 4; i++)
            {
                if (i >= d.Loot.Count) { foreach (var id in lines[i]) v.Hidden(id); continue; }
                var l = d.Loot[i];
                v.Input(lines[i][0], l.Item).Input(lines[i][1], l.Min.ToString()).Input(lines[i][2], l.Max.ToString()).Input(lines[i][3], l.Chance.ToString());
            }
            v.Hidden("ynqkpe", d.Loot.Count >= 4);
            var empty = d.Loot.Count == 0 || d.Rolls == 0 ? 100 : (int)Math.Round(100 * d.Loot.Aggregate(1.0, (acc, l) => acc * (1 - l.Chance / 100.0)));
            v.Text("id5v0e", d.Rolls == 0 ? "No loot (cash " + Money(d.Cash) + ", " + d.Rep + " REP)" : "Empty searches ~" + empty + "%" + (d.Cash > 0 ? "  +" + Money(d.Cash) : ""));
        }
