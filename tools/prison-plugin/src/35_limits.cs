        // Limits: max per deployable and a storage-points budget per player (limits_mine, limits_admin).
        class LimitRule { public string Short = "", Name = "", Group = "storage"; public int Max = -1, Pts; }
        class LimitFile { public int Base = 15; [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<int> Perk = new List<int> { 10, 20, 30 }; public List<LimitRule> Rules = new List<LimitRule>(); }
        LimitFile limitData;
        int limitsOver;
        class Placed { public ulong Owner; public string Short; }
        readonly Dictionary<ulong, Placed> placed = new Dictionary<ulong, Placed>();          // entity net id -> owner, item
        readonly Dictionary<ulong, Dictionary<string, int>> placedBy = new Dictionary<ulong, Dictionary<string, int>>();
        readonly Dictionary<string, string> prefabToItem = new Dictionary<string, string>();
        class LimView { public string Tab = "all", Find = ""; public int Page; }
        readonly Dictionary<ulong, LimView> limViews = new Dictionary<ulong, LimView>();
        long limitResetArm;

        LimitRule Rule(string shortname) { return limitData.Rules.FirstOrDefault(r => r.Short == shortname); }
        List<LimitRule> LimitPresets()
        {
            Func<string, string, string, int, int, LimitRule> R = (s, n, g, m, pt) => new LimitRule { Short = s, Name = n, Group = g, Max = m, Pts = pt };
            return new List<LimitRule>
            {
                R("box.wooden.large", "Large wood box", "storage", -1, 3), R("box.wooden", "Wood box", "storage", -1, 1), R("stash.small", "Small stash", "storage", 3, 1),
                R("fridge", "Fridge", "storage", 1, 2), R("locker", "Locker", "storage", 1, 3), R("coffin.storage", "Coffin", "storage", 1, 2),
                R("workbench1", "Workbench", "crafting", 1, 0), R("workbench2", "Workbench L2", "crafting", 1, 0), R("workbench3", "Workbench L3", "crafting", 1, 0),
                R("furnace", "Furnace", "crafting", 2, 0), R("furnace.large", "Large furnace", "crafting", 1, 0), R("small.oil.refinery", "Oil refinery", "crafting", 1, 0),
                R("autoturret", "Auto turret", "defence", 0, 0), R("guntrap", "Shotgun trap", "defence", 2, 0), R("trap.bear", "Bear trap", "defence", 2, 0), R("trap.landmine", "Land mine", "defence", 0, 0),
                R("flameturret", "Flame turret", "defence", 0, 0), R("samsite", "SAM site", "defence", 0, 0),
                R("sleepingbag", "Sleeping bag", "living", 3, 0), R("bed", "Bed", "living", 1, 0), R("planter.large", "Large planter", "living", 4, 0), R("planter.small", "Small planter", "living", 4, 0),
                R("composter", "Composter", "living", 1, 0), R("vending.machine", "Vending machine", "living", 1, 0),
            };
        }

        void LimitsInit()
        {
            Route("limits", CmdLimits);
            Route("limitsadmin", (p, a) => Open(p, "limits_admin"), true);
            Fill("limits_mine", FillLimitsMine); Fill("limits_admin", FillLimitsAdmin);
            LimitsLoad();
        }
        void LimitsLoad()
        {
            limitData = DataExists("limits") ? Load<LimitFile>("limits") : new LimitFile();
            if (limitData.Rules.Count == 0) { limitData.Rules = LimitPresets(); LimitsSave(true); }
            while (limitData.Perk.Count < 3) limitData.Perk.Add(limitData.Perk.Count * 10 + 10);
        }
        void LimitsSave(bool force) { Save("limits", limitData); }
        void LimitsStart()
        {
            foreach (var def in ItemManager.itemList)
            {
                var dep = def.GetComponent<ItemModDeployable>();
                if (dep != null && dep.entityPrefab != null && !string.IsNullOrEmpty(dep.entityPrefab.resourcePath)) prefabToItem[dep.entityPrefab.resourcePath] = def.shortname;
            }
            placed.Clear(); placedBy.Clear();
            foreach (var e in BaseNetworkable.serverEntities.OfType<BaseEntity>().ToList())
            {
                if (e == null || e.net == null || e.OwnerID == 0 || e.OwnerID <= 76561197960265728UL) continue;
                string sn; if (prefabToItem.TryGetValue(e.PrefabName ?? "", out sn)) Count(e, e.OwnerID, sn);
            }
            LimitsRecount();
        }
        void Count(BaseEntity e, ulong owner, string sn)
        {
            placed[e.net.ID.Value] = new Placed { Owner = owner, Short = sn };
            Dictionary<string, int> m; if (!placedBy.TryGetValue(owner, out m)) placedBy[owner] = m = new Dictionary<string, int>();
            int n; m.TryGetValue(sn, out n); m[sn] = n + 1;
        }
        int PlacedCount(ulong id, string sn) { Dictionary<string, int> m; int n; return placedBy.TryGetValue(id, out m) && m.TryGetValue(sn, out n) ? n : 0; }
        int StorageUsed(ulong id)
        {
            Dictionary<string, int> m; if (!placedBy.TryGetValue(id, out m)) return 0;
            int sum = 0; foreach (var kv in m) { var r = Rule(kv.Key); if (r != null) sum += r.Pts * kv.Value; }
            return sum;
        }
        int FootlockerRank(ulong id) { return Mathf.Clamp(SkillRank(id, "cellblock.footlocker"), 0, 3); }
        int BudgetFor(int baseBudget, int rank) { return rank <= 0 ? baseBudget : baseBudget + Mathf.RoundToInt(baseBudget * limitData.Perk[rank - 1] / 100f); }
        // the renter's door can set its own base (rule "storage"); Footlocker works as before, Stash / Hoarder (storage.extra) add on top
        int StorageBudget(ulong id)
        {
            var apt = AptOf(id); var d = apt != null ? DoorOf(apt) : null; int b = d != null && RI(d, "storage") > 0 ? RI(d, "storage") : limitData.Base;
            double more = Math.Max(0, Effect(id, "storage.extra") - FootlockerRank(id) * 10.0);
            return BudgetFor(b, FootlockerRank(id)) + (int)Math.Round(b * more / 100.0);
        }
        void LimitsRecount() { limitsOver = placedBy.Keys.Count(id => StorageUsed(id) > StorageBudget(id)); }

        // ---------- hooks: block over-limit placing, count what gets placed and destroyed
        object CanBuild(Planner planner, Construction prefab, Construction.Target target)
        {
            var p = planner?.GetOwnerPlayer(); if (p == null || !Real(p)) return null;
            var item = planner.GetItem(); if (item == null) return null;
            if (!IsAdmin(p) && InEntranceZone(target.GetWorldPosition(), false)) { Msg(p, "Nothing can be placed in the airlock or the first squares behind it: the entrance stays clear."); return false; }
            var va = AptAt(target.GetWorldPosition()); if (!IsAdmin(p) && va != null && va.Venue) { Msg(p, "This room belongs to the city: nothing can be placed here."); return false; }
            var zoneBlock = ZoneBuildBlock(p, item.info.shortname, prefab); if (zoneBlock != null) { Msg(p, zoneBlock); return false; }
            if (permission.UserHasPermission(p.UserIDString, PermBypassLimits)) return null;
            var r = Rule(item.info.shortname); if (r == null) return null;
            if (r.Max == 0) { Msg(p, r.Name + " is banned in Brick's City."); return false; }
            var have = PlacedCount(p.userID, r.Short);
            if (r.Max > 0 && have >= r.Max) { Msg(p, "Limit reached: " + have + " / " + r.Max + " " + r.Name + ". /limits shows yours."); return false; }
            if (r.Pts > 0)
            {
                var used = StorageUsed(p.userID); var budget = StorageBudget(p.userID);
                if (used + r.Pts > budget) { Msg(p, "Not enough storage points: " + r.Name + " costs " + r.Pts + ", you have " + (budget - used) + " of " + budget + " free. The Footlocker skill adds more."); return false; }
            }
            return null;
        }
        void OnEntityBuilt(Planner plan, GameObject go)
        {
            var p = plan?.GetOwnerPlayer(); var e = go != null ? go.ToBaseEntity() : null;
            if (p == null || e == null || e.net == null || !Real(p)) return;
            var item = plan.GetItem(); if (item == null) return;
            var sn = item.info.shortname;
            if (Rule(sn) != null || prefabToItem.ContainsKey(e.PrefabName ?? "")) { Count(e, p.userID, sn); if (Rule(sn) != null && Rule(sn).Pts > 0) LimitsRecount(); }
            QuestEvent(p, "PLACE", sn, 1);
        }
        void LimitsKill(BaseNetworkable ent)
        {
            if (ent == null || ent.net == null) return;
            Placed pl; if (!placed.TryGetValue(ent.net.ID.Value, out pl)) return;
            placed.Remove(ent.net.ID.Value);
            Dictionary<string, int> m; if (placedBy.TryGetValue(pl.Owner, out m)) { int n; if (m.TryGetValue(pl.Short, out n)) { if (n <= 1) m.Remove(pl.Short); else m[pl.Short] = n - 1; } }
        }

        // ---------- /limits
        void CmdLimits(BasePlayer p, string[] a)
        {
            var w = Arg(a, 0);
            if (w == "" || !IsAdmin(p)) { Open(p, "limits_mine"); return; }
            var v = LimV(p); LimitRule r; int n;
            switch (w)
            {
                case "admin": break;
                case "tab": v.Tab = Arg(a, 1, "all"); v.Page = 0; break;
                case "page": v.Page = Math.Max(0, v.Page + (Arg(a, 1) == "-1" ? -1 : 1)); break;
                case "find":
                {
                    v.Find = Rest(a, 1).ToLowerInvariant(); v.Page = 0;
                    var def = ItemManager.FindItemDefinition(v.Find);
                    if (def != null && Rule(def.shortname) == null && def.GetComponent<ItemModDeployable>() != null)
                    { limitData.Rules.Add(new LimitRule { Short = def.shortname, Name = def.displayName.english, Group = "other", Max = -1 }); Msg(p, "Added a rule for " + def.displayName.english + " (no limit yet)."); Log("limits", p.displayName + " added a rule for " + def.shortname); }
                    break;
                }
                case "set":
                    r = Rule(Arg(a, 1)); if (r == null) break;
                    if (!int.TryParse(Arg(a, 3), out n)) { Msg(p, "Type a whole number."); break; }
                    if (Arg(a, 2) == "max") { if (n < -1 || n > 1000) { Msg(p, "Max: -1 (no limit), 0 (banned) or 1-1000."); break; } r.Max = n; }
                    else if (Arg(a, 2) == "pts") { if (n < 0 || n > 100) { Msg(p, "Points: 0-100."); break; } r.Pts = n; }
                    Log("limits", p.displayName + " set " + r.Short + " " + Arg(a, 2) + " " + n); LimitsRecount(); break;
                case "ban":
                    r = Rule(Arg(a, 1)); if (r == null) break;
                    r.Max = r.Max == 0 ? -1 : 0; Log("limits", p.displayName + (r.Max == 0 ? " banned " : " unbanned ") + r.Short); break;
                case "budget":
                    if (Arg(a, 1) == "+") limitData.Base = Math.Min(500, limitData.Base + 1);
                    else if (Arg(a, 1) == "-") limitData.Base = Math.Max(0, limitData.Base - 1);
                    else if (Arg(a, 1) == "set" && int.TryParse(Arg(a, 2), out n) && n >= 0 && n <= 500) limitData.Base = n;
                    LimitsRecount(); break;
                case "perk":
                {
                    var i = ArgInt(a, 1) - 1; if (i < 0 || i > 2 || !int.TryParse(Arg(a, 2), out n) || n < 0 || n > 300) { Msg(p, "Footlocker bonus: 0-300 %."); break; }
                    limitData.Perk[i] = n; LimitsRecount(); break;
                }
                case "reset":
                    if (Now() - limitResetArm > 5) { limitResetArm = Now(); Msg(p, "Click RESET TO DEFAULTS again within 5 s to put every rule back."); break; }
                    limitResetArm = 0; limitData.Rules = LimitPresets(); limitData.Base = 15; limitData.Perk = new List<int> { 10, 20, 30 }; LimitsSave(true); LimitsRecount();
                    Log("limits", p.displayName + " reset limits to defaults"); Msg(p, "Limits back to defaults."); break;
                case "who":
                {
                    var t = FindOnline(Rest(a, 1));
                    if (t == null) { Msg(p, "Type /limits who <player name>."); break; }
                    Dictionary<string, int> m; placedBy.TryGetValue(t.userID, out m);
                    Msg(p, t.displayName + ": " + StorageUsed(t.userID) + " / " + StorageBudget(t.userID) + " storage points. " + (m == null || m.Count == 0 ? "Nothing placed." : string.Join(", ", m.Select(kv => kv.Value + " " + kv.Key).ToArray())));
                    break;
                }
                case "save": LimitsSave(true); Msg(p, "Limits saved."); Log("limits", p.displayName + " saved limits"); break;
                case "mine": Open(p, "limits_mine"); return;
            }
            Open(p, "limits_admin"); Refresh(p, "limits_admin");
        }
        LimView LimV(BasePlayer p) { LimView v; if (!limViews.TryGetValue(p.userID, out v)) limViews[p.userID] = v = new LimView(); return v; }

        static string LimText(int have, int max) { return max == 0 ? "BANNED" : max < 0 ? (have > 0 ? have + " placed" : "NO LIMIT") : have + " / " + max; }
        void FillLimitsMine(BasePlayer p, View v)
        {
            var rows = new[] {
                new[] { "box.wooden.large", "qa5s4j", "higaqj", "5mu9vx" }, new[] { "stash.small", "b5ahwb", "npkhqe", "uxwr9y" }, new[] { "fridge", "onjuxy", "15xamw", "dxarz3" }, new[] { "locker", "p2vxer", "67qiuj", "ll417g" },
                new[] { "workbench1", "ey2udm", "swqahq", "" }, new[] { "furnace", "prvy01", "wvefkp", "" }, new[] { "furnace.large", "fmrs2m", "almv6r", "" }, new[] { "small.oil.refinery", "8uhyqv", "q6rqaq", "" },
                new[] { "autoturret", "7p630w", "xvkepj", "" }, new[] { "guntrap", "ggzgst", "ux0gdb", "" }, new[] { "trap.bear", "c4yc1p", "sq9gdu", "" }, new[] { "trap.landmine", "ireoem", "24bhda", "" },
                new[] { "sleepingbag", "1kjyoi", "byj47b", "" }, new[] { "bed", "9849th", "1onm45", "" }, new[] { "planter.large", "loc4u7", "isbuwt", "" }, new[] { "composter", "tfamo1", "vkdonm", "" } };
            var bypass = permission.UserHasPermission(p.UserIDString, PermBypassLimits);
            foreach (var r in rows)
            {
                var rule = Rule(r[0]); var have = PlacedCount(p.userID, r[0]);
                if (rule == null) { v.Text(r[2], have > 0 ? have + " placed" : "NO LIMIT").TextColor(r[2], CGrey); if (r[3] != "") v.Text(r[3], "-"); continue; }
                v.Text(r[1], rule.Name);
                var max = bypass ? -1 : rule.Max;
                v.Text(r[2], LimText(have, max)).TextColor(r[2], max == 0 ? CRed : max > 0 && have >= max ? CYellow : CWhite);
                if (r[3] != "") v.Text(r[3], rule.Pts + (rule.Pts == 1 ? " pt" : " pts"));
            }
            int used = StorageUsed(p.userID), budget = StorageBudget(p.userID), rank = FootlockerRank(p.userID);
            var large = Rule("box.wooden.large");
            v.Text("pyllng", used + "/" + budget).TextColor("pyllng", used > budget ? CRed : CWhite);
            v.Text("ec6dbu", Math.Max(0, budget - used) + " points free" + (large != null && large.Pts > 0 ? "  -  a large box costs " + large.Pts : ""));
            v.Text("9oowgz", limitData.Base + " pts");
            v.Text("8narze", rank > 0 ? "FOOTLOCKER RANK " + rank : "FOOTLOCKER").Text("pp7dyl", "+" + (budget - limitData.Base) + " pt" + (budget - limitData.Base == 1 ? "" : "s"));
            v.Text("utj5oo", budget + " pts");
            v.Text("y9voj7", "+" + limitData.Perk[0] + "%").Text("5i0nmk", "+" + limitData.Perk[1] + "%").Text("5pzg0c", "+" + limitData.Perk[2] + "%");
            v.TextColor("q4zzld", rank >= 1 ? CGreen : CGrey).TextColor("49p0p5", rank >= 2 ? CGreen : CGrey).TextColor("yra2yb", rank >= 3 ? CGreen : CGrey);
            if (bypass) v.Text("2f250k", "You have bypass: no limits apply to you");
        }
        void FillLimitsAdmin(BasePlayer p, View v)
        {
            var lv = LimV(p);
            var list = limitData.Rules.Where(r => (lv.Tab == "all" || (lv.Tab == "limited" && r.Max >= 0) || (lv.Tab == "storage" && r.Pts > 0))
                                                 && (lv.Find == "" || r.Short.Contains(lv.Find) || r.Name.ToLowerInvariant().Contains(lv.Find))).ToList();
            var rows = new[] {
                new[] { "kvg91c", "u8s1op", "9yp4iu", "le2dmv", "ecwxqe" }, new[] { "tso1or", "gvvec2", "5qnrl0", "7gy60d", "mktf2d" }, new[] { "k3wtb9", "1778s2", "2y3w0k", "8wk9ei", "zdzz04" },
                new[] { "qr08hb", "u34brp", "lfsddt", "ks0brc", "ujkm8o" }, new[] { "ohpz56", "rf10zu", "th7d52", "cgo0os", "2hqca6" }, new[] { "3d2twj", "05o5oj", "x3e0vw", "tt3cm5", "4uwoos" },
                new[] { "0rg9ln", "lvq2gt", "640q5g", "qek7vd", "99v8dx" }, new[] { "l3d4wm", "yrxxeh", "efa61w", "k3n7lg", "0ogj4y" }, new[] { "am0aob", "drpqye", "633ggk", "tj3qou", "e54c4a" },
                new[] { "eq5h5h", "jly3rb", "s67bx9", "7x5rx8", "75ktv1" } };
            var pages = Math.Max(1, (list.Count + rows.Length - 1) / rows.Length); lv.Page = Mathf.Clamp(lv.Page, 0, pages - 1);
            for (int i = 0; i < rows.Length; i++)
            {
                var k = lv.Page * rows.Length + i; var r = rows[i];
                if (k >= list.Count) { foreach (var id in r) v.Hidden(id); continue; }
                var rule = list[k];
                v.Text(r[0], rule.Name).Text(r[1], rule.Short);
                v.Input(r[2], rule.Max.ToString()).Command(r[2], "bcp.c limits set " + rule.Short + " max").TextColor(r[2], rule.Max == 0 ? CRed : CWhite);
                v.Input(r[3], rule.Pts.ToString()).Command(r[3], "bcp.c limits set " + rule.Short + " pts");
                v.Command(r[4], "bcp.c limits ban " + rule.Short).Color(r[4], rule.Max == 0 ? CRed : "0.3 0.3 0.32 1");
            }
            v.Color("24jk9c", Tab(lv.Tab == "all")).Command("24jk9c", "bcp.c limits tab all");
            v.Color("raw7j2", Tab(lv.Tab == "limited")).Command("raw7j2", "bcp.c limits tab limited");
            v.Color("8aiuyc", Tab(lv.Tab == "storage")).Command("8aiuyc", "bcp.c limits tab storage");
            v.Input("kul6fv", lv.Find);
            v.Text("8t267g", "-1 = no limit   0 = banned   Points 0 = not storage   -   page " + (lv.Page + 1) + " / " + pages + "   -   type a shortname in search to add a rule");
            v.Input("o5o5ny", limitData.Base.ToString());
            var large = Rule("box.wooden.large");
            v.Text("riejql", limitData.Base + " points = " + (large != null && large.Pts > 0 ? limitData.Base / large.Pts + " large boxes on day 1" : "no box limit"));
            v.Input("6bbbgx", limitData.Perk[0].ToString()).Input("hrqv4l", limitData.Perk[1].ToString()).Input("nyviy9", limitData.Perk[2].ToString());
            v.Text("s0rpva", BudgetFor(limitData.Base, 1) + " pts").Text("9nans7", BudgetFor(limitData.Base, 2) + " pts").Text("e2mk19", BudgetFor(limitData.Base, 3) + " pts");
            v.Text("aq20pu", "Max per player and storage points per deployable  -  " + limitsOver + " players over budget");
        }
