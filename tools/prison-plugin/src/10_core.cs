        // Core: cash, REP entry point, welcome/intake, hub, help, main HUD, control room and /bca setup.
        long GetCash(ulong id) { return D(id).Cash; }
        bool TakeCash(BasePlayer p, long n, string reason)
        {
            if (n <= 0) return true;
            var d = D(p); if (d.Cash < n) return false;
            d.Cash -= n; CashNote(d, -n, reason); HudDirty(p); return true;
        }
        void GiveCash(BasePlayer p, long n, string reason) { if (p == null || n <= 0) return; var d = D(p); d.Cash += n; CashNote(d, n, reason); HudDirty(p); }
        void GiveCash(ulong id, long n, string reason) { var p = BasePlayer.FindByID(id); if (p != null) { GiveCash(p, n, reason); return; } var d = D(id); d.Cash += n; CashNote(d, n, reason); }
        void CashNote(PData d, long n, string reason)
        {
            var day = DateTime.Now.ToString("yyyy-MM-dd");
            if (d.CashDay != day) { d.CashDay = day; d.CashToday = 0; }
            if (n > 0) d.CashToday += n;
            d.CashLog.Insert(0, DateTime.Now.ToString("MM-dd HH:mm") + " " + (n > 0 ? "+" : "") + n + " " + reason);
            if (d.CashLog.Count > 50) d.CashLog.RemoveAt(d.CashLog.Count - 1);
        }
        void HudDirty(BasePlayer p) { if (p != null && p.IsConnected) Refresh(p, "hud_main"); }

        static string YardClock()
        {
            try { var h = TOD_Sky.Instance.Cycle.Hour; int hh = (int)h, mm = (int)((h - hh) * 60f); return hh.ToString("00") + ":" + mm.ToString("00"); }
            catch { return DateTime.Now.ToString("HH:mm"); }
        }
        static float GameHour() { try { return TOD_Sky.Instance.Cycle.Hour; } catch { return 12f; } }
        string InmateNo(PData d) { return "BC-" + d.Inmate.ToString("00000"); }

        void CoreInit()
        {
            Route("bc", CmdBc);
            Route("bca", CmdBca, true);
            Route("help", (p, a) => Open(p, "help"));
            Route("hud", (p, a) => { var d = D(p); d.HudOff = !d.HudOff; ShowHuds(p); Msg(p, d.HudOff ? "HUD hidden. /hud shows it again." : "HUD on."); });

            Fill("welcome", FillWelcome);
            Fill("hub", FillHub);
            Fill("hud_main", FillHudMain);
            Fill("hub_admin", FillHubAdmin);
            Fill("help", FillHelp);
        }

        void CmdBc(BasePlayer p, string[] a)
        {
            var d = D(p);
            switch (Arg(a, 0))
            {
                case "": Open(p, "hub"); return;
                case "welcome": Open(p, "welcome"); return;
                case "kit":
                    if (d.KitTaken) { Msg(p, "You already collected your intake kit."); return; }
                    d.KitTaken = true;
                    foreach (var s in cfg.KitItems) { var x = s.Split(':'); Give(p, x[0], x.Length > 1 ? int.Parse(x[1]) : 1); }
                    GiveCash(p, cfg.StartCash, "intake");
                    Msg(p, "Intake kit collected: clothes, a rock, a torch, bandages and " + Money(cfg.StartCash) + ".");
                    Refresh(p, "welcome"); return;
                case "enter":
                    IntakeDone(p); Open(p, "hub"); return;
                case "rollcall":
                    if (Arg(a, 1) == "start" && IsAdmin(p)) { rollNext = 0; Msg(p, "Roll call starts now."); return; }
                    if (rollEnd > 0) Msg(p, rollHere.Contains(p.userID) ? "You are counted for this roll call." : "Roll call now: go to " + RollZoneNames("muster") + ". " + Dur(rollEnd - Now()) + " left.");
                    else Msg(p, "Next roll call in " + Dur(rollNext - Now()) + " at " + RollZoneNames("muster") + ".");
                    return;
                case "cash": Msg(p, "Cash: " + Money(d.Cash) + ". Last: " + string.Join(" | ", d.CashLog.Take(5).ToArray())); return;
            }
            Open(p, "hub");
        }

        // welcome finished: assigned a block and starts Mission 1
        void IntakeDone(BasePlayer p)
        {
            var d = D(p);
            if (d.IntakeDone) return;
            d.IntakeDone = true;
            if (!d.KitTaken) CmdBc(p, new[] { "kit" });
            Interface.CallHook("OnBcIntakeDone", p);
            QuestsIntake(p);
        }
        void AssignCell(PData d)
        {
            if (d.Block != "") return;
            var blocks = apsData.Doors.Values.Where(x => x.Enabled && !x.NpcHome && x.Block != "").GroupBy(x => x.Block).OrderByDescending(g => g.Count(x => x.Apt == 0)).FirstOrDefault();
            d.Block = blocks != null ? blocks.Key : "C";
            d.Cell = ((d.Inmate % 40) + 1).ToString();
        }

        void FillWelcome(BasePlayer p, View v)
        {
            var d = D(p); AssignCell(d);
            v.Text("hmb4mb", p.displayName);
            v.Text("m8779z", InmateNo(d) + "     " + DateTimeOffset.FromUnixTimeSeconds(d.Joined).ToLocalTime().ToString("MM.dd.yy"));
            v.Text("weg9d7", d.Block + " - Cell " + d.Cell);
            v.Text("iyn06y", Money(d.KitTaken ? d.Cash : cfg.StartCash));
            v.Text("bs5085", d.IntakeDone ? "Serving" : "Open-ended");
            v.Text("dpam6g", d.IntakeDone ? "RETURNING" : "FIRST DAY");
            v.Text("5se3f4", "Guards see crimes: stars, fines, jail");
            v.Text("f93mer", "Choose your path: lawful or crooked");
            if (d.KitTaken) { v.Text("9imjm0", "             KIT COLLECTED"); v.Color("9imjm0", "0.3 0.3 0.3 0.6"); }
            v.Command("lp6nzw", "bcp.c bc enter");
            v.Hidden(N1("welcome", "Stamp new"), d.IntakeDone);
        }

        void FillHub(BasePlayer p, View v)
        {
            var d = D(p); AssignCell(d);
            var apt = AptOf(p.userID); var li = LevelInfo(p.userID);
            v.Text("kpejj1", apt != null ? "BLOCK " + DoorOf(apt).Block : "NO CELL");
            v.Text("9m31vx", p.displayName);
            v.Text("fjsm35", InmateNo(d) + "  -  " + (apt != null ? "BLOCK " + DoorOf(apt).Block + ", " + Up(DoorOf(apt).Label) : "NO CELL")).TextColor("fjsm35", apt != null ? CWhite : CRed);
            v.Text("0xfz4p", "LVL " + li.Level);
            v.Text("ipg8o9", li.Max ? "MAX LEVEL" : li.Into.ToString("N0") + " / " + li.Need.ToString("N0"));
            v.Bar(N1("hub", "REP fill"), li.Max ? 1 : (double)li.Into / Math.Max(1, li.Need));
            var stars = N("hub", "Wanted star 1").Concat(N("hub", "Wanted star 2")).Concat(N("hub", "Wanted star 3")).Concat(N("hub", "Wanted star 4")).Concat(N("hub", "Wanted star 5")).ToArray();
            StarImages(v, stars, d.Stars);
            var last = d.Crimes.FirstOrDefault();
            v.Text("f2mkdw", d.Stars > 0 && last != null ? "Seen: " + last.Label + ", " + last.Zone : d.Stars > 0 ? "Wanted" : "Clean record lately");
            v.Text("gq9yms", Money(d.Cash));
            v.Text("4whlcc", "+" + Money(d.CashDay == DateTime.Now.ToString("yyyy-MM-dd") ? d.CashToday : 0) + " today");
            v.Text("3ikq4n", YardClock());
            var next = rollEnd > 0 ? 0 : rollNext - Now();
            v.Text("1nyp3w", next > 0 ? "Roll call in " + Dur(next) : "Roll call: now");
            // tiles
            if (apt != null)
            {
                var door = DoorOf(apt);
                v.Text("y2v3eg", "MY CELL").Text("vty31b", door.Label + " - " + door.Block + " - " + TypeName(door.Type));
                var left = apt.PaidUntil - Now();
                v.Text("kdl53c", left > 0 ? Dur(left) : "OVERDUE").TextColor("kdl53c", left < 12 * 3600 ? CRed : CWhite);
                v.Text("g8oyzj", apt.Keys.Count + " keys shared  -  build " + BuiltCount(apt) + " / " + cfg.PieceLimit);
                v.Bar(N1("hub", "Rent fill"), (double)Math.Max(0, left) / (cfg.MaxDaysAhead * 86400.0));
            }
            else
            {
                v.Text("y2v3eg", "NO CELL").Text("vty31b", "Rent a cell or flat at the housing office").Text("kdl53c", "-").Text("g8oyzj", "Use FIND A CELL").Bar(N1("hub", "Rent fill"), 0);
                v.Command("5f477j", "bcp.ui open aps_browse");
            }
            var q = TrackedQuest(p);
            if (q != null)
            {
                var def = QDef(q.Id);
                v.Text("wnxcpy", "Active: " + def.Title).Text("16w5x1", StepText(p, q, def));
                var pr = StepProgress(q, def); v.Text("19ga8e", pr.Key + " / " + pr.Value).Bar(N1("hub", "Quest fill"), (double)pr.Key / Math.Max(1, pr.Value));
                v.Text("t23kkm", "Reward  " + RewardLine(def, q.Branch));
            }
            else { v.Text("wnxcpy", "No active quest").Text("16w5x1", "Ask the NPCs for work, or see AVAILABLE").Text("19ga8e", "").Text("t23kkm", "").Bar(N1("hub", "Quest fill"), 0); }
            v.Text("kgxpwt", d.CrimeCount + " crimes"); v.Hidden("05jqkg", d.Stars == 0); v.Hidden("upla4r", d.Stars == 0);
            v.Text("90w92z", apsData.Doors.Values.Count(x => x.Enabled && !x.NpcHome && x.Apt == 0) + " free now");
            var bs = BuildSessionOf(p.userID);
            v.Text("dqx87c", bs != null && bs.Plan.Count > 0 ? bs.Plan.Count + " pieces planned" : apt != null ? BuiltCount(apt) + " pieces built" : "Rent a cell first");
            v.Text("dkuehe", StorageUsed(p.userID) + " / " + StorageBudget(p.userID) + " pts");
            v.Text("tajclh", d.Job == "" ? "No job" : JobName(d.Job) + "  L" + JobLevel(p.userID));
            var free = FreePoints(p.userID);
            v.Text("qf8dec", free + (free == 1 ? " point free" : " points free")); v.Hidden("67uk0c", free == 0); v.Hidden("8pmorw", free == 0);
            var top = WantedTop();
            v.Text("stvtr7", top.Key != 0 ? "#1  " + Cut(NameOf(top.Key), 14) + "  " + top.Value + "*" : "Nobody wanted");
            var zid = TopZoneOf(p);
            v.Text("sglqii", zid != null ? "Now: " + ZoneName(zid) + (RuleBool(p, "pvp") ? "" : " (safe)") : "Now: outside the zones");
            v.Text("zdm2dq", BoardFor(p).Count + " available");
            v.Text("yl5qoc", "From " + Money(cfg.TaxiBaseFare));
            v.Text("f9ji68", next > 0 ? "             ROLL CALL  " + Dur(next) : "             ROLL CALL  +" + Money(cfg.RollCallCash));
        }

        void StarImages(View v, string[] ids, int stars)
        {
            for (int i = 0; i < ids.Length; i++) v.Color(ids[i], i < stars ? (stars >= 4 ? CRed : CYellow) : "1 1 1 0.12");
        }

        void FillHudMain(BasePlayer p, View v)
        {
            var d = D(p); var li = LevelInfo(p.userID);
            v.Text("git7mw", li.Level);
            v.Text("1uf0xo", d.Job == "" ? "UNEMPLOYED" : Up(JobName(d.Job)) + "  L" + JobLevel(p.userID)).TextColor("1uf0xo", d.Job == "" ? CGrey : CWhite);
            v.Text("u7otl4", IsJailed(p.userID) ? "JAIL " + Clock(d.JailUntil - Now()) : YardClock());
            v.Text("nz9fj7", li.Max ? "MAX LEVEL" : li.Into.ToString("N0") + " / " + li.Need.ToString("N0") + " XP");
            v.Bar(N1("hud_main", "REP fill"), li.Max ? 1 : (double)li.Into / Math.Max(1, li.Need));
            var stars = new[] { "ddvxo3", "aydblt", "0qka1o", "6aht5h", "v22tbg" };
            if (profCfg.Toggles["hud_stars"]) StarImages(v, stars, d.Stars); else v.HideAll(stars);
            v.Text("0t2ws4", Money(d.Cash));
        }

        void FillHelp(BasePlayer p, View v)
        {
            v.Text("ncnp4d", "/rap").Text("8v5f6n", "/myapt").Text("fqfxit", "your apartment");
            v.Text("lo3pno", "/taxi").Text("790ype", "taxi stands");
            v.Text("bnyllv", "Wood and stone are free, metal and HQM cost.");
            // every command on the chalkboard is also a button
            var cmds = new Dictionary<string, string> { ["qnab8l"] = "bc", ["frkzfu"] = "help", ["ncnp4d"] = "rap", ["i92sl7"] = "jobs", ["8v5f6n"] = "myapt", ["lo3pno"] = "taxi", ["zxuc43"] = "quests", ["rl8gvh"] = "zones" };
            foreach (var kv in cmds) v.Button(kv.Key, "", "bcp.c " + kv.Value);
        }

        // ---------- control room
        long clearArm, restartArm;
        void CmdBca(BasePlayer p, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "": Open(p, "hub_admin"); return;
                case "setup": Setup(p); return;
                case "settings": CmdSettings(p, new string[0]); return;
                case "save": SaveAll(); Msg(p, "Saved all data files."); Log("admin", p.displayName + " saved all data"); return;
                case "reload": ReloadPresets(p); return;
                case "broadcast":
                {
                    var text = Rest(a, 1);
                    if (text == "") { Msg(p, "Type: /bca broadcast <message>"); return; }
                    foreach (var x in BasePlayer.activePlayerList) { x.ChatMessage("<color=#f5c518>[CITY] " + text + "</color>"); }
                    Log("admin", p.displayName + " broadcast: " + text); return;
                }
                case "clearwanted":
                    if (Now() - clearArm > 5) { clearArm = Now(); Msg(p, "Click CLEAR ALL WANTED STARS again within 5 s to confirm."); return; }
                    clearArm = 0; Msg(p, "Cleared wanted stars for " + ClearAllWanted() + " players."); Log("law", p.displayName + " cleared all wanted stars"); Refresh(p, "hub_admin"); return;
                case "players":
                    foreach (var x in BasePlayer.activePlayerList.Where(Real).OrderBy(x => x.displayName))
                    {
                        var d = D(x); var apt = AptOf(x.userID);
                        Msg(p, x.displayName + " (" + x.UserIDString + "): " + Money(d.Cash) + ", lvl " + d.Level + ", " + d.Stars + "*, " + (apt != null ? DoorOf(apt).Label : "no home") + ", path " + d.Path);
                    }
                    Msg(p, "Give/take cash: /bca cash <name> <+/-amount>. Teleport: /bca tp <name>."); return;
                case "cash":
                {
                    var t = FindOnline(Arg(a, 1)); long n; if (t == null || !long.TryParse(Arg(a, 2), out n)) { Msg(p, "Use: /bca cash <name> <amount> (negative takes)"); return; }
                    if (n >= 0) GiveCash(t, n, "admin"); else { var d = D(t); d.Cash = Math.Max(0, d.Cash + n); CashNote(d, n, "admin"); HudDirty(t); }
                    Msg(p, t.displayName + " now has " + Money(D(t).Cash) + "."); Log("admin", p.displayName + " cash " + n + " -> " + t.displayName); return;
                }
                case "tp": { var t = FindOnline(Arg(a, 1)); if (t != null) Teleport(p, t.transform.position + Vector3.back); return; }
                case "restart":
                {
                    var secs = Math.Max(30, ArgInt(a, 1, 300));
                    if (Now() - restartArm > 5) { restartArm = Now(); Msg(p, "Click RESTART again within 5 s to restart the server in " + Dur(secs) + " (data is saved first). /bca restart cancel stops it."); return; }
                    restartArm = 0; SaveAll();
                    ConsoleSystem.Run(ConsoleSystem.Option.Server, "restart", secs, "Brick City restart");
                    Log("admin", p.displayName + " started a restart in " + secs + " s"); Msg(p, "Restart in " + Dur(secs) + "."); return;
                }
            }
            if (Arg(a, 0) == "restart" && Arg(a, 1) == "cancel") { ConsoleSystem.Run(ConsoleSystem.Option.Server, "restart", -1); return; }
            Open(p, "hub_admin");
        }

        void FillHubAdmin(BasePlayer p, View v)
        {
            var real = BasePlayer.activePlayerList.Count(Real);
            v.Text("p6v6r3", real).Text("qhded6", "/ " + ConVar.Server.maxplayers);
            var doors = apsData.Doors.Values.Where(x => !x.NpcHome).ToList();
            var rented = doors.Count(x => x.Apt != 0); var overdue = apsData.Apts.Values.Count(x => x.PaidUntil < Now());
            v.Text("vxq7s9", rented).Text("fi5oms", "/ " + doors.Count);
            v.Text("y053tq", pf.P.Values.Count(x => x.Stars > 0));
            v.Text("gps4ri", questsToday);
            v.Text("c7obs1", (int)Performance.report.frameRate).Text("vbhwv3", "up " + Dur((long)Time.realtimeSinceStartup));
            foreach (var s in N("hub_admin", "Status").Concat(new[] { "pm0006" })) v.Text(s, "LIVE").TextColor(s, "0.553 0.651 0.322 1");
            v.Text("pm0011", cfg.PianoSongs.Count).Text("pm0014", zones.Count(z => ZoneReady(z) && RollRole(z) == "muster")).Text("pm0017", !cfg.PianoAtRollCall ? "OFF" : rollEnd > 0 ? "NOW" : Dur(rollNext - Now()));
            v.Command("x5jwf8", "bcp.c bcaset cat ADMINTOOLS").Command("o0v3kt", "bcp.c bcaset cat ADMINTOOLS");
            v.Button("vb3k4f", "SETTINGS", "bcp.c bcaset", COrange, CTextDark, 13, "720 -40", "890 -10");
            v.Text("299023", doors.Count).Text("bwlnu2", rented).Text("1nxcpr", overdue).TextColor("1nxcpr", overdue > 0 ? CRed : CWhite);
            v.Text("6wmhyi", cfg.PiecePrice.Count).Text("66lf85", cfg.TierPrice.Count).Text("4j749o", designs.Count);
            v.Text("fnd68j", jobs.Count(x => x.Enabled)).Text("9how9d", trees.Count).Text("n1ysso", "MAX LVL").Text("chn9oe", profCfg.Num["max_level"]);
            v.Text("g3gznx", zones.Count).Text("fjro39", zones.Count(z => Eff(z, "pvp") == "false")).Text("ux6wz9", zones.Count(z => z.Preset == "lawless"));
            v.Text("wyvpiy", npcData.Npcs.Count).Text("n5z7m6", npcData.Npcs.Count(x => x.Role == "guard")).Text("k0xvmu", quests.Count(x => x.Board));
            v.Text("nbvg3r", quests.Count).Text("i6klhb", pf.P.Values.Sum(x => x.Active.Count)).Text("45ph8h", "STORY").Text("nj6p6k", quests.Count(x => x.Category == "story"));
            v.Text("fo2rtv", propSpots.Count).Text("3rg927", propData.Defs.Count).Text("z70xz8", "ON").Text("m3206i", propData.Defs.Count(x => x.Enabled));
            v.Text("1jwy13", limitData.Rules.Count).Text("54afvr", limitData.Base + " pts").Text("lkhxxd", limitsOver);
            var al = new[] { "jk041d", "pgcypq", "clhu4z" }; var ag = new[] { "oqqnio", "jgbkwh", "iwqk44" };
            for (int i = 0; i < 3; i++) { if (i < alerts.Count) { var s = alerts[i]; v.Text(al[i], Cut(s.Substring(Math.Min(7, s.Length)), 48)).Text(ag[i], s.Substring(0, Math.Min(5, s.Length))); } else v.Text(al[i], "").Text(ag[i], ""); }
        }

        // ---------- /bca setup: groups, presets and a list of what is still missing
        void Setup(BasePlayer p)
        {
            foreach (var g in new[] { "vip", "guard", "admin" }) if (!permission.GroupExists(g)) permission.CreateGroup(g, g, 0);
            permission.GrantGroupPermission("default", PermUse, this);
            permission.GrantGroupPermission("vip", PermUse, this); permission.GrantGroupPermission("vip", PermVip, this);
            permission.GrantGroupPermission("guard", PermUse, this); permission.GrantGroupPermission("guard", PermGuard, this);
            permission.GrantGroupPermission("admin", PermAdmin, this); permission.GrantGroupPermission("admin", PermBypassLimits, this);
            var todo = new List<string>();
            int doors = apsData.Doors.Count, placedNpcs = npcData.Npcs.Count(n => n.Placed || NOpt(n, "hidden", "") == "true"), placedZones = zones.Count(z => z.Enabled && z.SizeX > 0);
            if (ImageLibrary == null) todo.Add("install ImageLibrary (pictures)");
            if (doors == 0) todo.Add("mark rentable doors: look at a door, /aps admin adddoor");
            if (placedNpcs < npcData.Npcs.Count) todo.Add((npcData.Npcs.Count - placedNpcs) + " NPCs not placed: /npcadmin, select one, MOVE HOME HERE (or /npc here <id>)");
            if (placedZones < zones.Count) todo.Add((zones.Count - placedZones) + " zones have no size: /zadmin, select, SET SIZE (middle mouse at 2 corners or /zone ed point)");
            if (npcData.JailSpots.Count == 0) todo.Add("jail spots: stand in a cell, /npc jail add (and /npc jail release outside)");
            if (storyData.RizzoSpots.Count == 0) todo.Add("Rizzo spots for Mission 2: stand at the docks, /story rizzo add");
            if (!propSpots.Values.Any(s => s.Def == "m1-stash")) todo.Add("Mission 1 stash: look at a box in flat C-14, /prop mark m1-stash");
            Msg(p, "Setup: groups default/vip/guard/admin ready, presets loaded. " + doors + " doors, " + placedNpcs + "/" + npcData.Npcs.Count + " NPCs placed, " + placedZones + "/" + zones.Count + " zones sized, " + propSpots.Count + " prop spots.");
            if (todo.Count == 0) Msg(p, "Nothing missing. Ready to test.");
            else { Msg(p, "Still to do by hand:"); foreach (var t in todo) Msg(p, " - " + t); }
            Log("admin", p.displayName + " ran setup");
        }

        void ReloadPresets(BasePlayer p)
        {
            LoadDesigns(); PropsLoad(); LimitsLoad(); ZonesLoad(); ProfLoad(); QuestsLoad();
            Msg(p, "Reloaded designs, props, limits, zones, professions and quests from data/BrickCityPrison.");
            Log("admin", p.displayName + " reloaded the data files");
        }

        // ---------- roll call: every RollCallHours a call starts; players get RollCallMinutes to reach a "muster" zone (paid once).
        // When it ends, anyone standing in a "checked" zone who was not counted gets the missed roll call crime. Zones are set in /zadmin.
        long rollNext = Now() + 600, rollEnd;   // shortcut: the schedule restarts on plugin load (first call 10 min after), fine unless restarts are very frequent
        readonly HashSet<ulong> rollHere = new HashSet<ulong>();
        bool InRollZone(BasePlayer p, string role) { return Zs(p).Any(z => RollRole(z) == role); }
        string RollRole(ZoneDef z)
        {
            var r = Rv(RulesOf(new List<ZoneDef> { z }), "rollcall");
            if (r == "off" && z.Id == "the_yard" && !zones.Any(x => x.Rules.ContainsKey("rollcall"))) return "muster";   // older setups: the yard until a zone is picked
            return r;
        }
        string RollZoneNames(string role) { var n = zones.Where(z => ZoneReady(z) && RollRole(z) == role).Select(z => z.Name).ToArray(); return n.Length > 0 ? string.Join(", ", n) : "no zone yet"; }
        void RollCallTick()
        {
            var now = Now();
            if (rollEnd == 0 && now >= rollNext)
            {
                rollNext = now + Math.Max(1, cfg.RollCallHours) * 3600L;
                if (!zones.Any(z => ZoneReady(z) && RollRole(z) == "muster")) return;
                rollEnd = now + Math.Max(1, cfg.RollCallMinutes) * 60L; rollHere.Clear();
                try { PianoRollCall(); } catch (Exception e) { PrintError("Piano Man: " + e.Message); }
                foreach (var p in BasePlayer.activePlayerList) if (Real(p)) Msg(p, "ROLL CALL! Get to " + RollZoneNames("muster") + " within " + Math.Max(1, cfg.RollCallMinutes) + " min. Anyone still in " + RollZoneNames("checked") + " who isn't counted is breaking the rules.");
            }
            if (rollEnd == 0 || now < rollEnd) return;
            rollEnd = 0;
            foreach (var p in BasePlayer.activePlayerList.ToList())
            {
                if (!Real(p) || p.IsSleeping() || rollHere.Contains(p.userID) || IsJailed(p.userID) || !InRollZone(p, "checked")) continue;
                Msg(p, "You missed roll call.");
                ReportCrime(p, "act.order.miss_roll_call", null, true);
            }
            rollHere.Clear();
        }
        // each second while a call runs: count the players standing in a muster zone
        void RollCallSeen(BasePlayer p)
        {
            if (rollEnd == 0 || rollHere.Contains(p.userID) || IsJailed(p.userID) || !InRollZone(p, "muster")) return;
            rollHere.Add(p.userID);
            GiveCash(p, cfg.RollCallCash, "roll call"); AddRep(p, cfg.RollCallRep, "rollcall");
            Msg(p, "Roll call: present. +" + Money(cfg.RollCallCash) + " and +" + cfg.RollCallRep + " REP.");
        }
