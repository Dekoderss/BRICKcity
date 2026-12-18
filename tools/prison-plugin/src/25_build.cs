        // Build editor: plan pieces on a 10 x 8 grid per floor of the player's room, pay once, then they are built in the sky.
        // A cell holds one floor piece (floor / foundation / triangle / stairs) and up to 4 edge pieces (wall, doorway, window, main door).
        class BuildSession { public string Piece = "wall", Tier = "stone", Tool = "place", Hint = ""; public int Rot, Floor = 1, LastX = -1, LastY = -1; public List<BPiece> Plan = new List<BPiece>(); public List<BPiece> Remove = new List<BPiece>(); public bool Preview; public long ClearArm; public BPiece Upgrade; public Apt Virtual; public bool Saved; }   // Virtual = the room being planned before renting (aps_rent)
        readonly Dictionary<ulong, BuildSession> builds = new Dictionary<ulong, BuildSession>();
        BuildSession BuildSessionOf(ulong id) { BuildSession s; return builds.TryGetValue(id, out s) ? s : null; }
        // the room the editor works on: the rented one, or the one being planned before renting
        Apt BuildApt(BasePlayer p, BuildSession s) { return AptOf(p.userID) ?? (s != null ? s.Virtual : null); }
        // piece limit: the door's "pieces" rule (0 = server default) plus the build.pieces skill effect
        int PieceMax(ulong who, Apt apt)
        {
            AptDoor d = apt != null ? DoorOf(apt) : null; int baseMax = d != null && d.Id != 0 && RI(d, "pieces") > 0 ? RI(d, "pieces") : cfg.PieceLimit;
            return baseMax + (int)Effect(who, "build.pieces");
        }
        static readonly string[] Pieces = { "foundation", "triangle", "wall", "doorway", "maindoor", "window", "stairs", "floor" };
        static readonly string[] Tiers = { "wood", "stone", "metal", "hqm" };
        static bool IsEdge(string piece) { return piece == "wall" || piece == "doorway" || piece == "window" || piece == "maindoor"; }
        static string PieceName(string p) { switch (p) { case "foundation": return "Foundation"; case "triangle": return "Triangle foundation"; case "maindoor": return "Main door"; case "floor": return "Floor / ceiling"; default: return p.Length > 0 ? char.ToUpper(p[0]) + p.Substring(1) : p; } }
        static string TierName(string t) { return t == "hqm" ? "HQM" : t.Length > 0 ? char.ToUpper(t[0]) + t.Substring(1) : t; }
        static string Facing(int rot) { return rot == 0 ? "north" : rot == 90 ? "east" : rot == 180 ? "south" : "west"; }
        int PieceCost(string piece, string tier) { int b, t; cfg.PiecePrice.TryGetValue(piece, out b); cfg.TierPrice.TryGetValue(tier, out t); return b + t; }
        string[,] cellIds;
        void BuildSave(bool force) { }

        void BuildInit()
        {
            Route("build", CmdBuild);
            Route("buildhud", (p, a) => Popup(p, "build_hud", 6f), true);   // admin preview of the popup
            Fill("build_editor", FillBuildEditor); Fill("build_confirm", FillBuildConfirm); Fill("build_done", FillBuildDone);
            Fill("build_upgrade", FillBuildUpgrade); Fill("build_hud", FillBuildHud); Fill("build_admin", FillBuildAdmin);
            cellIds = new string[10, 8];
            for (int x = 0; x < 10; x++) for (int y = 0; y < 8; y++) cellIds[x, y] = N1("build_editor", "Cell " + (char)('A' + x) + (y + 1));
        }
        void BuildLeft(BasePlayer p) { }

        BuildSession StartSession(BasePlayer p)
        {
            var s = BuildSessionOf(p.userID); if (s != null) return s;
            builds[p.userID] = s = new BuildSession();
            Open(p, "build_hud");
            return s;
        }

        void BuildKey(BasePlayer p, string what)
        {
            var s = BuildSessionOf(p.userID); if (s == null || AnyMenu(p)) return;
            if (what == "rotate") { s.Rot = (s.Rot + 90) % 360; Refresh(p, "build_hud"); }
        }

        void CmdBuild(BasePlayer p, string[] a)
        {
            var w = Arg(a, 0);
            if (w == "admin") { BuildAdmin(p, a.Skip(1).ToArray()); return; }
            var s = BuildSessionOf(p.userID); var apt = BuildApt(p, s);
            if (w == "upgrade" && a.Length > 1) { BuildUpgrade(p, Arg(a, 1)); return; }
            if (apt == null && !(s != null && s.Preview)) { Msg(p, "Rent a place first: the build editor works inside your own apartment."); Open(p, "aps_browse"); return; }
            if (s == null) s = StartSession(p);
            switch (w)
            {
                case "": s.Hint = "Pick a piece, then click the grid."; Open(p, "build_editor"); return;
                case "piece": if (Pieces.Contains(Arg(a, 1))) { s.Piece = Arg(a, 1); s.Tool = "place"; } break;
                case "tier": if (Tiers.Contains(Arg(a, 1))) s.Tier = Arg(a, 1); break;
                case "rotate": s.Rot = (s.Rot + 90) % 360; break;
                case "floor":
                {
                    int f = Mathf.Clamp(ArgInt(a, 1, 1), 1, 3); int max = apt != null ? SizeFloors(apt.Size) : 3;
                    if (f > max) { s.Hint = "Your layout has " + max + " floor" + (max > 1 ? "s" : "") + ". Upgrade it for more (/myapt)."; break; }
                    s.Floor = f; break;
                }
                case "tool": s.Tool = Arg(a, 1) == "remove" ? "remove" : "place"; break;
                case "cell": BuildCell(p, s, apt, ArgInt(a, 1, -1), ArgInt(a, 2, -1)); break;
                case "undo": if (s.Plan.Count > 0) { s.Plan.RemoveAt(s.Plan.Count - 1); s.Hint = "Undone."; } else if (s.Remove.Count > 0) { s.Remove.RemoveAt(s.Remove.Count - 1); s.Hint = "Removal undone."; } break;
                case "clear":
                    if (Now() - s.ClearArm > 5) { s.ClearArm = Now(); s.Hint = "Click CLEAR again to drop all " + s.Plan.Count + " planned pieces."; break; }
                    s.Plan.Clear(); s.Remove.Clear(); s.Hint = "Plan cleared."; break;
                case "review":
                    if (s.Virtual != null) { s.Saved = true; s.Hint = ""; Close(p, "build_hud"); CloseTop(p); AV(p).Door = s.Virtual.Door; Open(p, "aps_rent"); Msg(p, "Design saved. Check the price and press RENT."); return; }
                    Open(p, "build_confirm"); return;
                case "confirm": BuildConfirm(p, s, apt); return;
                case "done": Open(p, "build_done"); return;
                case "stop": if (s.Virtual != null) { builds.Remove(p.userID); Close(p, "build_hud"); CloseTop(p); Open(p, "aps_rent"); return; } builds.Remove(p.userID); Close(p, "build_hud"); CloseTop(p); Msg(p, "Left build mode. Nothing planned was paid."); return;
                case "upgrade": Open(p, "build_upgrade"); return;
                case "upgradepick": s.Tool = "upgrade"; s.Hint = "Click a built piece to upgrade it."; break;
            }
            Refresh(p, "build_editor"); Refresh(p, "build_hud");
        }

        BPiece PlannedOrBuilt(BuildSession s, Apt apt, int x, int y, int f, bool edge, int rot)
        {
            Func<BPiece, bool> m = b => b.X == x && b.Y == y && b.F == f && IsEdge(b.Piece) == edge && (!edge || b.Rot == rot);
            return s.Plan.FirstOrDefault(m) ?? (apt != null ? apt.Pieces.FirstOrDefault(b => m(b) && !s.Remove.Contains(b)) : null);
        }

        void BuildCell(BasePlayer p, BuildSession s, Apt apt, int x, int y)
        {
            if (x < 0 || x > 9 || y < 0 || y > 7) return;
            s.LastX = x; s.LastY = y;
            int n = apt != null ? SizeW(apt.Size) : 8;
            if (x >= n || y >= n) { s.Hint = "Outside your lot (" + n + "x" + n + "). Upgrade the layout for more room."; return; }
            bool edge = IsEdge(s.Piece);
            if (s.Tool == "upgrade")
            {
                var up = apt != null ? apt.Pieces.LastOrDefault(b => b.X == x && b.Y == y && b.F == s.Floor) : null;
                if (up == null) { s.Hint = "No built piece here to upgrade."; return; }
                s.Upgrade = up; s.Tool = "place"; Open(p, "build_upgrade"); return;
            }
            if (s.Tool == "remove")
            {
                var planned = s.Plan.LastOrDefault(b => b.X == x && b.Y == y && b.F == s.Floor);
                if (planned != null) { s.Plan.Remove(planned); s.Hint = PieceName(planned.Piece) + " taken off the plan."; return; }
                var built = apt != null ? apt.Pieces.LastOrDefault(b => b.X == x && b.Y == y && b.F == s.Floor && !s.Remove.Contains(b)) : null;
                if (built != null) { s.Remove.Add(built); s.Hint = PieceName(built.Piece) + " will be removed at BUILD (" + cfg.RefundPct + "% refund)."; return; }
                s.Hint = "Nothing to remove here."; return;
            }
            int planCount = s.Plan.Count + BuiltCount(apt) - s.Remove.Count;
            int pmax = PieceMax(p.userID, apt);
            if (planCount >= pmax) { s.Hint = "Piece limit reached (" + pmax + "). Skills or VIP doors allow more."; return; }
            if (s.Virtual != null && PlanCost(s) + PieceCost(s.Piece, s.Tier) + DownPayment(p, s.Virtual) > D(p).Cash) { s.Hint = "You can't afford that with the first rent: " + Money(D(p).Cash) + " cash."; return; }
            if ((s.Piece == "foundation" || s.Piece == "triangle" || s.Piece == "floor") && s.Floor == 1) { s.Hint = "Floor 1 already has a floor. Use floor pieces on floor 2 or the roof."; return; }
            if (edge)
            {
                // which edge: rotation picks it; the outer wall of the lot is already there
                bool outer = (s.Rot == 0 && y == 0) || (s.Rot == 180 && y == n - 1) || (s.Rot == 90 && x == n - 1) || (s.Rot == 270 && x == 0);
                if (outer) { s.Hint = "That edge is the outer wall. Rotate (R) to pick an inside edge."; return; }
                if (PlannedOrBuilt(s, apt, x, y, s.Floor, true, s.Rot) != null) { s.Hint = "There is already something on the " + Facing(s.Rot) + " edge."; return; }
                if (s.Piece == "maindoor" && s.Plan.Count(b => b.Piece == "maindoor") + (apt != null ? apt.Pieces.Count(b => b.Piece == "maindoor") : 0) >= 4) { s.Hint = "At most 4 doors."; return; }
            }
            else
            {
                if (PlannedOrBuilt(s, apt, x, y, s.Floor, false, 0) != null) { s.Hint = "This cell already has a floor piece. Remove it first."; return; }
                if (s.Piece == "stairs" && s.Floor >= (apt != null ? SizeFloors(apt.Size) : 3)) { s.Hint = "Stairs need a floor above. Your top floor has none."; return; }
                if (s.Floor > 1 && PlannedOrBuilt(s, apt, x, y, s.Floor - 1, false, 0) is BPiece below && below.Piece == "stairs") { s.Hint = "Stairs come up here: leave this cell open."; return; }
            }
            s.Plan.Add(new BPiece { X = x, Y = y, F = s.Floor, Rot = edge ? s.Rot : s.Rot, Piece = s.Piece, Tier = s.Tier });
            s.Hint = PieceName(s.Piece) + " planned at " + (char)('A' + x) + (y + 1) + (edge ? " (" + Facing(s.Rot) + " edge)" : "") + ".";
        }

        long PlanCost(BuildSession s) { return s.Plan.Sum(b => (long)PieceCost(b.Piece, b.Tier)); }
        long RemoveRefund(BuildSession s) { if (s.Virtual != null) return 0; return s.Remove.Sum(b => (long)PieceCost(b.Piece, b.Tier)) * cfg.RefundPct / 100; }

        void BuildConfirm(BasePlayer p, BuildSession s, Apt apt)
        {
            if (s.Preview) { Msg(p, "This is a preview of a design file: nothing is built."); return; }
            if (apt == null) return;
            if (s.Plan.Count == 0 && s.Remove.Count == 0) { Msg(p, "Nothing planned."); return; }
            long cost = PlanCost(s), refund = RemoveRefund(s);
            if (cost > refund && !TakeCash(p, cost - refund, "build")) { Msg(p, "Not enough cash: the build costs " + Money(cost - refund) + "."); return; }
            if (refund > cost) GiveCash(p, refund - cost, "build refund");
            foreach (var b in s.Remove) { KillNet(b.Net); KillNet(b.Net2); apt.Pieces.Remove(b); }
            var add = s.Plan.ToList(); apt.Pieces.AddRange(add);
            lastBuild[p.userID] = new KeyValuePair<int, long>(add.Count, cost - refund);
            s.Plan.Clear(); s.Remove.Clear(); s.Hint = "";
            SpawnPieces(apt, add);
            AptLog(apt, "Built " + add.Count + " pieces|-" + Money(Math.Max(0, cost - refund)));
            Close(p, "build_hud"); builds.Remove(p.userID);
            Open(p, "build_done");
        }
        readonly Dictionary<ulong, KeyValuePair<int, long>> lastBuild = new Dictionary<ulong, KeyValuePair<int, long>>();

        // cell (x,y) on the menu: x = column A-J (east), y = row 1-8 (row 1 = north side)
        Vector3 CellCentre(Apt a, int x, int y, int f) { int n = SizeW(a.Size); return Origin(a) + new Vector3(x * 3f + 1.5f, (f - 1) * 3f, (n - 1 - y) * 3f + 1.5f); }
        void SpawnPieces(Apt a, List<BPiece> list)
        {
            if (a.BuildingId == 0) a.BuildingId = BuildingManager.server.NewBuildingID();
            ServerMgr.Instance.StartCoroutine(SpawnPiecesRoutine(a, list));
        }
        IEnumerator SpawnPiecesRoutine(Apt a, List<BPiece> list)
        {
            int i = 0;
            foreach (var b in list)
            {
                if (unloading) yield break;
                var c = CellCentre(a, b.X, b.Y, b.F); var g = GradeEnum(b.Tier);
                BaseEntity e = null, e2 = null;
                try
                {
                    if (IsEdge(b.Piece))
                    {
                        // north edge = +z, east = +x (same turns as the shell walls)
                        Vector3 off = b.Rot == 0 ? new Vector3(0f, 0f, 1.5f) : b.Rot == 90 ? new Vector3(1.5f, 0f, 0f) : b.Rot == 180 ? new Vector3(0f, 0f, -1.5f) : new Vector3(-1.5f, 0f, 0f);
                        float yaw = b.Rot == 0 ? 270f : b.Rot == 90 ? 0f : b.Rot == 180 ? 90f : 180f;
                        var prefab = b.Piece == "wall" ? PWall : b.Piece == "window" ? PWindow : PDoorway;
                        e = SpawnBlock(prefab, c + off, Quaternion.Euler(0f, yaw, 0f), a.BuildingId, g);
                        if (b.Piece == "maindoor" && e != null) e2 = SpawnThing(DoorPrefab(b.Tier), c + off, Quaternion.Euler(0f, yaw, 0f), a.BuildingId);
                    }
                    else
                    {
                        var prefab = b.Piece == "stairs" ? PStairs : b.Piece == "triangle" ? PFloorTri : PFloor;
                        e = SpawnBlock(prefab, c, Quaternion.Euler(0f, b.Rot, 0f), a.BuildingId, g);
                    }
                }
                catch (Exception ex) { PrintWarning("Build piece failed: " + ex.Message); }
                if (e != null && e.net != null) { e.OwnerID = a.Owner; b.Net = e.net.ID.Value; }
                if (e2 != null && e2.net != null) { e2.OwnerID = a.Owner; b.Net2 = e2.net.ID.Value; }
                if (++i % 12 == 0) yield return CoroutineEx.waitForSeconds(0.1f);
            }
            ApsSave();
        }

        // hammer on your own piece: upgrade menu
        object BuildHammer(BasePlayer p, HitInfo info)
        {
            var e = info?.HitEntity as BuildingBlock; if (e == null || e.net == null || p == null) return null;
            var apt = AptOf(p.userID); if (apt == null) return null;
            var bp = apt.Pieces.FirstOrDefault(x => x.Net == e.net.ID.Value); if (bp == null) return null;
            var s = StartSession(p); s.Upgrade = bp; Open(p, "build_upgrade"); return null;
        }
        void BuildUpgrade(BasePlayer p, string tier)
        {
            var s = BuildSessionOf(p.userID); var apt = AptOf(p.userID);
            if (s == null || s.Upgrade == null || apt == null || !Tiers.Contains(tier)) { Msg(p, "Hit one of your built pieces with a hammer first (or click a built cell, then UPGRADE)."); return; }
            var b = s.Upgrade; int from = Array.IndexOf(Tiers, b.Tier), to = Array.IndexOf(Tiers, tier);
            if (to <= from) { Msg(p, "It is already " + TierName(b.Tier) + " or better."); return; }
            int ct, ft; cfg.TierPrice.TryGetValue(tier, out ct); cfg.TierPrice.TryGetValue(b.Tier, out ft); long diff = Math.Max(0, ct - ft);
            if (!TakeCash(p, diff, "upgrade")) { Msg(p, "Upgrading costs " + Money(diff) + "."); return; }
            var e = BaseNetworkable.serverEntities.Find(new NetworkableId(b.Net)) as BuildingBlock;
            if (e != null) { e.SetGrade(GradeEnum(tier)); e.SetHealthToMax(); e.SendNetworkUpdate(); }
            b.Tier = tier; Msg(p, PieceName(b.Piece) + " upgraded to " + TierName(tier) + (diff > 0 ? " for " + Money(diff) : "") + ".");
            Refresh(p, "build_upgrade");
        }

        // ---------- fillers
        static string TierColor(string t) { return t == "wood" ? "0.55 0.38 0.2 1" : t == "metal" ? "0.55 0.6 0.66 1" : t == "hqm" ? "0.35 0.45 0.62 1" : "0.62 0.6 0.56 1"; }
        void FillBuildEditor(BasePlayer p, View v)
        {
            var s = BuildSessionOf(p.userID) ?? new BuildSession(); var apt = BuildApt(p, s); int n = apt != null ? SizeW(apt.Size) : 8;
            var d = apt != null ? DoorOf(apt) : null;
            v.Text("e6kzq0", d != null ? d.Label + "  -  " + d.Block + "  -  " + SizeName(apt.Size) + ", " + n + "x" + n + " squares of 3 m" : "Design preview");
            v.Text("5gaue8", s.Preview ? "PREVIEW" : s.Virtual != null ? "BEFORE RENT" : "FREE BUILD");
            v.Text("oiuszb", s.Tier);
            var pieceBtns = new Dictionary<string, string> { { "j1e55d", "foundation" }, { "ogknol", "triangle" }, { "c27hz5", "wall" }, { "iggl3q", "maindoor" }, { "raddfw", "stairs" }, { "gvhzlb", "floor" } };
            var costIds = new Dictionary<string, string> { { "j1e55d", "wpzelc" }, { "ogknol", "hbym53" }, { "c27hz5", "xm9zop" }, { "iggl3q", "e645hh" }, { "raddfw", "187mt7" }, { "gvhzlb", "tz3288" } };
            foreach (var kv in pieceBtns) { v.Color(kv.Key, s.Piece == kv.Value && s.Tool == "place" ? "1 0.478 0.102 0.35" : CDim); int b; cfg.PiecePrice.TryGetValue(kv.Value, out b); v.Text(costIds[kv.Key], Money(b) + " base"); }
            v.Hidden("1ku91k");
            v.Color("1i5jo5", Tab(s.Tool == "place")).Color("1ujw7b", Tab(s.Tool == "remove"));
            v.Command("lyfmr6", "bcp.c build upgradepick");
            int count = BuiltCount(apt) + s.Plan.Count - s.Remove.Count;
            int pmax = PieceMax(p.userID, apt);
            v.Text("5b1tlg", count + " / " + pmax).Bar(N1("build_editor", "Limit fill"), (double)count / Math.Max(1, pmax));
            v.Color("0jd24z", Tab(s.Floor == 1)).Color("mrk9xk", Tab(s.Floor == 2)).Color("0b6290", Tab(s.Floor == 3));
            int floors = apt != null ? SizeFloors(apt.Size) : 3;
            if (floors < 2) v.Text("mrk9xk", "LOCKED"); else v.Text("mrk9xk", "FLOOR 2");
            if (floors < 3) v.Text("0b6290", "ROOF (L)"); else v.Text("0b6290", "FLOOR 3");
            // hide the sample pieces drawn inside the cells, then draw ours as labels
            var cells = new HashSet<string>(); foreach (var c in cellIds) if (c != null) cells.Add(c);
            var m = menus["build_editor"];
            var cellNames = new HashSet<string>(cells.Where(c => m.ById.ContainsKey(c)).Select(c => m.ById[c][0].Name));
            foreach (var e in m.Els) if (e.Id != null && e.Role == "" && e.Parent != null && cellNames.Contains(e.Parent)) v.Hidden(e.Id);
            foreach (var e in m.Els) if (e.Id != null && e.Role == "" && (e.Name.Contains("ghost") || e.Name.Contains("Ghost"))) v.Hidden(e.Id);
            v.Hidden(N1("build_editor", "Ghost wall"));
            var all = (apt != null ? apt.Pieces.Where(b => !s.Remove.Contains(b)) : Enumerable.Empty<BPiece>()).Select(b => new KeyValuePair<BPiece, bool>(b, true)).Concat(s.Plan.Select(b => new KeyValuePair<BPiece, bool>(b, false))).Where(kv => kv.Key.F == s.Floor).ToList();
            for (int x = 0; x < 10; x++) for (int y = 0; y < 8; y++)
            {
                var id = cellIds[x, y]; if (id == null) continue;
                if (x >= n || y >= n) { v.Color(id, "0 0 0 0.55"); continue; }
                var here = all.Where(kv => kv.Key.X == x && kv.Key.Y == y).ToList();
                var floor = here.FirstOrDefault(kv => !IsEdge(kv.Key.Piece));
                v.Color(id, floor.Key != null ? TierColor(floor.Key.Tier).Replace(" 1", floor.Value ? " 0.85" : " 0.45") : (s.LastX == x && s.LastY == y ? "1 1 1 0.12" : "1 1 1 0.05"));
                var sb = new StringBuilder();
                if (floor.Key != null) sb.Append(floor.Key.Piece == "stairs" ? "STAIRS" : floor.Key.Piece == "triangle" ? "TRI" : "FLOOR");
                foreach (var kv in here.Where(k => IsEdge(k.Key.Piece)))
                {
                    var arrow = kv.Key.Rot == 0 ? "↑" : kv.Key.Rot == 90 ? "→" : kv.Key.Rot == 180 ? "↓" : "←";
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(arrow).Append(kv.Key.Piece == "wall" ? "W" : kv.Key.Piece == "window" ? "WIN" : kv.Key.Piece == "maindoor" ? "DOOR" : "GAP");
                }
                if (sb.Length > 0) v.Label(id, sb.ToString(), here.Any(k => !k.Value) ? "1 0.8 0.4 1" : "1 1 1 0.9", 10);
                v.Command(id, "bcp.c build cell " + x + " " + y);
            }
            v.Text("rbpknf", s.Hint != "" ? s.Hint : PieceName(s.Piece) + "  -  " + TierName(s.Tier) + "  -  " + Money(PieceCost(s.Piece, "wood")) + " + " + Money(PieceCost(s.Piece, s.Tier) - PieceCost(s.Piece, "wood")) + (IsEdge(s.Piece) ? "  -  " + Facing(s.Rot) + " edge" : ""));
            v.Text("e4o64p", "R").Text("r88y5l", "Rotate").Text("f0pl9z", "").Text("lyhhui", "Orange = planned").Text("qfmsuh", "").Text("oh20oy", "");
            var tierBtns = new Dictionary<string, string> { { "6r3qee", "wood" }, { "7ohfwt", "stone" }, { "btxhm9", "metal" }, { "wigen8", "hqm" } };
            var tierCost = new Dictionary<string, string> { { "6r3qee", "z8nz7d" }, { "7ohfwt", "mak169" }, { "btxhm9", "xbstr9" }, { "wigen8", "17c9ps" } };
            foreach (var kv in tierBtns) { v.Color(kv.Key, s.Tier == kv.Value ? "1 0.478 0.102 0.35" : CDim); int t; cfg.TierPrice.TryGetValue(kv.Value, out t); v.Text(tierCost[kv.Key], "+" + t); }
            long baseCost = s.Plan.Sum(b => { int x; cfg.PiecePrice.TryGetValue(b.Piece, out x); return (long)x; }), total = PlanCost(s), refund = RemoveRefund(s);
            v.Text("vuetx5", s.Plan.Count + (s.Remove.Count > 0 ? "  (-" + s.Remove.Count + ")" : "")).Text("s4qzlz", Money(baseCost)).Text("0f3k52", "+" + Money(total - baseCost)).Text("sz4c92", Money(Math.Max(0, total - refund)));
            v.Text("kwrxsq", Money(D(p).Cash)).TextColor("kwrxsq", D(p).Cash >= total - refund ? CWhite : CRed);
            if (s.ClearArm > 0 && Now() - s.ClearArm <= 5) v.Text("1pxipm", "SURE?");
            v.Command("c5qne4", "bcp.c build review");
            if (s.Virtual != null)
            {
                long down = DownPayment(p, s.Virtual);
                v.Text("c5qne4", "          SAVE DESIGN  (" + Money(down + total) + " at rent)");
                v.Text("kwrxsq", Money(D(p).Cash - down)).TextColor("kwrxsq", D(p).Cash - down >= total ? CWhite : CRed);   // what is left after the first rent
            }
        }

        void FillBuildConfirm(BasePlayer p, View v)
        {
            var s = BuildSessionOf(p.userID) ?? new BuildSession(); var apt = AptOf(p.userID);
            v.Text("mhd7wg", (apt != null ? DoorOf(apt).Label : "Preview") + "  -  " + s.Plan.Count + " new, " + s.Remove.Count + " to remove");
            var rows = s.Plan.GroupBy(b => b.Piece + "|" + b.Tier).Select(g => new { P = g.First().Piece, T = g.First().Tier, N = g.Count() }).ToList();
            if (s.Remove.Count > 0) rows.Add(new { P = "remove", T = "", N = s.Remove.Count });
            string[] pc = N("build_confirm", "Piece"), tc = N("build_confirm", "Tier"), qc = N("build_confirm", "Qty"), ec = N("build_confirm", "Each"), cc = N("build_confirm", "Cost");
            for (int i = 0; i < pc.Length; i++)
            {
                if (i >= rows.Count) { foreach (var arr in new[] { pc, tc, qc, ec, cc }) v.Hidden(Pick(arr, i)); continue; }
                var r = rows[i];
                if (r.P == "remove") { v.Text(pc[i], "Removed pieces").Text(Pick(tc, i), "").Text(Pick(qc, i), "x" + r.N).Text(Pick(ec, i), cfg.RefundPct + "% back").Text(Pick(cc, i), "-" + Money(RemoveRefund(s))); continue; }
                int b, t; cfg.PiecePrice.TryGetValue(r.P, out b); cfg.TierPrice.TryGetValue(r.T, out t);
                v.Text(pc[i], PieceName(r.P)).Text(Pick(tc, i), TierName(r.T)).Text(Pick(qc, i), "x" + r.N).Text(Pick(ec, i), "$" + b + "+" + t).Text(Pick(cc, i), Money((long)(b + t) * r.N));
            }
            if (rows.Count == 0) v.Text(pc[0], "Nothing planned yet. Go BACK and click the grid.");
            long baseCost = s.Plan.Sum(x => { int y; cfg.PiecePrice.TryGetValue(x.Piece, out y); return (long)y; }), total = PlanCost(s) - RemoveRefund(s);
            v.Text("af7wu4", Money(baseCost)).Text("u4c7sh", "+" + Money(PlanCost(s) - baseCost)).Text("ewjt0t", Money(D(p).Cash)).Text("4k1x2j", Money(D(p).Cash - Math.Max(0, total))).TextColor("4k1x2j", D(p).Cash >= total ? CWhite : CRed);
            foreach (var b in ButtonsAll("build_confirm")) { var c = CmdOf("build_confirm", b); if (c.Contains("build confirm") || c.Contains("build_done")) v.Command(b, "bcp.c build confirm"); }
        }
        IEnumerable<string> ButtonsAll(string menu) { return menus[menu].Els.Where(e => e.Role == "" && e.Id != null && e.Raw.Contains("UnityEngine.UI.Button")).Select(e => e.Id); }
        string CmdOf(string menu, string id) { List<El> l; if (!menus[menu].ById.TryGetValue(id, out l)) return ""; foreach (JObject c in (JArray)l[0].Obj["components"]) if (c["command"] != null) return (string)c["command"]; return ""; }

        void FillBuildDone(BasePlayer p, View v)
        {
            KeyValuePair<int, long> lb; lastBuild.TryGetValue(p.userID, out lb);
            v.Text("ggv06g", lb.Key + " pieces built").Text("9qb3ae", "Paid " + Money(lb.Value)).Text("xg97gu", "Your room is being built now. Hit a piece with a hammer to upgrade it.");
            v.Command("1hjj6w", "bcp.c build");
        }

        void FillBuildUpgrade(BasePlayer p, View v)
        {
            var s = BuildSessionOf(p.userID); var b = s != null ? s.Upgrade : null;
            if (b == null) { v.Text("5uo7gi", "Hit one of your pieces with a hammer").Text("7jh7y2", "-").Text("ybw2ql", ""); return; }
            v.Text("5uo7gi", PieceName(b.Piece) + "  -  " + (char)('A' + b.X) + (b.Y + 1) + (IsEdge(b.Piece) ? " " + Facing(b.Rot) + " edge" : "") + ", floor " + b.F);
            var e = BaseNetworkable.serverEntities.Find(new NetworkableId(b.Net)) as BaseCombatEntity;
            v.Text("7jh7y2", TierName(b.Tier)).Text("ybw2ql", e != null ? "HP " + (int)e.Health() : "");
            int cur; cfg.TierPrice.TryGetValue(b.Tier, out cur);
            var opts = new[] { new[] { "9hzza3", "nbfrf2", "stone" }, new[] { "gs3tgi", "5nahu4", "metal" }, new[] { "dlk6l3", "gtabn2", "hqm" } };
            foreach (var o in opts)
            {
                int t; cfg.TierPrice.TryGetValue(o[2], out t); bool done = Array.IndexOf(Tiers, o[2]) <= Array.IndexOf(Tiers, b.Tier);
                v.Text(o[1], done ? "Done" : t - cur <= 0 ? "Free" : "+" + Money(t - cur)).Color(o[0], done ? "0.2 0.2 0.22 0.6" : CDim);
            }
        }

        void FillBuildHud(BasePlayer p, View v)
        {
            var s = BuildSessionOf(p.userID) ?? new BuildSession();
            v.Text("kggj63", "BUILD MODE  -  FLOOR " + s.Floor).Text("e9a4vb", PieceName(s.Piece) + "  /  " + TierName(s.Tier) + (IsEdge(s.Piece) ? "  /  " + Facing(s.Rot) : ""));
            v.Text("vgci7v", Money(PieceCost(s.Piece, s.Tier)) + "  -  " + s.Plan.Count + " planned");
            v.Text("wwe80a", "/b").Text("re5and", "Editor").Hidden("xwd13a").Text("22del8", "").Text("2ppykx", "").Hidden("onb0wj").Text("gf0myt", "").Text("qs4c9b", "").Hidden("61vnx9");
        }

        // ---------- admin
        void BuildAdmin(BasePlayer p, string[] a)
        {
            if (!IsAdmin(p)) { Msg(p, "Admins only."); return; }
            int n;
            switch (Arg(a, 0))
            {
                case "": Open(p, "build_admin"); return;
                case "price": if (cfg.PiecePrice.ContainsKey(Arg(a, 1)) && int.TryParse(Arg(a, 2), out n) && n >= 0 && n <= 100000) { Log("build", p.displayName + " price " + Arg(a, 1) + " " + cfg.PiecePrice[Arg(a, 1)] + " -> " + n); cfg.PiecePrice[Arg(a, 1)] = n; } else Msg(p, "Price must be a whole number 0-100000."); break;
                case "tier": if (cfg.TierPrice.ContainsKey(Arg(a, 1)) && int.TryParse(Arg(a, 2), out n) && n >= 0 && n <= 100000) { Log("build", p.displayName + " tier " + Arg(a, 1) + " -> " + n); cfg.TierPrice[Arg(a, 1)] = n; } else Msg(p, "Surcharge must be a whole number 0-100000."); break;
                case "limit": if (int.TryParse(Arg(a, 1), out n) && n >= 1 && n <= 1000) cfg.PieceLimit = n; else Msg(p, "Limit must be 1-1000."); break;
                case "refund": if (int.TryParse(Arg(a, 1), out n) && n >= 0 && n <= 100) cfg.RefundPct = n; else Msg(p, "Refund must be 0-100."); break;
                case "hide": { var d = designs.FirstOrDefault(x => x.Name == Arg(a, 1)); if (d != null) { d.Shown = !d.Shown; Save("designs", designs); } break; }
                case "load":
                {
                    var d = designs.FirstOrDefault(x => x.Name == Arg(a, 1)); if (d == null) break;
                    builds[p.userID] = new BuildSession { Preview = AptOf(p.userID) == null, Plan = d.Plan.Select(x => new BPiece { X = x.X, Y = x.Y, F = x.F, Rot = x.Rot, Piece = x.Piece, Tier = x.Tier }).ToList(), Hint = "Preview of " + d.Name };
                    Open(p, "build_editor"); return;
                }
                case "reload": LoadDesigns(); Msg(p, designs.Count + " designs loaded from data/BrickCityPrison/designs.json."); break;
                case "save": SaveConfig(); Save("designs", designs); Msg(p, "Build settings saved."); Log("build", p.displayName + " saved build settings"); break;
            }
            Refresh(p, "build_admin");
        }

        void FillBuildAdmin(BasePlayer p, View v)
        {
            var rows = new[] { new[] { "eatx59", "foundation" }, new[] { "7t6owc", "triangle" }, new[] { "m6wmlq", "wall" }, new[] { "vvqcs6", "doorway" }, new[] { "4gwo2k", "maindoor" }, new[] { "2uvjdg", "window" }, new[] { "7bs9ma", "stairs" }, new[] { "8kk06e", "floor" } };
            string[] wood = N("build_admin", "Wood"), stone = N("build_admin", "Stone"), metal = N("build_admin", "Metal"), hqm = N("build_admin", "HQM");
            wood = wood.Where(x => x.Length == 6 && menus["build_admin"].ById[x][0].Raw.Contains("\"text\"")).ToArray();
            for (int i = 0; i < rows.Length; i++)
            {
                v.Input(rows[i][0], cfg.PiecePrice[rows[i][1]].ToString());
                v.Text(Pick(wood, i), Money(PieceCost(rows[i][1], "wood"))).Text(Pick(stone, i), Money(PieceCost(rows[i][1], "stone"))).Text(Pick(metal, i), Money(PieceCost(rows[i][1], "metal"))).Text(Pick(hqm, i), Money(PieceCost(rows[i][1], "hqm")));
            }
            v.Input("5y5434", cfg.TierPrice["wood"].ToString()).Input("vrwxqs", cfg.TierPrice["stone"].ToString()).Input("jvib6s", cfg.TierPrice["metal"].ToString()).Input("2s0nvp", cfg.TierPrice["hqm"].ToString());
            v.Input("no04vn", cfg.PieceLimit.ToString()).Input("05p27d", cfg.RefundPct.ToString());
            var kind = N("build_admin", "Kind text"); var file = N("build_admin", "File name"); var info = N("build_admin", "File info"); var dots = N("build_admin", "Tier dot");
            var shown = new[] { "hacxlg", "y0avot", "hrvids", "kk9xsi", "1i2ctr", "62gcys" }; var load = new[] { "686dn0", "c71hlu", "wd2cll", "858j1o", "7e7cgl", "wiywrj" };
            for (int i = 0; i < 6; i++)
            {
                if (i >= designs.Count) { v.Hidden(Pick(kind, i)).Hidden(Pick(file, i)).Hidden(Pick(info, i)).Hidden(shown[i]).Hidden(load[i]).Hidden(Pick(dots, i)); continue; }
                var d = designs[i];
                v.Text(Pick(kind, i), d.Kind).Text(Pick(file, i), d.Name + ".json").Text(Pick(info, i), SizeW(d.Size) + "x" + SizeW(d.Size) + "  -  " + d.Plan.Count + " pieces  -  " + TierName(d.WallGrade));
                v.Command(shown[i], "bcp.c build admin hide " + d.Name).Color(shown[i], d.Shown ? CGreen : "0.3 0.3 0.32 1").Command(load[i], "bcp.c build admin load " + d.Name);
                v.Color(Pick(dots, i), TierColor(d.WallGrade));
            }
            v.Text("ig0rh1", "L = default layout   D = design. The first shown design of each size sets the room's wall and floor tier.");
        }
