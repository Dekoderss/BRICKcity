        // Build editor: plan pieces on a 10 x 8 grid per floor of the player's room, pay once, then they are built in the sky.
        // A cell holds one floor piece (floor / foundation / triangle / stairs) and up to 4 edge pieces (wall, doorway, window, main door).
        class BuildSession { public string Piece = "foundation", Tier = "wood", Tool = "place", Hint = ""; public int Rot, Floor = 1, LastX = -1, LastY = -1; public List<BPiece> Plan = new List<BPiece>(); public List<BPiece> Remove = new List<BPiece>(); public bool Preview; public long ClearArm; public BPiece Upgrade; public Apt Virtual; public bool Saved; }   // Virtual = the room being planned before renting (aps_rent)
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
                case "piece": if (Palette.Contains(Arg(a, 1))) { s.Piece = Arg(a, 1); s.Tool = "place"; s.Hint = PaletteName(s.Piece) + " selected: click a square on the grid, or drag it there."; } break;
                case "tier":
                    if (!Tiers.Contains(Arg(a, 1))) break;
                    if (!TierOpen(p, Arg(a, 1))) { s.Hint = "LVL " + (Array.IndexOf(Tiers, Arg(a, 1)) + 1) + " " + TierName(Arg(a, 1)) + " is locked: learn Mason rank " + Array.IndexOf(Tiers, Arg(a, 1)) + " (Cell Block skills, /skills)."; break; }
                    s.Tier = Arg(a, 1); s.Hint = ""; break;
                case "rotate": s.Rot = (s.Rot + 90) % 360; break;
                case "floor":
                {
                    int f = Mathf.Clamp(ArgInt(a, 1, 1), 1, 3); int max = apt != null ? SizeFloors(apt.Size) : 3;
                    if (f > max) { s.Hint = "Your layout has " + max + " floor" + (max > 1 ? "s" : "") + ". Upgrade it for more (/myapt)."; break; }
                    if (!FloorOpen(s, apt, f)) { s.Hint = "Place stairs on floor " + (f - 1) + " first: they open +FLOOR."; break; }
                    s.Floor = f; s.Hint = ""; break;
                }
                case "tool": s.Tool = Arg(a, 1) == "remove" ? "remove" : "place"; break;
                case "cell": BuildCell(p, s, apt, ArgInt(a, 1, -1), ArgInt(a, 2, -1)); BuildPrune(s, apt); break;
                case "undo": if (s.Plan.Count > 0) { s.Plan.RemoveAt(s.Plan.Count - 1); s.Hint = "Undone."; } else if (s.Remove.Count > 0) { s.Remove.RemoveAt(s.Remove.Count - 1); s.Hint = "Removal undone."; } BuildPrune(s, apt); break;
                case "clear":
                    if (Now() - s.ClearArm > 5) { s.ClearArm = Now(); s.Hint = "Click CLEAR again to drop all " + s.Plan.Count + " planned pieces."; break; }
                    s.Plan.Clear(); s.Remove.Clear(); s.Hint = "Plan cleared."; break;
                case "review":
                {
                    var all0 = PlanAll(s, apt);
                    if (s.Virtual != null && !FootMode(all0)) { s.Hint = "Draw your room first: lay squares on floor 1."; break; }
                    if (FootMode(all0) && !all0.Any(b => b.F == 1 && b.Piece == "maindoor")) { s.Hint = "Add the door + airlock on an outside edge: it is the only way in and out."; break; }
                }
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
            int planCount = PieceCount(s, apt);
            int pmax = PieceMax(p.userID, apt);
            if (planCount >= pmax) { s.Hint = "Piece limit reached (" + pmax + "). Skills or VIP doors allow more."; return; }
            if (!TierOpen(p, s.Tier)) { s.Hint = TierName(s.Tier) + " is locked: pick an open LVL."; return; }
            if (s.Virtual != null && PlanCost(s) + PieceCost(s.Piece, s.Tier) + DownPayment(p, s.Virtual) > D(p).Cash) { s.Hint = "You can't afford that with the first rent: " + Money(D(p).Cash) + " cash."; return; }
            var all = PlanAll(s, apt); var foot = FootSet(all); bool fm = foot.Count > 0; int key = x * 10 + y;
            if (EntranceCell(all, ClearOf(apt), x, y) && s.Piece != "maindoor" && s.Floor == 1) { s.Hint = "The entrance stays clear: nothing goes in the airlock or the first squares behind it."; return; }
            if (s.Piece == "foundation" && s.Floor == 1)
            {
                if (foot.Contains(key)) { s.Hint = "That square is already part of your room."; return; }
                int sq = SquaresMax(p, apt);
                if (foot.Count >= sq) { s.Hint = "Your room is at its size limit: " + sq + " squares. The Floor Plan skill (APS tree) adds more."; return; }
                if (fm && !new[] { 0, 90, 180, 270 }.Any(r => foot.Contains((x + StepX(r)) * 10 + y + StepY(r)))) { s.Hint = "Squares must touch your room: put it next to one you already have."; return; }
            }
            else if (s.Piece == "triangle" && s.Floor == 1) { s.Hint = "Triangles go upstairs (floor 2+). Floor 1 is drawn with squares."; return; }
            else if (s.Piece == "maindoor")
            {
                if (s.Floor != 1) { s.Hint = "The door + airlock is your entrance: it goes on floor 1."; return; }
                if (!foot.Contains(key)) { s.Hint = "Lay squares first, then put the door on a square at the outside edge of your room."; return; }
                var outs = new[] { 0, 90, 180, 270 }.Where(r => !foot.Contains((x + StepX(r)) * 10 + y + StepY(r))).ToList();
                if (outs.Count == 0) { s.Hint = "That square is inside the room. The door goes on an outside edge."; return; }
                if (!foot.Contains((x - StepX(outs.Contains(s.Rot) ? s.Rot : outs[0])) * 10 + y - StepY(outs.Contains(s.Rot) ? s.Rot : outs[0]))) { s.Hint = "Behind the airlock must be a square of your room (the door opens into it)."; return; }
                s.Rot = outs.Contains(s.Rot) ? s.Rot : outs[0];   // face out by itself; R picks another outside edge
                var old = s.Plan.FirstOrDefault(b => b.Piece == "maindoor");
                if (old != null) s.Plan.Remove(old);
                else if (apt != null && apt.Pieces.Any(b => b.Piece == "maindoor" && !s.Remove.Contains(b))) { foreach (var b0 in apt.Pieces.Where(b => b.Piece == "maindoor" && !s.Remove.Contains(b)).ToList()) s.Remove.Add(b0); }
                s.Plan.Add(new BPiece { X = x, Y = y, F = 1, Rot = s.Rot, Piece = "maindoor", Tier = s.Tier });
                s.Hint = "Entrance at " + (char)('A' + x) + (y + 1) + ", facing " + Facing(s.Rot) + ". One door is the way in and out.";
                return;
            }
            else
            {
                if (fm && !foot.Contains(key)) { s.Hint = "Outside your room. Squares on floor 1 decide where the room is."; return; }
                if (!fm && s.Floor == 1) { s.Hint = "Lay squares on floor 1 first: they draw your room."; return; }
            }
            if (!edge)
            {
                if (PlannedOrBuilt(s, apt, x, y, s.Floor, false, 0) != null && !(s.Piece == "stairs" && s.Floor == 1)) { s.Hint = "This cell already has a floor piece. Remove it first."; return; }
                if (s.Piece == "stairs" && all.Any(b => b.X == x && b.Y == y && b.F == s.Floor && b.Piece == "stairs")) { s.Hint = "Stairs are already here."; return; }
                if (s.Piece == "stairs" && s.Floor >= (apt != null ? SizeFloors(apt.Size) : 3)) { s.Hint = "Stairs need a floor above. Your top floor has none."; return; }
                if (s.Floor > 1 && PlannedOrBuilt(s, apt, x, y, s.Floor - 1, false, 0) is BPiece below && below.Piece == "stairs") { s.Hint = "Stairs come up here: leave this cell open."; return; }
            }
            s.Plan.Add(new BPiece { X = x, Y = y, F = s.Floor, Rot = s.Rot, Piece = s.Piece, Tier = s.Tier });
            s.Hint = PieceName(s.Piece) + " planned at " + (char)('A' + x) + (y + 1) + (edge ? " (" + Facing(s.Rot) + " edge)" : "") + ".";
        }

        int PieceCount(BuildSession s, Apt apt) { return s.Plan.Count + (apt == null ? 0 : apt.Pieces.Count(b => (b.Net != 0 || apt == s.Virtual) && !s.Remove.Contains(b))); }
        static bool ShellPieceKind(BPiece b) { return b.F == 1 && (b.Piece == "foundation" || b.Piece == "maindoor"); }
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
            bool shell = FootMode(apt.Pieces) || s.Plan.Any(b => ShellPieceKind(b)) || s.Remove.Any(b => ShellPieceKind(b));
            foreach (var b in s.Remove) { if (!ShellPieceKind(b)) KillPiece(b); apt.Pieces.Remove(b); }   // shell parts go when the shell is rebuilt
            var add = s.Plan.ToList(); apt.Pieces.AddRange(add);
            lastBuild[p.userID] = new KeyValuePair<int, long>(add.Count, cost - refund);
            s.Plan.Clear(); s.Remove.Clear(); s.Hint = "";
            SpawnPieces(apt, add);
            if (shell) BuildShell(apt, null);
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
                if (ShellPiece(a, b)) continue;   // floor-plan squares and the entrance door are built by the shell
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
                        if (b.Piece == "maindoor" && e != null)
                        {
                            e2 = SpawnThing(DoorPrefab(b.Tier), c + off, Quaternion.Euler(0f, yaw, 0f), a.BuildingId);
                            // the airlock: walls on both side edges of the door's square (not where the outer wall already stands)
                            int n = SizeW(a.Size); var nets = new List<ulong>();
                            foreach (var r in new[] { (b.Rot + 90) % 360, (b.Rot + 270) % 360 })
                            {
                                bool outer = (r == 0 && b.Y == 0) || (r == 180 && b.Y == n - 1) || (r == 90 && b.X == n - 1) || (r == 270 && b.X == 0);
                                if (outer) continue;
                                Vector3 o2 = r == 0 ? new Vector3(0f, 0f, 1.5f) : r == 90 ? new Vector3(1.5f, 0f, 0f) : r == 180 ? new Vector3(0f, 0f, -1.5f) : new Vector3(-1.5f, 0f, 0f);
                                float y2 = r == 0 ? 270f : r == 90 ? 0f : r == 180 ? 90f : 180f;
                                var w = SpawnBlock(PWall, c + o2, Quaternion.Euler(0f, y2, 0f), a.BuildingId, g);
                                if (w != null && w.net != null) { w.OwnerID = a.Owner; nets.Add(w.net.ID.Value); }
                            }
                            if (nets.Count > 0) b.Net3 = nets[0]; if (nets.Count > 1) b.Net4 = nets[1];
                        }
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
            if (!TierOpen(p, tier)) { Msg(p, TierName(tier) + " is locked: learn Mason rank " + to + " (Cell Block skills, /skills)."); return; }
            int ct, ft; cfg.TierPrice.TryGetValue(tier, out ct); cfg.TierPrice.TryGetValue(b.Tier, out ft); long diff = Math.Max(0, ct - ft);
            if (!TakeCash(p, diff, "upgrade")) { Msg(p, "Upgrading costs " + Money(diff) + "."); return; }
            var e = BaseNetworkable.serverEntities.Find(new NetworkableId(b.Net)) as BuildingBlock;
            if (e != null) { e.SetGrade(GradeEnum(tier)); e.SetHealthToMax(); e.SendNetworkUpdate(); }
            if (b.F == 1 && b.Piece == "foundation" && FootMode(apt.Pieces))   // a floor-plan square: its walls and roof come along
            {
                string zz = (SizeW(apt.Size) - 1 - b.Y).ToString();
                foreach (var kv in apt.Shell.Where(k => k.Key.StartsWith("w" + b.X + "_" + b.Y + "_") || k.Key.StartsWith("r" + b.X + "_" + zz + "_")))
                { var we = BaseNetworkable.serverEntities.Find(new NetworkableId(kv.Value)) as BuildingBlock; if (we != null) { we.SetGrade(GradeEnum(tier)); we.SetHealthToMax(); we.SendNetworkUpdate(); } }
            }
            b.Tier = tier; Msg(p, PieceName(b.Piece) + " upgraded to " + TierName(tier) + (diff > 0 ? " for " + Money(diff) : "") + ".");
            Refresh(p, "build_upgrade");
        }

        // ---------- fillers
        static string TierColor(string t) { return t == "wood" ? "0.55 0.38 0.2 1" : t == "metal" ? "0.55 0.6 0.66 1" : t == "hqm" ? "0.35 0.45 0.62 1" : "0.62 0.6 0.56 1"; }
        // ---------- the editor window (drawn here; the export gives the header, cost box and bottom buttons)
        static readonly string[] Palette = { "foundation", "triangle", "maindoor", "stairs" };
        static string PaletteName(string p) { return p == "foundation" ? "Square" : p == "triangle" ? "Triangle" : p == "maindoor" ? "Door + airlock" : p == "stairs" ? "Stairs" : PieceName(p); }
        const string BeF = "bcp.build_editor.frame", BeL = "bcp.build_editor.L", BeTri = "shape-1fik8mt11etxb7.png";
        const float BeCell = 57f, BeGx = 303f, BeGy = 124f;
        // which levels a player may use: wood always, then one per rank of the Mason skill (build.tier); admins all
        bool TierOpen(BasePlayer p, string tier) { int i = Array.IndexOf(Tiers, tier); return i == 0 || (i > 0 && (IsAdmin(p) || Effect(p.userID, "build.tier") >= i)); }
        // a floor above 1 opens only when stairs (planned or built) lead up to it from the floor below
        bool HasStairs(BuildSession s, Apt apt, int f) { return s.Plan.Any(b => b.F == f && b.Piece == "stairs") || (apt != null && apt.Pieces.Any(b => b.F == f && b.Piece == "stairs" && !s.Remove.Contains(b))); }
        bool FloorOpen(BuildSession s, Apt apt, int f) { int max = apt != null ? SizeFloors(apt.Size) : 3; return f == 1 || (f <= max && HasStairs(s, apt, f - 1) && FloorOpen(s, apt, f - 1)); }
        // drop planned pieces on floors that lost their stairs (so nothing floats)
        // built (minus removals) + planned pieces
        List<BPiece> PlanAll(BuildSession s, Apt apt) { return (apt != null ? apt.Pieces.Where(b => !s.Remove.Contains(b)) : Enumerable.Empty<BPiece>()).Concat(s.Plan).ToList(); }
        // the airlock square and the squares straight behind it (door rule "airclear", default 2)
        int ClearOf(Apt apt) { var d = apt != null ? DoorOf(apt) : null; return d != null && d.Id != 0 ? Math.Max(0, RI(d, "airclear")) : 2; }
        bool EntranceCell(List<BPiece> all, int clear, int x, int y)
        {
            var d = all.FirstOrDefault(b => b.F == 1 && b.Piece == "maindoor"); if (d == null) return false;
            for (int i = 0; i <= clear; i++) if (x == d.X - StepX(d.Rot) * i && y == d.Y - StepY(d.Rot) * i) return true;
            return false;
        }
        // how many floor squares the room may have: door rule "squares" (0 = half the lot), plus the Floor Plan skill, at most the whole lot
        int SquaresMax(BasePlayer p, Apt apt)
        {
            int n = apt != null ? SizeW(apt.Size) : 8; AptDoor d = apt != null ? DoorOf(apt) : null;
            int b0 = d != null && d.Id != 0 && RI(d, "squares") > 0 ? RI(d, "squares") : Math.Max(4, n * n / 2);
            return Math.Min(n * n, b0 + (int)Effect(p.userID, "apt.squares"));
        }
        void BuildPrune(BuildSession s, Apt apt)
        {
            // squares gone: the door and the upstairs pieces over them go too
            var foot = FootSet(PlanAll(s, apt));
            if (foot.Count > 0)
            {
                int k = s.Plan.RemoveAll(b => (b.Piece == "maindoor" && (!foot.Contains(b.X * 10 + b.Y) || foot.Contains((b.X + StepX(b.Rot)) * 10 + b.Y + StepY(b.Rot)))) || (b.F > 1 && !foot.Contains(b.X * 10 + b.Y)) || (b.F == 1 && b.Piece == "stairs" && !foot.Contains(b.X * 10 + b.Y)));
                if (k > 0) s.Hint += "  " + k + " planned piece(s) off your room were dropped.";
            }
            int n = s.Plan.RemoveAll(b => b.F > 1 && !FloorOpen(s, apt, b.F));
            if (n > 0) s.Hint += "  " + n + " planned piece(s) upstairs dropped: no stairs lead there.";
            if (!FloorOpen(s, apt, s.Floor)) s.Floor = 1;
        }
        static string Drag(string filter) { return "{\"type\":\"Draggable\",\"filter\":\"" + filter + "\",\"dropAnywhere\":false,\"limitToParent\":false,\"keepOnTop\":true,\"dragAlpha\":0.85}"; }
        static string Slot(string filter) { return "{\"type\":\"Slot\",\"filter\":\"" + filter + "\"}"; }
        // the little picture of a piece: inside a box of w x w at (x, y) of parent
        static void PieceGlyph(List<string> o, string name, string parent, string piece, float x, float y, float w, string col, string comps = "")
        {
            string c = comps != "" ? "," + comps : "";
            if (piece == "triangle") o.Add(E(name, parent, AaPng(BeTri, col) + c + "," + Rt(x, y, x + w, y + w)));
            else if (piece == "stairs")
            {
                o.Add(E(name, parent, Img("0 0 0 0.01") + c + "," + Rt(x, y, x + w, y + w)));
                for (int i = 0; i < 4; i++) { float t = w * (0.08f + i * 0.24f); o.Add(E(name + ".s" + i, name, Img(col) + "," + Rt(w * 0.12f, t, w * 0.88f, t + w * 0.14f))); }
            }
            else if (piece == "maindoor")
            {
                o.Add(E(name, parent, Img("0 0 0 0.01") + c + "," + Rt(x, y, x + w, y + w)));
                o.Add(E(name + ".a", name, Img("0.55 0.6 0.66 1") + "," + Rt(0, 0, w * 0.16f, w)));
                o.Add(E(name + ".b", name, Img("0.55 0.6 0.66 1") + "," + Rt(w * 0.84f, 0, w, w)));
                o.Add(E(name + ".d", name, Img(PmAcc) + "," + Rt(w * 0.2f, 0, w * 0.8f, w * 0.2f)));
            }
            else o.Add(E(name, parent, Img(col) + c + "," + Rt(x, y, x + w, y + w)));
        }
        void FillBuildEditor(BasePlayer p, View v)
        {
            var s = BuildSessionOf(p.userID) ?? new BuildSession(); var apt = BuildApt(p, s); int n = apt != null ? SizeW(apt.Size) : 8;
            if (!TierOpen(p, s.Tier)) s.Tier = "wood";
            if (!Palette.Contains(s.Piece)) s.Piece = "foundation";
            var d = apt != null ? DoorOf(apt) : null; var o = v.Raw;
            v.Text("e6kzq0", d != null ? d.Label + "  -  " + d.Block + "  -  " + SizeName(apt.Size) + ", " + n + "x" + n + " squares of 3 m" : "Design preview");
            const string pan = "0.118 0.114 0.106 1", cellC = "0.165 0.19 0.215 1";
            // ---- left: pieces, tool, limit
            o.Add(E(BeL + ".lp", BeF, Img(pan) + "," + Rt(16, 62, 236, 624)));
            o.Add(E(BeL + ".lph", BeL + ".lp", Tx("PIECES", 11, PmDim) + "," + Rt(12, 6, 120, 26)));
            o.Add(E(BeL + ".lps", BeL + ".lp", Tx("drag or click", 9, PmDim, "MiddleRight", "robotocondensed-regular.ttf") + "," + Rt(100, 6, 208, 26)));
            for (int i = 0; i < Palette.Length; i++)
            {
                var pc = Palette[i]; bool on = s.Piece == pc && s.Tool == "place"; float y0 = 32 + i * 70; var t = BeL + ".p" + i;
                AaBtn(o, t, BeL + ".lp", 8, y0, 212, y0 + 64, "bcp.c build piece " + pc, on ? "0.36 0.2 0.12 1" : "0.16 0.152 0.142 1", "", 10, PmText);
                var b = t + ".b"; int price; cfg.PiecePrice.TryGetValue(pc, out price);
                o.Add(E(t + ".bx", b, Img("0.07 0.075 0.08 1") + "," + Slot("bpiece") + "," + Rt(8, 8, 56, 56)));   // the stack sits in a slot: dropped back here = nothing happens
                if (on) { o.Add(E(t + ".sel", b, Img(PmAcc) + "," + Rt(0, 10, 4, 54))); o.Add(E(t + ".st", b, Tx("SELECTED", 9, PmAcc, "MiddleRight") + "," + Rt(120, 34, 200, 52))); }
                // a stack of copies: drag the top one onto the grid, the next one waits underneath
                for (int k = 0; k < 3; k++) PieceGlyph(o, "bcp.build_editor.dg." + pc + "." + k, t + ".bx", pc, 6, 6, 36, TierColor(s.Tier), Drag("bpiece"));
                o.Add(E(t + ".n", b, Tx(PaletteName(pc), 13, on ? PmAcc : PmText) + "," + Rt(64, 10, 204, 32)));
                o.Add(E(t + ".c", b, Tx(Money(price) + " + " + TierName(s.Tier) + " " + Money(PieceCost(pc, s.Tier) - price), 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(64, 32, 204, 52)));
                if (pc == "stairs") o.Add(E(t + ".x", b, Tx("opens +FLOOR", 9, AaGold, "MiddleRight") + "," + Rt(120, 10, 200, 32)));
            }
            // tool row and piece limit, right under the pieces
            o.Add(E(BeL + ".th", BeL + ".lp", Tx("TOOL", 10, PmDim) + "," + Rt(12, 318, 120, 334)));
            var tools = new[] { "place|PLACE|bcp.c build tool place", "upgrade|UPGRADE|bcp.c build upgradepick", "remove|REMOVE|bcp.c build tool remove" };
            for (int i = 0; i < 3; i++) { var q = tools[i].Split('|'); bool on = s.Tool == q[0]; float x0 = 8 + i * 70; AaBtn(o, BeL + ".t" + i, BeL + ".lp", x0, 338, x0 + 64, 366, q[2], on ? PmAcc : AaBg, q[1], 10, on ? AaOnText : PmText); }
            int count = PieceCount(s, apt), pmax = PieceMax(p.userID, apt); float frac = Mathf.Clamp01((float)count / Math.Max(1, pmax));
            o.Add(E(BeL + ".lh", BeL + ".lp", Tx("PIECE LIMIT", 10, PmDim) + "," + Rt(12, 378, 120, 394)));
            o.Add(E(BeL + ".lv", BeL + ".lp", Tx(count + " / " + pmax, 12, count >= pmax ? PmRed : PmText, "MiddleRight") + "," + Rt(100, 376, 210, 396)));
            AaBtn(o, BeL + ".lt", BeL + ".lp", 8, 400, 212, 410, "", "0.07 0.075 0.08 1", "", 8, PmText);
            if (frac > 0.02f) AaBtn(o, BeL + ".lf", BeL + ".lp", 8, 400, 8 + Math.Max(10, 204 * frac), 410, "", count >= pmax ? PmRed : AaGold, "", 8, PmText);
            var allP = PlanAll(s, apt); var foot = FootSet(allP); bool fm = foot.Count > 0; int sqMax = SquaresMax(p, apt);
            o.Add(E(BeL + ".qh", BeL + ".lp", Tx("ROOM SIZE", 10, PmDim) + "," + Rt(12, 418, 120, 434)));
            o.Add(E(BeL + ".qv", BeL + ".lp", Tx(foot.Count + " / " + sqMax + " squares", 12, foot.Count >= sqMax ? PmRed : PmText, "MiddleRight") + "," + Rt(80, 416, 210, 436)));
            o.Add(E(BeL + ".tip", BeL + ".lp", Tx("1. Lay squares on floor 1: walls and roof follow them.", 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 446, 210, 474)));
            o.Add(E(BeL + ".tip2", BeL + ".lp", Tx("2. Put the door + airlock on an outside edge. It is the only way in and out.", 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 476, 210, 504)));
            o.Add(E(BeL + ".tip3", BeL + ".lp", Tx("3. Stairs open the next floor. Inside is yours to fill later.", 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 506, 210, 534)));
            // ---- centre: floor tabs, grid, status
            int floors = apt != null ? SizeFloors(apt.Size) : 3;
            for (int f = 1; f <= 3; f++)
            {
                bool open = FloorOpen(s, apt, f), on = s.Floor == f; float x0 = 252 + (f - 1) * 100;
                string lab = f == 1 ? "FLOOR 1" : f > floors ? "LOCKED" : open ? "FLOOR " + f : "+FLOOR " + f;
                AaBtn(o, BeL + ".f" + f, BeF, x0, 62, x0 + 94, 90, open || f == 1 ? "bcp.c build floor " + f : "bcp.c build floor " + f, on ? PmAcc : open ? AaBg : "0.13 0.124 0.116 1", lab, 11, on ? AaOnText : open ? PmText : "1 1 1 0.35");
            }
            o.Add(E(BeL + ".fh", BeF, Tx(FloorOpen(s, apt, Math.Min(3, s.Floor + 1)) || s.Floor >= floors ? "" : "Place stairs to open the next floor", 10, AaGold, "MiddleRight") + "," + Rt(560, 62, 900, 90)));
            o.Add(E(BeL + ".gp", BeF, Img("0.078 0.09 0.102 1") + "," + Rt(252, 96, 900, 588)));
            for (int x = 0; x < 10; x++) o.Add(E(BeL + ".cx" + x, BeF, Tx(((char)('A' + x)).ToString(), 10, x < n ? PmDim : "1 1 1 0.2", "MiddleCenter") + "," + Rt(BeGx + x * BeCell, 102, BeGx + (x + 1) * BeCell, 120)));
            for (int y = 0; y < 8; y++) o.Add(E(BeL + ".cy" + y, BeF, Tx((y + 1).ToString(), 10, y < n ? PmDim : "1 1 1 0.2", "MiddleCenter") + "," + Rt(BeGx - 24, BeGy + y * BeCell, BeGx - 2, BeGy + (y + 1) * BeCell)));
            var all = (apt != null ? apt.Pieces.Where(b => !s.Remove.Contains(b)) : Enumerable.Empty<BPiece>()).Select(b => new KeyValuePair<BPiece, bool>(b, true)).Concat(s.Plan.Select(b => new KeyValuePair<BPiece, bool>(b, false))).ToList();
            for (int x = 0; x < 10; x++) for (int y = 0; y < 8; y++)
            {
                float cx = BeGx + x * BeCell, cy = BeGy + y * BeCell; var c = BeL + ".g" + x + "_" + y;
                if (x >= n || y >= n) { o.Add(E(c, BeF, Img("0.06 0.066 0.074 1") + "," + Rt(cx + 1.5f, cy + 1.5f, cx + BeCell - 1.5f, cy + BeCell - 1.5f))); continue; }
                if (fm && s.Floor > 1 && !foot.Contains(x * 10 + y)) { o.Add(E(c, BeF, Img("0.06 0.066 0.074 1") + "," + Rt(cx + 1.5f, cy + 1.5f, cx + BeCell - 1.5f, cy + BeCell - 1.5f))); continue; }
                var here = all.Where(kv => kv.Key.X == x && kv.Key.Y == y && kv.Key.F == s.Floor).ToList();
                var floor = here.FirstOrDefault(kv => kv.Key.Piece == "stairs"); if (floor.Key == null) floor = here.FirstOrDefault(kv => !IsEdge(kv.Key.Piece));   // stairs on a square: show the stairs
                var below = s.Floor > 1 ? all.FirstOrDefault(kv => kv.Key.X == x && kv.Key.Y == y && kv.Key.F == s.Floor - 1 && kv.Key.Piece == "stairs") : default(KeyValuePair<BPiece, bool>);
                bool last = s.LastX == x && s.LastY == y;
                o.Add(E(c, BeF, Slot("bpiece") + "," + Rt(cx + 1.5f, cy + 1.5f, cx + BeCell - 1.5f, cy + BeCell - 1.5f)));   // drop target; Rust paints slots dark, the cell button on top hides that
                c += ".b"; o.Add(E(c, c.Substring(0, c.Length - 2), Bt("bcp.c build cell " + x + " " + y, last ? "0.22 0.25 0.28 1" : cellC) + "," + Full()));
                float w = BeCell - 3f;
                if (floor.Key != null)
                {
                    var col = TierColor(floor.Key.Tier); if (!floor.Value) col = col.Replace(" 1", " 0.7");
                    if (floor.Key.Piece == "stairs") { o.Add(E(c + ".fb", c, Img("0.1 0.1 0.1 0.5") + "," + Rt(4, 4, w - 4, w - 4))); PieceGlyph(o, c + ".fp", c, "stairs", 6, 6, w - 12, col); }
                    else if (floor.Key.Piece == "triangle") PieceGlyph(o, c + ".fp", c, "triangle", 3, 3, w - 6, col);
                    else o.Add(E(c + ".fp", c, Img(col) + "," + Rt(3, 3, w - 3, w - 3)));
                    if (!floor.Value) o.Add(E(c + ".pl", c, Img(AaGold) + "," + Rt(w - 10, 3, w - 3, 10)));   // gold corner = planned, not built yet
                }
                else if (below.Key != null) o.Add(E(c + ".up", c, Tx("STAIRS UP", 9, AaGold, "MiddleCenter") + "," + Full()));
                if (s.Floor == 1 && EntranceCell(allP, ClearOf(apt), x, y))
                {
                    bool air = here.Any(k => k.Key.Piece == "maindoor");
                    o.Add(E(c + ".ez", c, Img(air ? "0.35 0.55 0.75 0.35" : "0.8 0.28 0.22 0.4") + "," + Rt(3, 3, w - 3, w - 3)));
                    o.Add(E(c + ".ezt", c, Tx(air ? "AIRLOCK" : "CLEAR", 9, "1 1 1 0.95", "MiddleCenter") + "," + Full()));
                }
                if (fm && foot.Contains(x * 10 + y))
                    foreach (var r in new[] { 0, 90, 180, 270 })
                        if (!foot.Contains((x + StepX(r)) * 10 + y + StepY(r)) && !here.Any(k => k.Key.Piece == "maindoor" && k.Key.Rot == r))
                            o.Add(E(c + ".w" + r, c, Img("0.85 0.8 0.72 0.9") + "," + (r == 0 ? Rt(0, 0, w, 4) : r == 90 ? Rt(w - 4, 0, w, w) : r == 180 ? Rt(0, w - 4, w, w) : Rt(0, 0, 4, w))));   // the outer wall that will stand here
                foreach (var kv in here.Where(k => IsEdge(k.Key.Piece)))
                {
                    var b = kv.Key; string col = b.Piece == "maindoor" ? PmAcc : b.Piece == "window" ? "0.55 0.75 0.85 1" : TierColor(b.Tier); if (!kv.Value) col = col.Replace(" 1", " 0.75");
                    Func<int, string> edge = r => r == 0 ? Rt(0, 0, w, 6) : r == 90 ? Rt(w - 6, 0, w, w) : r == 180 ? Rt(0, w - 6, w, w) : Rt(0, 0, 6, w);
                    o.Add(E(c + ".e" + b.Rot, c, Img(col) + "," + edge(b.Rot)));
                    if (b.Piece == "maindoor") foreach (var r2 in new[] { (b.Rot + 90) % 360, (b.Rot + 270) % 360 }) o.Add(E(c + ".a" + b.Rot + "_" + r2, c, Img("0.55 0.6 0.66 0.9") + "," + edge(r2)));
                }
            }
            AaBtn(o, BeL + ".st", BeF, 252, 596, 900, 624, "", "0.078 0.09 0.102 1", "", 10, PmText);
            o.Add(E(BeL + ".stt", BeL + ".st.b", Tx(s.Hint != "" ? s.Hint : PaletteName(s.Piece) + "  -  " + TierName(s.Tier) + "  -  " + Money(PieceCost(s.Piece, s.Tier)) + (IsEdge(s.Piece) ? "  -  facing " + Facing(s.Rot) : ""), 11, PmText) + "," + Rt(14, 0, 520, 28)));
            o.Add(E(BeL + ".stk", BeL + ".st.b", Tx("R rotate   Z undo", 10, PmDim, "MiddleRight") + "," + Rt(500, 0, 636, 28)));
            // ---- right: LVL (material levels, unlocked by the Mason skill)
            o.Add(E(BeL + ".rp", BeF, Img(pan) + "," + Rt(917.33f, 62, 1144, 386)));
            o.Add(E(BeL + ".rph", BeL + ".rp", Tx("LVL", 11, PmDim) + "," + Rt(12, 6, 120, 26)));
            o.Add(E(BeL + ".rps", BeL + ".rp", Tx("Mason skill unlocks", 9, PmDim, "MiddleRight", "robotocondensed-regular.ttf") + "," + Rt(90, 6, 216, 26)));
            var tex = new Dictionary<string, string> { { "wood", "textures-tex-paper.png" }, { "stone", "textures-tex-concrete.png" }, { "metal", "textures-tex-diamond-plate.png" }, { "hqm", "textures-tex-brushed-metal.png" } };
            for (int i = 0; i < 4; i++)
            {
                var t = Tiers[i]; bool open = TierOpen(p, t), on = s.Tier == t; float y0 = 32 + i * 72; var b = BeL + ".v" + i; int add; cfg.TierPrice.TryGetValue(t, out add);
                AaBtn(o, b, BeL + ".rp", 8, y0, 218.67f, y0 + 66, "bcp.c build tier " + t, on ? "0.3 0.18 0.12 1" : open ? "0.16 0.152 0.142 1" : "0.12 0.115 0.108 1", "", 10, PmText);
                o.Add(E(b + ".sw", b + ".b", Img(TierColor(t).Replace(" 1", open ? " 1" : " 0.35")) + "," + Rt(10, 13, 50, 53)));
                o.Add(E(b + ".tx", b + ".sw", AaPng(tex[t], open ? "1 1 1 0.35" : "1 1 1 0.12") + "," + Full()));
                o.Add(E(b + ".n", b + ".b", Tx("LVL " + (i + 1) + "  " + Up(TierName(t)), 13, on ? PmAcc : open ? PmText : "1 1 1 0.4") + "," + Rt(60, 12, 200, 34)));
                o.Add(E(b + ".s", b + ".b", Tx(open ? (add > 0 ? "+" + Money(add) + " a piece" : "no extra cost") : "LOCKED  -  Mason rank " + i, 10, open ? PmDim : AaGold, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(60, 34, 206, 54)));
                if (on) o.Add(E(b + ".ok", b + ".b", Img(PmAcc) + "," + Rt(198, 26, 206, 34)));
            }
            // ---- right: cost box and buttons (export, moved by patches.py)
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
        // drag and drop: a piece from the left stack dropped on a grid cell = place it there
        void OnCuiDraggableDrop(BasePlayer p, string draggedName, string draggedSlot, string swappedName, string swappedSlot)
        {
            if (p == null || draggedName == null || !draggedName.StartsWith("bcp.build_editor.dg.")) return;
            Puts("[build drop] " + p.displayName + ": " + draggedName + " -> " + draggedSlot + " (swap " + swappedName + " / " + swappedSlot + ")");
            var s = BuildSessionOf(p.userID); if (s == null) return;
            var piece = draggedName.Split('.')[3];
            if (draggedSlot != null && draggedSlot.StartsWith(BeL + ".g") && Palette.Contains(piece))
            {
                var xy = draggedSlot.Substring(BeL.Length + 2).Split('.')[0].Split('_'); int x, y;
                if (xy.Length == 2 && int.TryParse(xy[0], out x) && int.TryParse(xy[1], out y)) { s.Piece = piece; s.Tool = "place"; BuildCell(p, s, BuildApt(p, s), x, y); }
            }
            Refresh(p, "build_editor"); Refresh(p, "build_hud");   // redraw: the dragged copy goes back on its stack
        }
        // what players build by hand inside a rented room stays at the grade they placed it; the room's own pieces upgrade through the editor
        object CanChangeGrade(BasePlayer p, BuildingBlock block, BuildingGrade.Enum grade, ulong skin)
        {
            if (p == null || block == null || IsAdmin(p)) return null;
            return AptAt(block.transform.position) != null ? (object)false : null;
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
