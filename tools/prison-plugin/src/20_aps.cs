        // Apartments (APS): rentable map doors that lead to a room built in the sky. Rent per day, keys, party access, ally PIN,
        // upgrades, give back, eviction with a storage locker, waitlist and the admin manager.
        class AptDoor
        {
            public int Id; public float X, Y, Z, EX, EY, EZ; public string Label = "", Block = "", Type = "apartment", Desc = "";
            public int Rent; public bool Enabled = true, NpcHome, Auto; public int Apt, Renters;
            public List<ulong> Wait = new List<ulong>(); public ulong ReservedFor; public long ReservedUntil;
            // 22_doors.cs: category, rule overrides, business renter
            public string Cat = "apartment", OwnerName = "", ShopName = ""; public Dictionary<string, string> R = new Dictionary<string, string>();
            public ulong Owner; public long PaidUntil, Overdue, Since; public List<ulong> Keys = new List<ulong>(); public bool ShopOpen; public List<string> Log = new List<string>();
            public List<string> Tags = new List<string>();   // free tags, e.g. prison, cell, staff (41_prisonzones.cs)
            public float LX, LY, LZ; public bool LSet, LFlip;   // code lock spot, local to the door's lock bone (MOVE LOCK)
            [JsonIgnore] public Vector3 Pos { get { return new Vector3(X, Y, Z); } }
            [JsonIgnore] public Vector3 Exit { get { return EX == 0 && EZ == 0 ? new Vector3(X, Y, Z) : new Vector3(EX, EY, EZ); } }
        }
        class BPiece { public int X, Y, F, Rot; public string Piece = "", Tier = "stone"; public ulong Net, Net2, Net3, Net4; }   // Net3/4 = airlock walls of a main door
        class Apt
        {
            public int Id, Door, Slot, Late, Exits; public ulong Owner; public string OwnerName = "", Size = "small", Pin = "";
            public long PaidUntil, Overdue, Since, Deposit, TotalPaid, LastWarn; public bool Furnished, Party = true;
            public Dictionary<ulong, long> Keys = new Dictionary<ulong, long>(); public Dictionary<ulong, long> KeysTaken = new Dictionary<ulong, long>();
            public List<string> Log = new List<string>(); public Dictionary<string, ulong> Shell = new Dictionary<string, ulong>();
            public uint BuildingId; public ulong Gate; public List<ulong> ExitGates = new List<ulong>(); public List<BPiece> Pieces = new List<BPiece>();
            public List<ulong> Extras = new List<ulong>(); public int SkyV;   // SkyV 2 = built in the new corners
            public string Design = "", Profile = ""; public bool Venue, Staging, WithInterior;   // 23_venues.cs: a public door's own room, or an admin's design room
        }
        class Locker { public ulong Owner; public long Until; public string From = ""; public List<string> Items = new List<string>(); }
        partial class ApsFile { public int NextDoor = 1, NextApt = 1; public Dictionary<int, AptDoor> Doors = new Dictionary<int, AptDoor>(); public Dictionary<int, Apt> Apts = new Dictionary<int, Apt>(); public List<Locker> Lockers = new List<Locker>(); public string TakenDay = ""; public long TakenToday; }
        ApsFile apsData;
        class Design { public string Name = "", Size = "small", Kind = "D"; public bool Shown = true; public string WallGrade = "stone", FloorGrade = "stone"; public List<BPiece> Plan = new List<BPiece>(); public List<DThing> Interior = new List<DThing>(); }
        class DThing { public string Prefab = ""; public float X, Y, Z, Yaw; public ulong Skin; }   // furniture of a design, relative to the room origin
        readonly List<Design> designs = new List<Design>();

        static readonly string[] SizeOrder = { "small", "medium", "large" };
        static int SizeW(string s) { return s == "large" ? 8 : s == "medium" ? 6 : 4; }
        static int SizeFloors(string s) { return s == "large" ? 3 : s == "medium" ? 2 : 1; }
        static string SizeName(string s) { return s == "large" ? "Penthouse" : s == "medium" ? "Loft" : "Starter cell"; }
        static string DefaultSize(string type) { return type == "vip" ? "large" : type == "cell" ? "small" : "medium"; }
        static string TypeName(string t) { return t == "vip" ? "VIP" : t == "cell" ? "Cell" : "Apartment"; }
        int SizeRent(string size) { return size == "large" ? cfg.DoorRentVip : size == "medium" ? cfg.DoorRentApartment : cfg.DoorRentCell; }
        int DoorRent(AptDoor d) { return d.Rent > 0 ? d.Rent : SizeRent(DefaultSize(d.Type)); }
        int RentFor(Apt a, BasePlayer owner = null)
        {
            var d = DoorOf(a); bool vip = owner != null ? IsVip(owner) : permission.UserHasPermission(a.Owner.ToString(), PermVip);
            if (owner != null && permission.UserHasPermission(owner.UserIDString, PermBypassRent)) return 0;
            int r = a.Size == DefaultSize(d.Type) ? DoorRent(d) : SizeRent(a.Size);
            if (!vip) r += a.Exits * cfg.ExitRentPerDay;
            r = r * cfg.RentScalePct / 100;
            var disc = (vip ? cfg.VipDiscountPct : 0) + (int)Effect(a.Owner, "rent.discount") + (Happy() ? cfg.HappyPct : 0);
            return Math.Max(0, r * (100 - Mathf.Clamp(disc, 0, 90)) / 100);
        }
        AptDoor DoorOf(Apt a) { AptDoor d; return a != null && apsData.Doors.TryGetValue(a.Door, out d) ? d : new AptDoor { Label = "?" }; }
        Apt AptOf(ulong owner) { foreach (var a in apsData.Apts.Values) if (a.Owner == owner) return a; return null; }
        Apt AptOfDoor(AptDoor d) { Apt a; return d != null && d.Apt != 0 && apsData.Apts.TryGetValue(d.Apt, out a) ? a : null; }
        int BuiltCount(Apt a) { return a == null ? 0 : a.Pieces.Count(x => x.Net != 0); }
        void AptLog(Apt a, string text) { a.Log.Insert(0, DateTime.Now.ToString("MMM dd HH:mm", CultureInfo.InvariantCulture).ToUpperInvariant() + "|" + text); if (a.Log.Count > 20) a.Log.RemoveAt(20); }

        // who may walk in: owner, key holders, team members (party on), PIN guests
        readonly Dictionary<int, HashSet<ulong>> pinGuests = new Dictionary<int, HashSet<ulong>>();
        bool CanEnter(Apt a, ulong id)
        {
            if (a == null) return false;
            if (a.Owner == id || a.Keys.ContainsKey(id)) return true;
            HashSet<ulong> g; if (pinGuests.TryGetValue(a.Id, out g) && g.Contains(id)) return true;
            if (a.Party) { var team = RelationshipManager.ServerInstance?.FindPlayersTeam(a.Owner); if (team != null && team.members.Contains(id)) return true; }
            return false;
        }
        bool CanEnterDoor(int doorId, ulong id) { AptDoor d; return apsData.Doors.TryGetValue(doorId, out d) && CanEnter(AptOfDoor(d), id); }

        // ---------- per-player session
        partial class ApsView { public string Filter = "all", Search = "", AdminFilter = "all", AdminSearch = ""; public int Page, AdminPage, Days = 1, Door, AdminSel; public long ArmAt; public string ArmWhat = ""; }
        readonly Dictionary<ulong, ApsView> apsViews = new Dictionary<ulong, ApsView>();
        ApsView AV(BasePlayer p) { ApsView v; if (!apsViews.TryGetValue(p.userID, out v)) apsViews[p.userID] = v = new ApsView(); return v; }

        readonly Dictionary<ulong, int> doorByNet = new Dictionary<ulong, int>();   // street door entity -> door id
        readonly Dictionary<ulong, int> gateByNet = new Dictionary<ulong, int>();   // sky gate / exit -> apartment id
        readonly HashSet<ulong> protectedNet = new HashSet<ulong>();
        readonly Dictionary<ulong, float> combatAt = new Dictionary<ulong, float>();
        bool InCombat(BasePlayer p) { float t; return combatAt.TryGetValue(p.userID, out t) && Time.realtimeSinceStartup - t < 30f; }

        void ApsInit()
        {
            apsData = Load<ApsFile>("apartments");
            Route("aps", CmdAps); DoorsInit();
            Route("myapt", (p, a) => MyDoorsDraw(p, 0));
            Route("apsadmin", (p, a) => AaOpen(p), true);
            Route("rentprompt", (p, a) => Popup(p, "aps_prompt", 5f), true);   // admin preview of the popup
            Route("rentdue", (p, a) => Popup(p, "aps_evict_warning", 10f), true);   // admin preview of the popup
            Fill("aps_prompt", FillApsPrompt); Fill("aps_rent", FillApsRent); Fill("aps_browse", FillApsBrowse); Fill("aps_details", FillApsDetails);
            Fill("aps_mine", FillApsMine); Fill("aps_keys", FillApsKeys); Fill("aps_upgrade", FillApsUpgrade); Fill("aps_leave", FillApsLeave);
            Fill("aps_evict_warning", FillApsWarn); Fill("aps_admin", FillApsAdmin);
            LoadDesigns();
        }
        void ApsSave() { if (apsData != null) Save("apartments", apsData); }

        void LoadDesigns()
        {
            designs.Clear();
            var file = Load<List<Design>>("designs");
            if (file.Count == 0)
            {
                file = new List<Design>
                {
                    new Design { Name = "cellblock_c_starter", Size = "small", Kind = "L", WallGrade = "stone" },
                    new Design { Name = "two_floor_loft", Size = "medium", WallGrade = "metal" },
                    new Design { Name = "bunker_hqm", Size = "small", WallGrade = "hqm" },
                    new Design { Name = "shack_wood", Size = "small", Kind = "L", WallGrade = "wood", FloorGrade = "wood" },
                    new Design { Name = "penthouse_vip", Size = "large", WallGrade = "hqm", FloorGrade = "metal" },
                    new Design { Name = "corner_studio", Size = "medium", WallGrade = "stone" },
                };
                file[1].Plan.Add(new BPiece { X = 0, Y = 0, F = 1, Rot = 0, Piece = "stairs", Tier = "metal" });
                file[4].Plan.Add(new BPiece { X = 0, Y = 0, F = 1, Rot = 0, Piece = "stairs", Tier = "metal" });
                file[5].Plan.Add(new BPiece { X = 2, Y = 2, F = 1, Rot = 0, Piece = "wall", Tier = "stone" });
                Save("designs", file);
            }
            designs.AddRange(file);
        }

        void ApsStart()
        {
            // find the map doors again (net ids change after a restart)
            foreach (var d in apsData.Doors.Values) LinkDoor(d);
            // sky rooms survive restarts as saved entities: re-register them, rebuild missing ones
            foreach (var a in apsData.Apts.Values.ToList())
            {
                if (a.Staging) { ClearRoom(a, false); RemoveAutoZones(a); apsData.Apts.Remove(a.Id); continue; }   // a design room left by a restart
                if (a.Gate != 0) gateByNet[a.Gate] = a.Id;
                foreach (var g in a.ExitGates) gateByNet[g] = a.Id;
                foreach (var n in a.Shell.Values) protectedNet.Add(n);
                if (a.SkyV < 2) { if (a.Shell.Count > 0) SkyMove(a); else a.SkyV = 2; }
                bool missing = a.Shell.Count == 0 || a.Shell.Values.Any(n => BaseNetworkable.serverEntities.Find(new NetworkableId(n)) == null);
                if (missing) BuildShell(a, null);
                AutoZonesFor(a);
            }
            var day = DateTime.Now.ToString("yyyy-MM-dd"); if (apsData.TakenDay != day) { apsData.TakenDay = day; apsData.TakenToday = 0; }
            WipeCheck();
        }
        void ApsStop() { foreach (var c in buildRoutines.Values) if (c != null) ServerMgr.Instance.StopCoroutine(c); }

        void LinkDoor(AptDoor d)
        {
            var list = new List<global::Door>();
            Vis.Entities(d.Pos, 1.5f, list);
            var e = list.Where(x => x != null && !x.IsDestroyed).OrderBy(x => (x.transform.position - d.Pos).sqrMagnitude).FirstOrDefault();
            if (e != null && e.net != null) { doorByNet[e.net.ID.Value] = d.Id; protectedNet.Add(e.net.ID.Value); doorEnt[d.Id] = e; DoorApply(d); }
        }

        // ---------- the sky room
        static string Grade(string tier) { return tier == "wood" ? "Wood" : tier == "metal" ? "Metal" : tier == "hqm" ? "TopTier" : "Stone"; }
        static BuildingGrade.Enum GradeEnum(string tier) { return tier == "wood" ? BuildingGrade.Enum.Wood : tier == "metal" ? BuildingGrade.Enum.Metal : tier == "hqm" ? BuildingGrade.Enum.TopTier : BuildingGrade.Enum.Stone; }
        const string PFloor = "assets/prefabs/building core/floor/floor.prefab", PFloorTri = "assets/prefabs/building core/floor.triangle/floor.triangle.prefab",
                     PWall = "assets/prefabs/building core/wall/wall.prefab", PFrame = "assets/prefabs/building core/wall.frame/wall.frame.prefab",
                     PGate = "assets/prefabs/building/wall.frame.cell/wall.frame.cell.gate.prefab", PDoorway = "assets/prefabs/building core/wall.doorway/wall.doorway.prefab",
                     PWindow = "assets/prefabs/building core/wall.window/wall.window.prefab", PStairs = "assets/prefabs/building core/stairs.u/block.stair.ushape.prefab";
        static string DoorPrefab(string tier) { return tier == "hqm" ? "assets/prefabs/building/door.hinged/door.hinged.toptier.prefab" : tier == "metal" ? "assets/prefabs/building/door.hinged/door.hinged.metal.prefab" : "assets/prefabs/building/door.hinged/door.hinged.wood.prefab"; }

        // past the map edge, off the north-west, north-east and south-east corners in turn (the south-west one is left alone):
        // each corner fills a grid 6 wide that grows outwards, so nobody on the map stands under an apartment
        Vector3 Origin(Apt a)
        {
            float half = TerrainMeta.Size.x > 0 ? TerrainMeta.Size.x / 2f : 2000f, s = cfg.SkySlot;
            int corner = a.Slot % 3, j = a.Slot / 3, col = j % 6, row = j / 6;
            float sx = corner == 0 ? -1f : 1f, sz = corner == 2 ? -1f : 1f;
            float x = sx > 0 ? half + 150f + col * s : -half - 150f - (col + 1) * s;
            float z = sz > 0 ? half + 150f + row * s : -half - 150f - (row + 1) * s;
            return new Vector3(x, cfg.SkyHeight, z);
        }
        Vector3 OldOrigin(Apt a)   // before 2026-12-18: one row along the south edge from the west
        {
            float half = TerrainMeta.Size.x > 0 ? TerrainMeta.Size.x / 2f : 2000f;
            int perRow = Math.Max(1, (int)((half * 2f - 200f) / cfg.SkySlot));
            return new Vector3(-half + 100f + (a.Slot % perRow) * cfg.SkySlot, cfg.SkyHeight, -half - 150f - (a.Slot / perRow) * cfg.SkySlot);
        }
        // an apartment built at the old spot moves (shell, pieces, furniture) to its corner spot
        void SkyMove(Apt a) { MoveRoom(a, OldOrigin(a), Origin(a)); a.SkyV = 2; }
        int FreeSlot() { var used = new HashSet<int>(apsData.Apts.Values.Select(x => x.Slot)); int s = 0; while (used.Contains(s)) s++; return s; }
        // ---------- the player's own floor plan: floor-1 squares (foundation pieces) draw the room, the one main door is its entrance
        static bool FootMode(IEnumerable<BPiece> ps) { return ps.Any(b => b.F == 1 && b.Piece == "foundation"); }
        static HashSet<int> FootSet(IEnumerable<BPiece> ps) { return new HashSet<int>(ps.Where(b => b.F == 1 && b.Piece == "foundation").Select(b => b.X * 10 + b.Y)); }
        static int StepX(int r) { return r == 90 ? 1 : r == 270 ? -1 : 0; }
        static int StepY(int r) { return r == 0 ? -1 : r == 180 ? 1 : 0; }   // grid row 1 is the north side
        // cell (x, y) of the menu grid -> centre in room space; edge r of a cell -> offset and wall yaw (same turns as the shell)
        static Vector3 CellLocal(int n, int x, int y) { return new Vector3(x * 3f + 1.5f, 0f, (n - 1 - y) * 3f + 1.5f); }
        static Vector3 EdgeOff(int r) { return r == 0 ? new Vector3(0f, 0f, 1.5f) : r == 90 ? new Vector3(1.5f, 0f, 0f) : r == 180 ? new Vector3(0f, 0f, -1.5f) : new Vector3(-1.5f, 0f, 0f); }
        static float EdgeYaw(int r) { return r == 0 ? 270f : r == 90 ? 0f : r == 180 ? 90f : 180f; }
        // the entrance: the player's main door (floor plan), else the middle of the south wall
        void Entrance(Apt a, out int x, out int y, out int r)
        {
            int n = SizeW(a.Size); var d = FootMode(a.Pieces) ? a.Pieces.FirstOrDefault(b => b.F == 1 && b.Piece == "maindoor") : null;
            if (d != null) { x = d.X; y = d.Y; r = d.Rot; return; }
            x = n / 2; y = n - 1; r = 180;
        }
        Vector3 InsideSpot(Apt a) { int x, y, r; Entrance(a, out x, out y, out r); var c = CellLocal(SizeW(a.Size), x, y) - EdgeOff(r) * 0.47f; return Origin(a) + c + new Vector3(0f, 0.3f, 0f); }
        // which grid cell a world spot is in (floor 1 only), or false
        bool CellAt(Apt a, Vector3 pos, out int x, out int y)
        {
            var q = pos - Origin(a); int n = SizeW(a.Size); x = Mathf.FloorToInt(q.x / 3f); y = n - 1 - Mathf.FloorToInt(q.z / 3f);
            return q.y < 3f && x >= 0 && y >= 0 && x < n && y < n;
        }
        // the squares kept clear inside the entrance: the airlock plus "airclear" squares straight in (no traps at the door)
        bool InEntranceZone(Vector3 pos, bool airlockOnly)
        {
            var a = AptAt(pos); int cx, cy, x, y, r; if (a == null || !CellAt(a, pos, out cx, out cy)) return false;
            Entrance(a, out x, out y, out r);
            int clear = airlockOnly ? 0 : Math.Max(0, RI(DoorOf(a), "airclear"));
            for (int i = 0; i <= clear; i++) if (cx == x - StepX(r) * i && cy == y - StepY(r) * i) return true;
            return false;
        }
        Apt AptAt(Vector3 pos)
        {
            if (pos.y < cfg.SkyHeight - 10f) return null;
            foreach (var a in apsData.Apts.Values)
            {
                var o = Origin(a); float w = SizeW(a.Size) * 3f;
                if (pos.x >= o.x - 2f && pos.x <= o.x + w + 2f && pos.z >= o.z - 2f && pos.z <= o.z + w + 2f && pos.y < o.y + SizeFloors(a.Size) * 3f + 6f) return a;
            }
            return null;
        }

        // the shell = floor squares, outer walls for each storey, roof, the entrance gate (south) and bought exits (north)
        class ShellPart { public string Key, Prefab, Tier; public Vector3 Pos; public float Yaw; public bool Block = true; }
        List<ShellPart> ShellParts(Apt a)
        {
            var parts = new List<ShellPart>(); var o = Origin(a); int n = SizeW(a.Size), h = SizeFloors(a.Size);
            var des = DesignOf(a) ?? designs.FirstOrDefault(x => x.Size == a.Size && x.Shown) ?? new Design();
            string wg = des.WallGrade, fg = des.FloorGrade; int gateX = n / 2;
            if (FootMode(a.Pieces)) return FootShell(a, o, n, h);
            for (int x = 0; x < n; x++) for (int z = 0; z < n; z++)
            {
                parts.Add(new ShellPart { Key = "f" + x + "_" + z, Prefab = PFloor, Tier = fg, Pos = o + new Vector3(x * 3f + 1.5f, 0f, z * 3f + 1.5f) });
                parts.Add(new ShellPart { Key = "r" + x + "_" + z + "_" + h, Prefab = PFloor, Tier = fg, Pos = o + new Vector3(x * 3f + 1.5f, h * 3f, z * 3f + 1.5f) });
            }
            for (int s = 0; s < h; s++)
                for (int i = 0; i < n; i++)
                {
                    float y = s * 3f; bool gate = s == 0 && i == gateX; bool exit = s == 0 && i < a.Exits && i != gateX;
                    parts.Add(new ShellPart { Key = "ws" + i + "_" + s, Prefab = gate ? PFrame : PWall, Tier = wg, Pos = o + new Vector3(i * 3f + 1.5f, y, 0f), Yaw = 90f });
                    parts.Add(new ShellPart { Key = "wn" + i + "_" + s + (exit ? "x" : ""), Prefab = exit ? PFrame : PWall, Tier = wg, Pos = o + new Vector3(i * 3f + 1.5f, y, n * 3f), Yaw = 270f });
                    parts.Add(new ShellPart { Key = "ww" + i + "_" + s, Prefab = PWall, Tier = wg, Pos = o + new Vector3(0f, y, i * 3f + 1.5f), Yaw = 180f });
                    parts.Add(new ShellPart { Key = "we" + i + "_" + s, Prefab = PWall, Tier = wg, Pos = o + new Vector3(n * 3f, y, i * 3f + 1.5f), Yaw = 0f });
                    if (gate) parts.Add(new ShellPart { Key = "gate", Prefab = PGate, Pos = o + new Vector3(i * 3f + 1.5f, y, 0f), Yaw = 90f, Block = false });
                    if (exit) parts.Add(new ShellPart { Key = "exit" + i, Prefab = PGate, Pos = o + new Vector3(i * 3f + 1.5f, y, n * 3f), Yaw = 270f, Block = false });
                    // behind the bars of a gate: a dark metal wall 0.22 m out, so you see a wall instead of the sky
                    if (gate) parts.Add(new ShellPart { Key = "dark", Prefab = PWall, Tier = "metal", Pos = o + new Vector3(i * 3f + 1.5f, y, -0.22f), Yaw = 90f });
                    if (exit) parts.Add(new ShellPart { Key = "dark" + i, Prefab = PWall, Tier = "metal", Pos = o + new Vector3(i * 3f + 1.5f, y, n * 3f + 0.22f), Yaw = 270f });
                }
            // the airlock (like the old APS): the square inside the gate gets walls on both sides and a second cell door
            // on its far side, open to everyone, so whoever comes in stands in a closed box first
            parts.Add(new ShellPart { Key = "air_w", Prefab = PWall, Tier = "metal", Pos = o + new Vector3(gateX * 3f, 0f, 1.5f), Yaw = 180f });
            parts.Add(new ShellPart { Key = "air_e", Prefab = PWall, Tier = "metal", Pos = o + new Vector3(gateX * 3f + 3f, 0f, 1.5f), Yaw = 0f });
            parts.Add(new ShellPart { Key = "air_f", Prefab = PFrame, Tier = "metal", Pos = o + new Vector3(gateX * 3f + 1.5f, 0f, 3f), Yaw = 270f });
            parts.Add(new ShellPart { Key = "air_door", Prefab = PGate, Pos = o + new Vector3(gateX * 3f + 1.5f, 0f, 3f), Yaw = 270f, Block = false });
            return parts;
        }
        // the room drawn by the player: a floor and a roof over each square, walls on every edge that faces out, for every storey;
        // the main door's edge gets the gate, its square becomes the airlock (side walls + a cell door on the far side)
        List<ShellPart> FootShell(Apt a, Vector3 o, int n, int h)
        {
            var parts = new List<ShellPart>(); var foot = a.Pieces.Where(b => b.F == 1 && b.Piece == "foundation").ToList(); var set = FootSet(a.Pieces);
            int ex, ey, er; Entrance(a, out ex, out ey, out er); bool hasDoor = a.Pieces.Any(b => b.F == 1 && b.Piece == "maindoor");
            if (!hasDoor && foot.Count > 0) { var s0 = foot.OrderByDescending(b => b.Y).ThenBy(b => Math.Abs(b.X - n / 2)).First(); ex = s0.X; ey = s0.Y; er = 180; }   // no door yet: south side of the southmost square
            foreach (var f in foot)
            {
                var c = o + CellLocal(n, f.X, f.Y); string g = f.Tier, z = (n - 1 - f.Y).ToString();
                parts.Add(new ShellPart { Key = "f" + f.X + "_" + z, Prefab = PFloor, Tier = g, Pos = c });
                parts.Add(new ShellPart { Key = "r" + f.X + "_" + z + "_" + h, Prefab = PFloor, Tier = g, Pos = c + new Vector3(0f, h * 3f, 0f) });
                foreach (var r in new[] { 0, 90, 180, 270 })
                {
                    if (set.Contains((f.X + StepX(r)) * 10 + f.Y + StepY(r)) && f.X + StepX(r) >= 0 && f.X + StepX(r) < n) continue;   // a square next door: no wall between
                    bool gate = f.X == ex && f.Y == ey && r == er;
                    for (int st = 0; st < h; st++)
                    {
                        var pos = c + EdgeOff(r) + new Vector3(0f, st * 3f, 0f); string k = "w" + f.X + "_" + f.Y + "_" + r + "_" + st;
                        parts.Add(new ShellPart { Key = gate && st == 0 ? "gf" : k, Prefab = gate && st == 0 ? PFrame : PWall, Tier = g, Pos = pos, Yaw = EdgeYaw(r) });
                    }
                    if (gate)
                    {
                        parts.Add(new ShellPart { Key = "gate", Prefab = PGate, Pos = c + EdgeOff(r), Yaw = EdgeYaw(r), Block = false });
                        parts.Add(new ShellPart { Key = "dark", Prefab = PWall, Tier = "metal", Pos = c + EdgeOff(r) * (1f + 0.22f / 1.5f), Yaw = EdgeYaw(r) });
                    }
                }
            }
            // the airlock: walls on both sides of the door's square, a cell door into the room on its far side
            var ac = o + CellLocal(n, ex, ey);
            foreach (var r in new[] { (er + 90) % 360, (er + 270) % 360 })
                if (set.Contains((ex + StepX(r)) * 10 + ey + StepY(r))) parts.Add(new ShellPart { Key = "air_" + r, Prefab = PWall, Tier = "metal", Pos = ac + EdgeOff(r), Yaw = EdgeYaw(r) });
            int ir = (er + 180) % 360;
            if (set.Contains((ex + StepX(ir)) * 10 + ey + StepY(ir)))
            {
                parts.Add(new ShellPart { Key = "air_f", Prefab = PFrame, Tier = "metal", Pos = ac + EdgeOff(ir), Yaw = EdgeYaw(ir) });
                parts.Add(new ShellPart { Key = "air_door", Prefab = PGate, Pos = ac + EdgeOff(ir), Yaw = EdgeYaw(ir), Block = false });
            }
            return parts;
        }
        // floor-plan pieces are the shell: point them at the shell's entities (hammer upgrades, removal)
        void LinkFoot(Apt a)
        {
            if (!FootMode(a.Pieces)) return; int n = SizeW(a.Size); ulong net;
            foreach (var b in a.Pieces.Where(b => b.F == 1 && (b.Piece == "foundation" || b.Piece == "maindoor")))
                if (a.Shell.TryGetValue(b.Piece == "maindoor" ? "gf" : "f" + b.X + "_" + (n - 1 - b.Y), out net)) b.Net = net;
        }
        static bool ShellPiece(Apt a, BPiece b) { return b.F == 1 && (b.Piece == "foundation" || b.Piece == "maindoor") && FootMode(a.Pieces); }
        // nothing may be placed in the airlock (so no trap waits at the door)
        bool InAirlock(Vector3 pos) { return InEntranceZone(pos, true); }

        readonly Dictionary<int, Coroutine> buildRoutines = new Dictionary<int, Coroutine>();
        // spawns what is missing and removes what no longer belongs (an upgrade keeps the floor under the furniture)
        void BuildShell(Apt a, BasePlayer moveIn)
        {
            Coroutine c; if (buildRoutines.TryGetValue(a.Id, out c) && c != null) ServerMgr.Instance.StopCoroutine(c);
            buildRoutines[a.Id] = ServerMgr.Instance.StartCoroutine(BuildRoutine(a, moveIn));
        }
        IEnumerator BuildRoutine(Apt a, BasePlayer moveIn)
        {
            if (a.BuildingId == 0) a.BuildingId = BuildingManager.server.NewBuildingID();
            var want = ShellParts(a); var wantKeys = new HashSet<string>(want.Select(x => x.Key));
            foreach (var k in a.Shell.Keys.ToList())
            {
                if (wantKeys.Contains(k) && BaseNetworkable.serverEntities.Find(new NetworkableId(a.Shell[k])) != null) continue;
                KillNet(a.Shell[k]); a.Shell.Remove(k);
            }
            int i = 0;
            foreach (var sp in want)
            {
                if (unloading) yield break;
                if (a.Shell.ContainsKey(sp.Key)) continue;
                var e = sp.Block ? SpawnBlock(sp.Prefab, sp.Pos, Quaternion.Euler(0f, sp.Yaw, 0f), a.BuildingId, GradeEnum(sp.Tier)) : SpawnThing(sp.Prefab, sp.Pos, Quaternion.Euler(0f, sp.Yaw, 0f), a.BuildingId);
                if (e != null && e.net != null) { a.Shell[sp.Key] = e.net.ID.Value; protectedNet.Add(e.net.ID.Value); }
                if (++i % 12 == 0) yield return CoroutineEx.waitForSeconds(0.1f);
            }
            ulong gate; a.ExitGates.Clear();
            if (a.Shell.TryGetValue("gate", out gate)) { a.Gate = gate; gateByNet[gate] = a.Id; }
            foreach (var kv in a.Shell.Where(x => x.Key.StartsWith("exit"))) { a.ExitGates.Add(kv.Value); gateByNet[kv.Value] = a.Id; }
            LinkFoot(a);
            buildRoutines.Remove(a.Id);
            AutoZonesFor(a);
            if (moveIn != null && moveIn.IsConnected && !moveIn.IsDead()) { Teleport(moveIn, InsideSpot(a)); if (a.Staging) Msg(moveIn, "Design room ready."); else Msg(moveIn, "Welcome home: " + DoorOf(a).Label + ". The gate takes you back to the street. /myapt manages it."); }
        }
        BaseEntity SpawnBlock(string prefab, Vector3 pos, Quaternion rot, uint buildingId, BuildingGrade.Enum grade)
        {
            var e = GameManager.server.CreateEntity(prefab, pos, rot, true);
            var block = e as BuildingBlock;
            if (block == null) { if (e != null) e.Kill(); return null; }
            block.blockDefinition = PrefabAttribute.server.Find<Construction>(block.prefabID);
            block.AttachToBuilding(buildingId);
            block.grounded = true; block.OwnerID = 0; block.enableSaving = true;
            block.Spawn();
            block.SetGrade(grade); block.SetHealthToMax(); block.SendNetworkUpdate();
            return block;
        }
        BaseEntity SpawnThing(string prefab, Vector3 pos, Quaternion rot, uint buildingId)
        {
            var e = GameManager.server.CreateEntity(prefab, pos, rot, true);
            if (e == null) { PrintWarning("Rust has no prefab " + prefab); return null; }
            e.OwnerID = 0;
            var de = e as DecayEntity; if (de != null) de.AttachToBuilding(buildingId);
            var se = e as StabilityEntity; if (se != null) se.grounded = true;
            e.Spawn();
            return e;
        }
        static void KillNet(ulong net) { var e = BaseNetworkable.serverEntities.Find(new NetworkableId(net)) as BaseEntity; if (e != null && !e.IsDestroyed) e.Kill(); }
        static void KillPiece(BPiece b) { KillNet(b.Net); KillNet(b.Net2); KillNet(b.Net3); KillNet(b.Net4); }

        // everything inside the room that is not the shell (furniture, boxes, dropped items)
        List<BaseEntity> ThingsIn(Apt a)
        {
            var o = Origin(a); float w = SizeW(a.Size) * 3f, hgt = SizeFloors(a.Size) * 3f;
            var list = new List<BaseEntity>();
            Vis.Entities(o + new Vector3(w / 2f, hgt / 2f, w / 2f), w * 0.75f + hgt, list);
            var shell = new HashSet<ulong>(a.Shell.Values);
            return list.Where(e => e != null && !e.IsDestroyed && !(e is BasePlayer) && e.net != null && !shell.Contains(e.net.ID.Value) && AptAt(e.transform.position) == a).Distinct().ToList();
        }
        // items of everything inside go to a locker for LockerDays; then the room is removed
        void ClearRoom(Apt a, bool locker)
        {
            var lk = new Locker { Owner = a.Owner, Until = Now() + cfg.LockerDays * 86400L, From = DoorOf(a).Label };
            foreach (var e in ThingsIn(a))
            {
                if (locker) CollectInto(e, lk.Items);
                e.Kill();
            }
            if (locker && lk.Items.Count > 0) apsData.Lockers.Add(lk);
            foreach (var n in a.Shell.Values) { KillNet(n); protectedNet.Remove(n); gateByNet.Remove(n); }
            foreach (var bp in a.Pieces) { KillPiece(bp); }
            a.Shell.Clear(); a.Pieces.Clear(); a.ExitGates.Clear(); a.Gate = 0;
        }
        static void CollectInto(BaseEntity e, List<string> items)
        {
            var sc = e as StorageContainer; if (sc != null && sc.inventory != null) foreach (var it in sc.inventory.itemList.ToList()) items.Add(it.info.shortname + ":" + it.amount + ":" + it.skin);
            var dc = e as DroppedItemContainer; if (dc != null && dc.inventory != null) foreach (var it in dc.inventory.itemList.ToList()) items.Add(it.info.shortname + ":" + it.amount + ":" + it.skin);
            var di = e as DroppedItem; if (di != null && di.item != null) items.Add(di.item.info.shortname + ":" + di.item.amount + ":" + di.item.skin);
            var ce = e as BaseCombatEntity; if (ce != null && !(e is BuildingBlock) && ce.pickup.itemTarget != null) items.Add(ce.pickup.itemTarget.shortname + ":1:" + e.skinID);
        }

        // ---------- doors and gates
        void OnDoorOpened(global::Door door, BasePlayer p)
        {
            if (door == null || door.net == null || !Real(p)) return;
            int doorId, aptId; var net = door.net.ID.Value;
            if (gateByNet.TryGetValue(net, out aptId))
            {
                door.SetOpen(false);
                Apt a; if (!apsData.Apts.TryGetValue(aptId, out a)) return;
                if (net != a.Gate && !CanEnter(a, p.userID)) { Msg(p, "Emergency exit: renter and keys only."); return; }
                Teleport(p, DoorOf(a).Exit);
                return;
            }
            if (!doorByNet.TryGetValue(net, out doorId)) return;
            AptDoor d; if (!apsData.Doors.TryGetValue(doorId, out d)) return;
            if (d.Cat != "apartment") { DoorOpenedOther(p, door, d); return; }
            door.SetOpen(false);
            if (RB(d, "combat") && InCombat(p) && !IsAdmin(p)) { Msg(p, "You're in a fight. Not now."); return; }
            if (!d.Enabled || d.NpcHome) { Msg(p, d.NpcHome ? "Somebody lives here. No answer." : "This door is closed for now."); return; }
            var apt = AptOfDoor(d);
            if (apt == null) { AV(p).Door = d.Id; Open(p, "aps_rent"); return; }
            if (!CanEnter(apt, p.userID))
            {
                Msg(p, d.Label + " is rented by " + apt.OwnerName + ". Know the ally PIN? /aps knock " + d.Id + " <pin>");
                var owner = BasePlayer.FindByID(apt.Owner); if (owner != null) Msg(owner, p.displayName + " knocked on your door.");
                Interface.CallHook("OnBcDoorTried", p, door, false);
                ReportCrime(p, "act.trespass.try_locked_door");
                return;
            }
            if (InCombat(p)) { Msg(p, "You're in a fight. Not now."); return; }
            if (apt.Shell.Count == 0 || buildRoutines.ContainsKey(apt.Id)) { Msg(p, "Your room is still being set up. One moment."); if (!buildRoutines.ContainsKey(apt.Id)) BuildShell(apt, p); return; }
            Interface.CallHook("OnBcAptDoorOpened", p, d.Id.ToString());
            AirlockOpened(d.Id);
            if (apt.Owner != p.userID) AptLog(apt, p.displayName + " came in");
            Teleport(p, InsideSpot(apt));
        }

        // the room, its gates and the street doors take no damage
        object ApsDamage(BaseCombatEntity ent, HitInfo info)
        {
            if (ent.net != null && protectedNet.Contains(ent.net.ID.Value)) return true;
            // the airlock is a safe zone (door rule "airsafe"): nobody in it gets hurt, nobody in it hurts anyone
            var vp = ent as BasePlayer; var ap = info.InitiatorPlayer;
            if (vp != null && ap != null && ent.transform.position.y > cfg.SkyHeight - 10f)
            {
                var at = InAirlock(vp.transform.position) ? AptAt(vp.transform.position) : InAirlock(ap.transform.position) ? AptAt(ap.transform.position) : null;
                if (at != null && RB(DoorOf(at), "airsafe")) return true;
            }
            return null;
        }

        // ---------- look at a free door: the rent prompt
        readonly Dictionary<ulong, int> promptDoor = new Dictionary<ulong, int>();
        void ApsLook(BasePlayer p)
        {
            int shown; promptDoor.TryGetValue(p.userID, out shown);
            AptDoor near = null; var pos = p.transform.position;
            foreach (var d in apsData.Doors.Values) if (d.Cat == "apartment" && d.Enabled && !d.NpcHome && RB(d, "prompt") && (d.Pos - pos).sqrMagnitude < 16f) { near = d; break; }
            AptDoor look = null;
            if (near != null && !AnyMenu(p))
            {
                var e = LookAt(p, 3.5f) as global::Door; int id;
                if (e != null && e.net != null && doorByNet.TryGetValue(e.net.ID.Value, out id) && apsData.Doors.ContainsKey(id) && apsData.Doors[id].Apt == 0 && apsData.Doors[id].Enabled && !apsData.Doors[id].NpcHome && RB(apsData.Doors[id], "prompt")) look = apsData.Doors[id];
            }
            if (look != null && shown != look.Id) { promptDoor[p.userID] = look.Id; AV(p).Door = look.Id; Open(p, "aps_prompt"); }
            else if (look == null && shown != 0) { promptDoor.Remove(p.userID); Close(p, "aps_prompt"); }
        }
        bool ApsUse(BasePlayer p)
        {
            int id; if (!promptDoor.TryGetValue(p.userID, out id)) return AaTryEnter(p) || AaTryPick(p);
            AV(p).Door = id; promptDoor.Remove(p.userID); Close(p, "aps_prompt"); Open(p, "aps_rent"); return true;
        }

        // ---------- rent clock
        void ApsTick5()
        {
            foreach (var p in BasePlayer.activePlayerList)
            {
                var a = AptOf(p.userID); if (a == null) continue;
                var left = a.PaidUntil - Now();
                if (left < cfg.WarnHours * 3600 && Now() - a.LastWarn > 7200) { a.LastWarn = Now(); Popup(p, "aps_evict_warning", 10f); }
            }
        }
        void ApsTick60()
        {
            BizTick60();
            var now = Now();
            foreach (var a in apsData.Apts.Values.ToList())
            {
                if (cfg.RentFreeze) { if (a.Overdue > 0) a.Overdue += 60; else a.PaidUntil += 60; continue; }   // CITY tab: time stands still
                if (a.PaidUntil < now && a.Overdue == 0)
                {
                    a.Overdue = now; a.Late++; AptLog(a, "Rent ran out");
                    var p = BasePlayer.FindByID(a.Owner); if (p != null) { Msg(p, "Your rent ran out. Pay within " + cfg.GraceHours + " h or you are evicted."); Popup(p, "aps_evict_warning", 10f); a.LastWarn = 0; }
                    Log("aps", DoorOf(a).Label + " rent overdue (" + a.OwnerName + ")");
                }
                if (cfg.AutoEvict && a.Overdue > 0 && now - a.Overdue > cfg.GraceHours * 3600L) Evict(a, "rent not paid");
            }
            foreach (var d in apsData.Doors.Values) if (d.ReservedFor != 0 && d.ReservedUntil < now) { d.ReservedFor = 0; NextInLine(d); }
            apsData.Lockers.RemoveAll(l => l.Until < now);
        }

        void Evict(Apt a, string why)
        {
            var d = DoorOf(a);
            foreach (var x in BasePlayer.activePlayerList.Where(x => AptAt(x.transform.position) == a).ToList()) Teleport(x, d.Exit);
            ClearRoom(a, true);
            apsData.Apts.Remove(a.Id); d.Apt = 0;
            RemoveAutoZones(a);
            var p = BasePlayer.FindByID(a.Owner);
            if (p != null) Msg(p, "You lost " + d.Label + " (" + why + "). Your things are in a locker for " + cfg.LockerDays + " days: /aps locker");
            Log("aps", d.Label + " evicted: " + a.OwnerName + " (" + why + ")");
            NextInLine(d);
        }
        void NextInLine(AptDoor d)
        {
            while (d.Wait.Count > 0)
            {
                var id = d.Wait[0]; d.Wait.RemoveAt(0);
                var p = BasePlayer.FindByID(id); if (p == null || AptOf(id) != null) continue;
                d.ReservedFor = id; d.ReservedUntil = Now() + 1800;
                Msg(p, d.Label + " is free and held for you for 30 min. /aps to rent it.");
                return;
            }
        }

        // ---------- commands
        void CmdAps(BasePlayer p, string[] a)
        {
            var v = AV(p); var me = AptOf(p.userID); AptDoor d;
            switch (Arg(a, 0))
            {
                case "": v.Page = 0; Open(p, "aps_browse"); return;
                case "design": if (IsAdmin(p)) VenueDesignCmd(p, Arg(a, 1)); else Msg(p, "Admins only."); return;
                case "filter": v.Filter = Arg(a, 1, "all"); v.Page = 0; Refresh(p, "aps_browse"); return;
                case "search": v.Search = Rest(a, 1); v.Page = 0; Refresh(p, "aps_browse"); return;
                case "page": v.Page += Arg(a, 1) == "prev" ? -1 : 1; Refresh(p, "aps_browse"); return;
                case "details": if (apsData.Doors.ContainsKey(ArgInt(a, 1))) { v.Door = ArgInt(a, 1); Open(p, "aps_details"); } return;
                case "open": if (apsData.Doors.ContainsKey(ArgInt(a, 1))) { v.Door = ArgInt(a, 1); v.Days = 1; Open(p, "aps_rent"); } return;
                case "rentdays": v.Door = ArgInt(a, 1, v.Door); v.Days = Mathf.Clamp(ArgInt(a, 2, 1), 1, cfg.MaxDaysAhead); Refresh(p, "aps_rent"); return;
                case "rent": Rent(p, ArgInt(a, 1, v.Door)); return;
                case "plan": RentPlan(p, ArgInt(a, 1, v.Door)); return;
                case "waitlist":
                    if (!apsData.Doors.TryGetValue(ArgInt(a, 1), out d)) return;
                    if (!RB(d, "waitlist") && !d.Wait.Contains(p.userID)) { Msg(p, d.Label + " has no waitlist."); return; }
                    if (d.Wait.Contains(p.userID)) { d.Wait.Remove(p.userID); Msg(p, "Left the waitlist for " + d.Label + "."); }
                    else if (d.Wait.Count >= 5) Msg(p, "The waitlist for " + d.Label + " is full (5).");
                    else { d.Wait.Add(p.userID); Msg(p, "You're #" + d.Wait.Count + " in line for " + d.Label + ". We'll tell you when it frees up."); }
                    Refresh(p, "aps_browse"); return;
                case "mark":
                    if (!apsData.Doors.TryGetValue(ArgInt(a, 1, v.Door), out d)) return;
                    MarkerShow(p, d.Pos, "goal", 300f); Msg(p, d.Label + " is marked for 5 minutes (" + (int)Dist(p.transform.position, d.Pos) + " m away)."); return;
                case "knock":
                {
                    if (!apsData.Doors.TryGetValue(ArgInt(a, 1), out d)) return; var apt = AptOfDoor(d);
                    if (apt == null || apt.Pin == "" || Arg(a, 2) != apt.Pin) { Msg(p, "Wrong PIN."); ReportCrime(p, "act.trespass.code_guess"); return; }
                    if (Dist(p.transform.position, d.Pos) > 5f) { Msg(p, "Stand at the door."); return; }
                    HashSet<ulong> g; if (!pinGuests.TryGetValue(apt.Id, out g)) pinGuests[apt.Id] = g = new HashSet<ulong>(); g.Add(p.userID);
                    AptLog(apt, p.displayName + " used the ally PIN"); Msg(p, "PIN accepted. Open the door to go in."); return;
                }
                case "locker":
                {
                    var mine = apsData.Lockers.Where(l => l.Owner == p.userID).ToList();
                    if (mine.Count == 0) { Msg(p, "Your locker is empty."); return; }
                    foreach (var l in mine) { foreach (var s in l.Items) { var x = s.Split(':'); ulong sk; ulong.TryParse(x.Length > 2 ? x[2] : "0", out sk); Give(p, x[0], int.Parse(x[1]), sk); } apsData.Lockers.Remove(l); }
                    Msg(p, "You collected your things from the storage locker."); return;
                }
                case "admin": if (!IsAdmin(p)) return; if (a.Length > 1) ApsAdmin(p, a.Skip(1).ToArray()); else AaOpen(p); return;
                case "select": if (IsAdmin(p)) CmdDoorSelect(p, a.Skip(1).ToArray()); return;
                case "doors": if (IsAdmin(p)) DoorsDraw(p); return;
            }
            // everything below needs an apartment
            if (me == null) { Msg(p, "You have no apartment yet. Here are the free ones."); AV(p).Page = 0; Open(p, "aps_browse"); return; }
            switch (Arg(a, 0))
            {
                case "pay":
                {
                    int rent = RentFor(me, p); long max = Now() + cfg.MaxDaysAhead * 86400L; long from = me.Overdue > 0 ? me.PaidUntil : Math.Max(me.PaidUntil, Now());   // late days are paid too, not forgiven
                    int days = Arg(a, 1) == "max" ? (int)((max - from) / 86400) : ArgInt(a, 1, 1);
                    days = Math.Min(days, (int)((max - from) / 86400));
                    if (days <= 0) { Msg(p, "You can pay at most " + cfg.MaxDaysAhead + " days ahead."); return; }
                    if (!TakeCash(p, (long)rent * days, "rent")) { Msg(p, "Not enough cash: " + days + " day(s) cost " + Money((long)rent * days) + "."); return; }
                    me.PaidUntil = from + days * 86400L; if (me.PaidUntil > Now()) me.Overdue = 0; me.TotalPaid += (long)rent * days; RentPaid(p.userID, p.displayName, (long)rent * days);
                    AptLog(me, "Paid rent  +" + days + " day" + (days > 1 ? "s" : "") + "|-" + Money((long)rent * days));
                    Msg(p, me.Overdue > 0 ? "Paid " + days + " day(s), but you are still behind until " + Date(me.PaidUntil) + ". Pay more to stop the eviction." : "Paid " + days + " day(s). Rent runs until " + Date(me.PaidUntil) + ".");
                    Close(p, "aps_evict_warning"); Refresh(p, "aps_mine"); return;
                }
                case "home":
                {
                    var door = DoorOf(me);
                    if (D(p).Stars >= 2) { Msg(p, "Not with the guards after you."); return; }
                    if (IsJailed(p.userID)) { Msg(p, "Not from a jail cell."); return; }
                    if (InCombat(p)) { Msg(p, "You're in a fight. Not now."); return; }
                    if (!IsVip(p) && Dist(p.transform.position, door.Pos) > 10f) { MarkerShow(p, door.Pos, "goal", 300f); Msg(p, "Your door is marked (" + (int)Dist(p.transform.position, door.Pos) + " m). Walk there and open it. VIPs can go home from anywhere."); CloseTop(p); return; }
                    CloseTop(p); Teleport(p, InsideSpot(me)); return;
                }
                case "pin":
                {
                    if (!RB(DoorOf(me), "pin")) { Msg(p, "This building doesn't allow ally PINs."); return; }
                    me.Pin = UnityEngine.Random.Range(1000, 9999).ToString(); pinGuests.Remove(me.Id);
                    AptLog(me, "New ally PIN set"); Msg(p, "Ally PIN: <color=#f5c518>" + me.Pin + "</color>. Friends use /aps knock " + me.Door + " " + me.Pin + " at your door. Old PIN guests lost access."); return;
                }
                case "key":
                    if (Arg(a, 1) == "add")
                    {
                        var t = FindOnline(Rest(a, 2));
                        if (t == null || t == p) { Msg(p, "Type an online player's name in the box, then press Enter or GIVE KEY."); return; }
                        if (me.Keys.Count >= RI(DoorOf(me), "keys")) { Msg(p, "At most " + RI(DoorOf(me), "keys") + " keys here."); return; }
                        me.Keys[t.userID] = Now(); me.KeysTaken.Remove(t.userID); AptLog(me, "Key given to " + t.displayName);
                        Msg(p, t.displayName + " has a key now."); Msg(t, p.displayName + " gave you a key to " + DoorOf(me).Label + ".");
                    }
                    else if (Arg(a, 1) == "toggle")
                    {
                        ulong id; if (!ulong.TryParse(Arg(a, 2), out id)) return;
                        if (me.Keys.Remove(id)) { me.KeysTaken[id] = Now(); AptLog(me, "Key taken from " + NameOf(id)); Msg(p, "Took the key from " + NameOf(id) + ". The lock is changed."); }
                        else if (me.KeysTaken.ContainsKey(id) && me.Keys.Count < RI(DoorOf(me), "keys")) { me.KeysTaken.Remove(id); me.Keys[id] = Now(); AptLog(me, "Key given to " + NameOf(id)); }
                    }
                    Refresh(p, "aps_keys"); return;
                case "party": if (!RB(DoorOf(me), "party")) { Msg(p, "This building needs keys for everyone."); return; } me.Party = !me.Party; Msg(p, me.Party ? "Team members can walk in." : "Team members need a key now."); Refresh(p, "aps_keys"); return;
                case "upgrade":
                {
                    var to = Arg(a, 1); if (!SizeOrder.Contains(to) || to == me.Size) return;
                    if (!RB(DoorOf(me), "upgrades")) { Msg(p, "This building doesn't allow layout changes."); return; }
                    var door = DoorOf(me);
                    if (to == "large" && door.Type != "vip" && !IsVip(p)) { Msg(p, "The penthouse layout is for VIP doors or VIP players."); return; }
                    // a bigger layout costs the rent difference for the days already paid (a smaller one refunds nothing)
                    var oldR = RentFor(me, p); var keep = me.Size; me.Size = to; var newR = RentFor(me, p); me.Size = keep;
                    long extra = (long)(newR - oldR) * Math.Max(0, me.PaidUntil - Now()) / 86400;
                    if (extra > 0) { if (!TakeCash(p, extra, "layout change")) { Msg(p, "The bigger layout costs " + Money(extra) + " for the days you already paid."); return; } me.TotalPaid += extra; RentPaid(p.userID, p.displayName, extra); AptLog(me, "Layout difference|-" + Money(extra)); }
                    var old = me.Size; me.Size = to;
                    foreach (var bp in me.Pieces.Where(x => x.X >= SizeW(to) || x.Y >= SizeW(to) || x.F > SizeFloors(to)).ToList()) { KillPiece(bp); me.Pieces.Remove(bp); }
                    if (SizeW(to) < SizeW(old)) foreach (var e in ThingsIn(me).Where(e => { var q = e.transform.position - Origin(me); return q.x > SizeW(to) * 3f || q.z > SizeW(to) * 3f; })) { var lk = new Locker { Owner = me.Owner, Until = Now() + cfg.LockerDays * 86400L }; CollectInto(e, lk.Items); if (lk.Items.Count > 0) apsData.Lockers.Add(lk); e.Kill(); }
                    BuildShell(me, null);
                    AptLog(me, "Layout changed to " + SizeName(to));
                    Msg(p, "Layout is now " + SizeName(to) + " (" + SizeW(to) + "x" + SizeW(to) + ", " + SizeFloors(to) + " floor" + (SizeFloors(to) > 1 ? "s" : "") + "). Rent from the next payment: " + Money(RentFor(me, p)) + "/day.");
                    Refresh(p, "aps_upgrade"); return;
                }
                case "exit":
                    if (!RB(DoorOf(me), "exits")) { Msg(p, "This building doesn't allow emergency exits."); return; }
                    if (me.Exits >= cfg.MaxExits) { Msg(p, "You already have " + me.Exits + " emergency exits."); return; }
                    me.Exits++; BuildShell(me, null); AptLog(me, "Emergency exit added");
                    Msg(p, "Emergency exit added on the back wall. Rent +" + Money(IsVip(p) ? 0 : cfg.ExitRentPerDay) + "/day."); Refresh(p, "aps_upgrade"); return;
                case "furnish":
                {
                    if (me.Furnished) { Msg(p, "Already furnished."); return; }
                    if (!RB(DoorOf(me), "furnish")) { Msg(p, "No furnishing service in this building."); return; }
                    if (!TakeCash(p, cfg.FurnishPrice, "furnish")) { Msg(p, "Furnishing costs " + Money(cfg.FurnishPrice) + "."); return; }
                    me.Furnished = true; var o = Origin(me); int n = SizeW(me.Size);
                    var stuff = new[] { new KeyValuePair<string, Vector3>("bed", new Vector3(1.5f, 0.1f, n * 3f - 1.5f)), new KeyValuePair<string, Vector3>("box.wooden.large", new Vector3(n * 3f - 1f, 0.1f, n * 3f - 1f)),
                                        new KeyValuePair<string, Vector3>("table", new Vector3(n * 1.5f, 0.1f, n * 1.5f)), new KeyValuePair<string, Vector3>("lantern", new Vector3(n * 1.5f + 0.5f, 0.85f, n * 1.5f)) };
                    foreach (var s in stuff)
                    {
                        var def = ItemManager.FindItemDefinition(s.Key); var dep = def != null ? def.GetComponent<ItemModDeployable>() : null;
                        if (dep == null) continue;
                        var e = GameManager.server.CreateEntity(dep.entityPrefab.resourcePath, o + s.Value, Quaternion.identity, true);
                        if (e == null) continue; e.OwnerID = p.userID; e.Spawn();
                    }
                    AptLog(me, "Furnished|-" + Money(cfg.FurnishPrice)); Msg(p, "Furniture delivered: bed, large box, table and lantern."); Refresh(p, "aps_upgrade"); return;
                }
                case "leave":
                    if (Arg(a, 1) != "confirm") { Open(p, "aps_leave"); return; }
                    {
                        long refund = Refund(me); var door = DoorOf(me);
                        foreach (var x in BasePlayer.activePlayerList.Where(x => AptAt(x.transform.position) == me).ToList()) Teleport(x, door.Exit);
                        ClearRoom(me, true); RemoveAutoZones(me);
                        apsData.Apts.Remove(me.Id); door.Apt = 0;
                        GiveCash(p, refund, "rent refund");
                        Msg(p, "You gave back " + door.Label + ". Refund: " + Money(refund) + ". Anything left inside is in your locker: /aps locker");
                        Log("aps", p.displayName + " gave back " + door.Label);
                        NextInLine(door); CloseTop(p); return;
                    }
            }
        }
        long Refund(Apt a) { return Math.Min(a.TotalPaid, Math.Max(0, (a.PaidUntil - Now()) / 86400) * RentFor(a) + (a.Overdue > 0 ? 0 : a.Deposit)); }   // never more than was paid (happy hour / price changes)
        void TakenToday(long n) { var day = DateTime.Now.ToString("yyyy-MM-dd"); if (apsData.TakenDay != day) { apsData.TakenDay = day; apsData.TakenToday = 0; } apsData.TakenToday += n; }

        void Rent(BasePlayer p, int doorId)
        {
            AptDoor d; if (!apsData.Doors.TryGetValue(doorId, out d)) { Msg(p, "Pick an apartment first."); return; }
            var v = AV(p);
            if (!d.Enabled || d.NpcHome) { Msg(p, "This one isn't for rent."); return; }
            if (d.Apt != 0) { Msg(p, d.Label + " is already rented."); return; }
            if (AptOf(p.userID) != null) { Msg(p, "You already rent a place. Give it back first."); Open(p, "aps_mine"); return; }
            if (d.ReservedFor != 0 && d.ReservedFor != p.userID && d.ReservedUntil > Now()) { Msg(p, d.Label + " is held for someone on the waitlist for " + Dur(d.ReservedUntil - Now()) + "."); return; }
            if (d.Cat != "apartment") { Msg(p, "That door isn't an apartment."); return; }
            if ((d.Type == "vip" || RB(d, "vip")) && !IsVip(p)) { Msg(p, "VIP doors need VIP."); return; }
            if (IsJailed(p.userID)) { Msg(p, "Not from a jail cell."); return; }
            var a = new Apt { Id = apsData.NextApt, Door = d.Id, Owner = p.userID, OwnerName = p.displayName, Size = DefaultSize(d.Type), Since = Now(), Slot = FreeSlot() };
            var plan = RentSession(p, d); long design = plan != null ? PlanCost(plan) : 0;
            int rent = RentFor(a, p); long total = (long)rent * v.Days + rent + design;
            if (!TakeCash(p, total, "rent " + d.Label)) { Msg(p, "Not enough cash: you need " + Money(total) + ", you have " + Money(D(p).Cash) + "."); Refresh(p, "aps_rent"); return; }
            apsData.NextApt++;
            a.PaidUntil = Now() + v.Days * 86400L; a.Deposit = rent; a.TotalPaid = total; RentPaid(p.userID, p.displayName, total);
            apsData.Apts[a.Id] = a; d.Apt = a.Id; d.Renters++; d.ReservedFor = 0; d.Wait.Remove(p.userID);
            // the planned design (base layout minus what they took out, plus what they added), else the default layout
            if (plan != null) { a.Pieces.AddRange(plan.Virtual.Pieces.Where(x => !plan.Remove.Contains(x)).Select(x => new BPiece { X = x.X, Y = x.Y, F = x.F, Rot = x.Rot, Piece = x.Piece, Tier = x.Tier })); a.Pieces.AddRange(plan.Plan); builds.Remove(p.userID); }
            else foreach (var bp in (designs.FirstOrDefault(x => x.Size == a.Size && x.Shown) ?? new Design()).Plan) a.Pieces.Add(new BPiece { X = bp.X, Y = bp.Y, F = bp.F, Rot = bp.Rot, Piece = bp.Piece, Tier = bp.Tier });
            AptLog(a, "Rented, deposit held" + (design > 0 ? " + design" : "") + "|-" + Money(total));
            CloseTop(p);
            Msg(p, "Paid " + v.Days + " day(s) + deposit" + (design > 0 ? " + your design" : "") + " (" + Money(total) + "). Building " + d.Label + " now: you'll be taken in when it's ready.");
            RentBuildThenEnter(p, a);
            Log("aps", p.displayName + " rented " + d.Label);
            Interface.CallHook("OnBcAptRented", p, d.Id.ToString());
            QuestEvent(p, "RENT", "", 1);
        }
        long DownPayment(BasePlayer p, Apt a) { int r = RentFor(a, p); return (long)r * AV(p).Days + r; }
        // the editor session planning this door before renting (null = none, or saved for another door)
        BuildSession RentSession(BasePlayer p, AptDoor d) { var s = BuildSessionOf(p.userID); return s != null && s.Virtual != null && s.Virtual.Door == d.Id && s.Saved ? s : null; }
        // RENT in the rent window: first design the room in the editor (base layout free, extras paid at rent), then SAVE DESIGN brings them back
        void RentPlan(BasePlayer p, int doorId)
        {
            AptDoor d; if (!apsData.Doors.TryGetValue(doorId, out d) || d.Apt != 0 || d.Cat != "apartment") { Msg(p, "That door can't be rented now."); return; }
            if (AptOf(p.userID) != null) { Msg(p, "You already rent a place."); Open(p, "aps_mine"); return; }
            var s = BuildSessionOf(p.userID);
            if (s == null || s.Virtual == null || s.Virtual.Door != d.Id)
            {
                var size = DefaultSize(d.Type); var va = new Apt { Door = d.Id, Size = size, Owner = p.userID, OwnerName = p.displayName };
                builds[p.userID] = s = new BuildSession { Virtual = va, Hint = "Draw your room: lay squares on floor 1, then put the door + airlock on an outside edge." };
            }
            AV(p).Door = d.Id; Close(p, "aps_rent"); Open(p, "build_editor");
        }
        // wait for the shell and the pieces, then take the renter in (wherever they are, if online)
        void RentBuildThenEnter(BasePlayer p, Apt a)
        {
            BuildShell(a, null); int tries = 0; Timer t = null;
            t = timer.Every(1f, () =>
            {
                if (!apsData.Apts.ContainsKey(a.Id) || ++tries > 120) { t.Destroy(); return; }
                if (buildRoutines.ContainsKey(a.Id)) return;
                t.Destroy();
                var todo = a.Pieces.Where(x => x.Net == 0).ToList(); if (todo.Count > 0) SpawnPieces(a, todo);
                timer.Once(1f + todo.Count * 0.01f, () =>
                {
                    if (p == null || !p.IsConnected || p.IsDead() || !apsData.Apts.ContainsKey(a.Id)) return;
                    Teleport(p, InsideSpot(a)); Msg(p, "Welcome home: " + DoorOf(a).Label + ". The gate takes you back to the street."); Open(p, "aps_mine");
                });
            });
        }

        // ---------- fillers
        AptDoor SelDoor(BasePlayer p) { AptDoor d; return apsData.Doors.TryGetValue(AV(p).Door, out d) ? d : apsData.Doors.Values.FirstOrDefault(x => x.Apt == 0 && x.Enabled && !x.NpcHome); }
        string Status(AptDoor d) { if (!d.Enabled) return "DISABLED"; if (d.NpcHome) return "NPC HOME"; var a = AptOfDoor(d); if (a == null) return d.Type == "vip" ? "VIP" : "FREE"; if (buildRoutines.ContainsKey(a.Id)) return "BUILDING"; return a.Overdue > 0 ? "OVERDUE" : "RENTED"; }
        static string StatusColor(string s) { return s == "FREE" ? CGreen : s == "VIP" ? CYellow : s == "OVERDUE" ? CRed : s == "BUILDING" ? CBlue : s == "RENTED" ? "0.68 0.52 0.95 1" : CGrey; }

        void FillApsPrompt(BasePlayer p, View v)
        {
            var d = SelDoor(p); if (d == null) { v.Text("2moc0b", "No door marked yet").Text("2wze71", ""); return; }
            v.Text("2moc0b", d.Label + "  -  " + d.Block).Text("2wze71", Money(DoorRent(d)) + " / day").Text("cssbg4", d.Type == "vip" ? "VIP" : "FREE");
        }

        void FillApsRent(BasePlayer p, View v)
        {
            var d = SelDoor(p); var s = AV(p); var o = v.Raw; const string F0 = "bcp.aps_rent.frame";
            AaBtn(o, "bcp.aps_rent.L.x", F0, 460, 10, 492, 42, "bcp.ui close", "0.62 0.2 0.16 1", "X", 14, "1 1 1 1");   // red close, like the other windows' danger colour
            if (d == null) { v.Text("m0wmba", "NO APARTMENTS YET").Hidden("alt6e0"); o.Add(E("bcp.aps_rent.L.no", F0, Tx("An admin has to mark doors first.", 12, PmDim, "MiddleCenter") + "," + Rt(16, 60, 490, 340))); return; }
            var size = DefaultSize(d.Type); var tmp = new Apt { Door = d.Id, Size = size, Owner = p.userID }; int rent = RentFor(tmp, p);
            var opts = new[] { 1, 3, 7, cfg.MaxDaysAhead }.Where(x => x >= 1 && x <= Math.Max(1, cfg.MaxDaysAhead)).Distinct().OrderBy(x => x).Take(4).ToArray();
            if (!opts.Contains(s.Days)) s.Days = opts[0];
            var plan = RentSession(p, d); long design = plan != null ? PlanCost(plan) : 0;
            long total = (long)rent * s.Days + rent + design; bool can = D(p).Cash >= total && d.Apt == 0;
            v.Text("m0wmba", "RENT " + Up(d.Label));
            v.Hidden("alt6e0");
            const string L = "bcp.aps_rent.L";
            // what you rent: a card with the kind, size chips and the day price on the right
            AaBtn(o, L + ".sc", F0, 16, 62, 290, 140, "", "0.15 0.143 0.134 1", "", 10, PmText);
            const string SC = L + ".sc.b";
            o.Add(E(L + ".sk", SC, Tx(Up(TypeName(d.Type)), 17, PmText) + "," + Rt(14, 10, 170, 34)));
            o.Add(E(L + ".sb", SC, Tx(d.Block != "" ? Up(d.Block) + "  -  " + d.Label : d.Label, 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 33, 170, 49)));
            var chips = new List<string> { SizeFloors(size) + (SizeFloors(size) > 1 ? " FLOORS" : " FLOOR"), SizeW(size) + " x " + SizeW(size) };
            if (!Happy()) chips.Add(SizeW(size) * 3 + " M WIDE");   // happy hour takes that spot
            float cx = 14;
            for (int i = 0; i < chips.Count; i++) { float cw = 12 + chips[i].Length * 6.2f; AaBtn(o, L + ".ch" + i, SC, cx, 52, cx + cw, 70, "", "0.22 0.21 0.196 1", chips[i], 9, PmText); cx += cw + 4; }
            o.Add(E(L + ".sp", SC, Tx(Money(rent), 24, AaGold, "MiddleRight") + "," + Rt(150, 8, 262, 40)));
            o.Add(E(L + ".sd", SC, Tx("PER DAY", 9, PmDim, "MiddleRight") + "," + Rt(150, 38, 262, 50)));
            if (Happy()) AaBtn(o, L + ".hh", SC, 176, 52, 262, 70, "", AaGold, "HAPPY HOUR -" + cfg.HappyPct + "%", 9, AaOnText);
            // pay ahead: solid buttons, the picked one in the accent colour
            o.Add(E(L + ".pl", F0, Tx("PAY AHEAD", 10, PmDim) + "," + Rt(16, 150, 290, 164)));
            float w = (274f - (opts.Length - 1) * 6f) / opts.Length;
            for (int i = 0; i < opts.Length; i++)
            {
                bool on = s.Days == opts[i]; float x0 = 16 + i * (w + 6);
                AaBtn(o, L + ".d" + i, F0, x0, 168, x0 + w, 196, "bcp.c aps rentdays " + d.Id + " " + opts[i], on ? PmAcc : "0.26 0.245 0.225 1", opts[i] + (opts[i] == 1 ? " DAY" : " DAYS"), 11, on ? AaOnText : PmText);
            }
            Action<string, string, string, string, int, float> line = (id, left, right, rc, size2, y) =>
            {
                o.Add(E(L + "." + id, F0, Tx(left, 10, PmDim) + "," + Rt(16, y, 190, y + 18)));
                o.Add(E(L + "." + id + "v", F0, Tx(right, size2, rc, "MiddleRight") + "," + Rt(150, y - 2, 290, y + 20)));
            };
            line("lr", "RENT  " + s.Days + " x " + Money(rent), Money((long)rent * s.Days), PmText, 13, 202);
            line("ld", "DEPOSIT  (back when you leave)", Money(rent), PmText, 13, 220);
            line("lg", plan != null ? "YOUR DESIGN  (" + plan.Plan.Count + " added pieces)" : "YOUR DESIGN  (not made yet)", plan != null ? Money(design) : "-", plan != null ? PmText : PmDim, 13, 238);
            o.Add(E(L + ".dv", F0, Img("1 1 1 0.08") + "," + Rt(16, 259, 290, 260)));
            line("lt", "TOTAL TODAY", Money(total), AaGold, 17, 266);
            // your money: dark rounded plate with an accent edge
            AaBtn(o, L + ".m", F0, 16, 298, 290, 330, "", "0.06 0.058 0.054 1", "", 10, PmText);
            o.Add(E(L + ".me", L + ".m", Img(can ? PmAcc : PmRed) + "," + Rt(6, 8, 9, 24)));
            o.Add(E(L + ".mt", L + ".m", Tx("YOUR MONEY   <color=#d9b461>" + Money(D(p).Cash) + "</color>", 13, can ? PmText : PmRed) + "," + Rt(18, 0, 270, 32)));
            // the house rules: a paper note taped to the wall, a little crooked (CUI rotation), with a soft shadow
            const string N = L + ".n"; string rot = ",\"rotation\":-3.5,\"pivot\":\"0.5 0.5\"}";
            o.Add(E(N + "s", F0, Img("0 0 0 0.45") + "," + Rt(305, 69, 497, 289).TrimEnd('}') + rot));
            o.Add(E(N, F0, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"1 0.97 0.9 1\",\"png\":\"__PNG_textures-tex-paper.png__\"}," + Rt(300, 62, 492, 282).TrimEnd('}') + rot));
            o.Add(E(N + ".h", N, Tx("HOUSE RULES", 14, "0.2 0.15 0.1 1", "MiddleCenter") + "," + Rt(10, 18, 182, 40)));
            o.Add(E(N + ".u", N, Img("0.2 0.15 0.1 0.5") + "," + Rt(46, 41, 146, 42)));
            o.Add(E(N + ".b", N, Tx("1.  Rent is paid per day, up to " + cfg.MaxDaysAhead + " days ahead.\n\n2.  Run out and you have " + cfg.GraceHours + " h to pay before eviction.\n\n3.  Evicted? Your things wait in a locker for " + cfg.LockerDays + " days.\n\n4.  The deposit comes back when you give the keys back on time.", 10, "0.22 0.17 0.12 1", "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 50, 180, 210)));
            o.Add(E(N + ".sg", N, Tx("- the landlord", 10, "0.3 0.22 0.15 0.8", "MiddleRight", "robotocondensed-regular.ttf") + "," + Rt(14, 196, 178, 214)));
            o.Add(E(L + ".tp", F0, "{\"type\":\"UnityEngine.UI.RawImage\",\"color\":\"0.86 0.84 0.78 0.92\",\"png\":\"__PNG_tape-tape-duct.png__\"}," + Rt(357, 52, 437, 70).TrimEnd('}') + ",\"rotation\":4,\"pivot\":\"0.5 0.5\"}"));
            // cancel / rent
            AaBtn(o, L + ".c", F0, plan != null ? 348 : 300, 298, 388, 330, "bcp.ui close", AaBg, plan != null ? "CLOSE" : "CANCEL", plan != null ? 10 : 12, PmText);
            // RENT opens the editor first; after SAVE DESIGN it rents (and EDIT goes back to the editor)
            string label = d.Apt != 0 ? "TAKEN" : plan == null ? "DESIGN & RENT" : can ? "RENT" : "NOT ENOUGH CASH";
            bool go = d.Apt == 0 && (plan == null ? D(p).Cash >= total : can);
            string cmd = plan == null ? "bcp.c aps plan " + d.Id : "bcp.c aps rent " + d.Id;
            if (plan != null) AaBtn(o, L + ".e", F0, 300, 298, 344, 330, "bcp.c aps plan " + d.Id, AaBg, "EDIT", 10, PmText);
            AaBtn(o, L + ".r", F0, 394, 298, 492, 330, cmd, go ? PmAcc : "0.3 0.2 0.18 1", label, label.Length > 6 ? 10 : 13, go ? AaOnText : "1 1 1 0.5");
        }

        List<AptDoor> BrowseList(BasePlayer p)
        {
            var s = AV(p); var q = apsData.Doors.Values.Where(d => d.Cat == "apartment" && d.Enabled && !d.NpcHome);
            if (s.Filter == "cells") q = q.Where(d => d.Type == "cell"); else if (s.Filter == "apartments") q = q.Where(d => d.Type == "apartment");
            else if (s.Filter == "vip") q = q.Where(d => d.Type == "vip"); else if (s.Filter == "free") q = q.Where(d => d.Apt == 0);
            else if (s.Filter.StartsWith("block:")) q = q.Where(d => d.Block.Equals(s.Filter.Substring(6), StringComparison.OrdinalIgnoreCase));
            if (s.Search != "") q = q.Where(d => (d.Label + " " + d.Block).IndexOf(s.Search, StringComparison.OrdinalIgnoreCase) >= 0);
            return q.OrderBy(d => d.Apt != 0).ThenBy(d => d.Block).ThenBy(d => d.Label).ToList();
        }
        void FillApsBrowse(BasePlayer p, View v)
        {
            var s = AV(p); var list = BrowseList(p);
            int pages = Math.Max(1, (list.Count + 7) / 8); s.Page = Mathf.Clamp(s.Page, 0, pages - 1);
            v.Text("yygj6l", apsData.Doors.Values.Count(d => d.Enabled && !d.NpcHome && d.Apt == 0) + " FREE");
            var tabs = new Dictionary<string, string> { { "jprbft", "all" }, { "z5zwrv", "cells" }, { "pix0k5", "apartments" }, { "7u7kt4", "vip" }, { "9f46rk", "free" } };
            foreach (var t in tabs) v.Color(t.Key, Tab(s.Filter == t.Value));
            v.Input("nxp60c", s.Search);
            v.Hidden("swbi4l", AptOf(p.userID) == null);
            string[] roots = { "fsu838", "6j7be7", "6ndbwz", "imbec8", "59iqa5", "l8zhb6", "fh29zt", "sb2twe" };
            string[] no = N("aps_browse", "Door no"), stamp = N("aps_browse", "Stamp text"), name = N("aps_browse", "Name"), block = N("aps_browse", "Block"), size = N("aps_browse", "Size"), floors = N("aps_browse", "Floors"), price = N("aps_browse", "Price"), det = N("aps_browse", "Details");
            // each card: the Rent or Waitlist button is a child of the card; find them by parent
            for (int i = 0; i < 8; i++)
            {
                int k = s.Page * 8 + i;
                if (k >= list.Count) { v.Hidden(roots[i]); continue; }
                var d = list[k]; var st = Status(d); var apt = AptOfDoor(d); var sz = DefaultSize(d.Type);
                v.Text(Pick(no, i), "#" + d.Id).Text(Pick(name, i), d.Label).Text(Pick(block, i), d.Block + "  -  " + (apt != null ? "rented by " + apt.OwnerName : TypeName(d.Type)));
                v.Text(Pick(size, i), SizeW(sz) + "x" + SizeW(sz)).Text(Pick(floors, i), SizeFloors(sz) + (SizeFloors(sz) > 1 ? " floors" : " floor")).Text(Pick(price, i), Money(DoorRent(d)) + "/day");
                var stampId = StampOf(roots[i], stamp); if (stampId != null) v.Text(stampId, st).TextColor(stampId, StatusColor(st));
                v.Command(Pick(det, i), "bcp.c aps details " + d.Id);
                foreach (var b in ButtonsIn("aps_browse", roots[i], "Rent", "Waitlist"))
                {
                    if (apt == null) v.Command(b, "bcp.c aps open " + d.Id).Text(b, "            RENT").Color(b, COrange);
                    else v.Command(b, "bcp.c aps waitlist " + d.Id).Text(b, d.Wait.Contains(p.userID) ? "            ON THE LIST" : "            WAITLIST").Color(b, "0.25 0.25 0.27 1");
                }
            }
            v.Text("46ipw0", list.Count == 0 ? "No apartments match. Try another tab or clear the search." : "Showing " + Math.Min(8, list.Count - s.Page * 8) + " of " + list.Count + "  -  rent is charged per day, up to " + cfg.MaxDaysAhead + " days ahead");
            v.Text("t3ran9", "PAGE " + (s.Page + 1) + " / " + pages);
        }
        // the part of list B whose card root is the same as card i (cards are not always in the same order in every list)
        static string Pick(string[] ids, int i) { return i < ids.Length ? ids[i] : null; }
        string StampOf(string root, string[] stamps) { foreach (var s in stamps) if (IsInside("aps_browse", s, root)) return s; return null; }
        bool IsInside(string menu, string id, string rootId)
        {
            var m = menus[menu]; List<El> l, r; if (!m.ById.TryGetValue(id, out l) || !m.ById.TryGetValue(rootId, out r)) return false;
            var byName = new Dictionary<string, El>(); foreach (var e in m.Els) byName[e.Name] = e;
            return IsUnder(m, byName, l[0], r[0].Name);
        }
        IEnumerable<string> ButtonsIn(string menu, string rootId, params string[] names)
        {
            foreach (var n in names) foreach (var id in N(menu, n)) if (IsInside(menu, id, rootId)) yield return id;
        }

        void FillApsDetails(BasePlayer p, View v)
        {
            var d = SelDoor(p); if (d == null) return; var apt = AptOfDoor(d); var sz = DefaultSize(d.Type); var st = Status(d);
            v.Text("tnnj2d", Up(d.Label)).Text("y2pgpa", d.Block + "  -  door #" + d.Id).Text("9xvq67", st).TextColor("9xvq67", StatusColor(st));
            var pills = new[] { "cfdy1m", "xeqjkf", "lkub4i", "40znzw" }; var pn = new[] { "STARTER CELL", "LOFT", "PENTHOUSE", "FREE BUILD" };
            for (int i = 0; i < 4; i++) v.Text(pills[i], pn[i]);
            v.Text("1o4ya2", d.Desc != "" ? d.Desc : TypeName(d.Type) + " in " + d.Block + ". " + Dist(p.transform.position, d.Pos).ToString("0") + " m from you. " + (apt != null ? "Rented by " + apt.OwnerName + " since " + Date(apt.Since) + "." : "Free to rent now."));
            v.Text("zunhrk", d.Block).Text("azc6oo", TypeName(d.Type)).Text("f9kypu", SizeW(sz) + "x" + SizeW(sz) + " squares").Text("omdo0c", SizeFloors(sz));
            v.Text("r66z60", "0  (+" + Money(cfg.ExitRentPerDay) + "/day each)").Text("5f4joj", "Optional  (" + Money(cfg.FurnishPrice) + ")").Text("g19lsg", d.Renters);
            v.Text("o21abv", Money(DoorRent(d))).Text("9gngjq", Money(DoorRent(d)));
            v.Command("86xxwo", "bcp.c aps mark " + d.Id).Command("9emceg", "bcp.c aps open " + d.Id);
            if (apt != null) v.Text("9emceg", "            WAITLIST").Command("9emceg", "bcp.c aps waitlist " + d.Id);
        }

        void FillApsMine(BasePlayer p, View v)
        {
            var a = AptOf(p.userID); if (a == null) { v.Text("lyrz4x", "You have no apartment. Rent one at the housing office (/aps)."); return; }
            var d = DoorOf(a); int rent = RentFor(a, p); var left = a.PaidUntil - Now();
            v.Text("lyrz4x", d.Label + "  -  " + d.Block + ", door #" + d.Id).Text("7s1nn1", a.Overdue > 0 ? "OVERDUE" : "RENTER");
            v.Text("gxa260", "DOOR #" + d.Id + "  -  " + SizeW(a.Size) + "x" + SizeW(a.Size) + " SQUARES  -  " + SizeFloors(a.Size) + (SizeFloors(a.Size) > 1 ? " FLOORS" : " FLOOR") + "  -  " + a.Exits + (a.Exits == 1 ? " EXIT" : " EXITS"));
            v.Text("5jiubt", left > 0 ? Dur(left) : "OVERDUE " + Dur(-left)).TextColor("5jiubt", left < 12 * 3600 ? CRed : CWhite);
            v.Text("7k5aw6", "paid until " + Date(a.PaidUntil)).Text("59uu8b", "You can pay up to " + cfg.MaxDaysAhead + " days ahead");
            v.Bar(N1("aps_mine", "Bar fill") ?? N1("aps_mine", "Rent fill"), (double)Math.Max(0, left) / (cfg.MaxDaysAhead * 86400.0));
            v.Text("sczyrn", "+1 DAY  " + Money(rent)).Text("g33aeb", "+2 DAYS  " + Money(rent * 2));
            var dates = N("aps_mine", "Log date"); var texts = N("aps_mine", "Log text"); var amts = N("aps_mine", "Log amount");
            for (int i = 0; i < dates.Length; i++)
            {
                if (i < a.Log.Count) { var x = a.Log[i].Split('|'); v.Text(dates[i], x[0]).Text(Pick(texts, i), x.Length > 1 ? x[1] : "").Text(Pick(amts, i), x.Length > 2 ? x[2] : ""); }
                else v.Text(dates[i], "").Text(Pick(texts, i), "").Text(Pick(amts, i), "");
            }
            v.Text("a4qdva", IsVip(p) ? "Teleport home (VIP)" : "Walk to your door");
            v.Text("cb79wf", a.Pin == "" ? "Make a 4 digit PIN for friends" : "PIN set: " + a.Pin);
            v.Text("l1sh9d", Money(rent)).Text("8iiabc", Money(a.Deposit)).Text("ee8ufv", a.Late).Text("ezkobb", a.Keys.Count);
        }

        void FillApsKeys(BasePlayer p, View v)
        {
            var a = AptOf(p.userID); if (a == null) return; var d = DoorOf(a);
            v.Text("suu9sc", d.Label + "  -  who can open your door");
            v.Color("21280l", a.Party ? CGreen : "0.3 0.3 0.32 1").Text("71koj1", a.Party ? "Team members can open the door without a key" : "Team members need a key (off)");
            v.Command("bj707e", "bcp.c aps key add");
            var rows = new List<KeyValuePair<ulong, bool>>(); foreach (var k in a.Keys) rows.Add(new KeyValuePair<ulong, bool>(k.Key, true)); foreach (var k in a.KeysTaken) rows.Add(new KeyValuePair<ulong, bool>(k.Key, false));
            v.Text("irbl0g", "PEOPLE WITH A KEY (" + (a.Keys.Count + 1) + ")");
            v.Text("nkv2gn", p.displayName.Substring(0, 1).ToUpper()).Text("3ya12w", "You").Text("hnj9xn", "Owner  -  online");
            string[] roots = { "1w42hl", "pxgzbm", "yia7mr", "qnjyhw" }; string[] ini = { "4zwkqt", "ftg23l", "fhf288", "s5k6u2" }, nm = { "xyx6sz", "qbjvdv", "afhr6n", "uyihbr" }, sub = { "bhaqdd", "vfzyw3", "y0d7gi", "he33us" }, btn = { "m2smt1", "szb0yp", "qulfpc", "kcrqjy" };
            for (int i = 0; i < 4; i++)
            {
                if (i >= rows.Count) { v.Hidden(roots[i]); continue; }
                var r = rows[i]; var n = NameOf(r.Key); var online = BasePlayer.FindByID(r.Key) != null;
                v.Text(ini[i], n.Substring(0, 1).ToUpper()).Text(nm[i], n);
                v.Text(sub[i], r.Value ? "Key since " + Date(a.Keys[r.Key]) + "  -  " + (online ? "online" : "offline") : "Key taken back " + Date(a.KeysTaken[r.Key]));
                v.Command(btn[i], "bcp.c aps key toggle " + r.Key).Color(btn[i], r.Value ? CGreen : "0.3 0.3 0.32 1");
            }
            if (rows.Count == 0) v.Text("hahpen", "No keys given yet. Type a name above and press GIVE KEY.");
        }

        void FillApsUpgrade(BasePlayer p, View v)
        {
            var a = AptOf(p.userID); if (a == null) return; int cur = Array.IndexOf(SizeOrder, a.Size);
            Action<string, string, string, string, string, int> card = (nameId, sizeId, priceId, btnId, pillId, idx) =>
            {
                if (idx < 0 || idx > 2) { v.Text(nameId, "-").Text(sizeId, idx < 0 ? "Smallest layout" : "Biggest layout").Text(priceId, ""); if (btnId != null) v.Hidden(btnId); return; }
                var s = SizeOrder[idx]; v.Text(nameId, Up(SizeName(s))).Text(sizeId, SizeW(s) + "x" + SizeW(s) + " squares  -  " + SizeFloors(s) + (SizeFloors(s) > 1 ? " floors" : " floor")).Text(priceId, Money(SizeRent(s)));
                if (btnId != null) v.Command(btnId, "bcp.c aps upgrade " + s);
            };
            card("esq1fd", "ehc1wn", "3r03yd", "mhx7gz", null, cur - 1);
            v.Hidden("ppxhuv", true);
            card("3p2pl6", "q1nx87", "dvgyfx", null, null, cur);
            card("zg0zho", "k4qjx1", "yulfs5", "j9qtkg", null, cur + 1);
            v.Text("yx10ro", "+" + Money(cfg.ExitRentPerDay) + " / day  -  free for VIP  -  you have " + a.Exits + "/" + cfg.MaxExits);
            if (a.Exits >= cfg.MaxExits) v.Text("v7a06h", "MAX").Color("v7a06h", "0.3 0.3 0.32 1");
            v.Text("mr8572", "One-time " + Money(cfg.FurnishPrice) + ": bed, large box, table, lantern");
            if (a.Furnished) v.Text("wa0u3q", "DONE").Color("wa0u3q", "0.3 0.3 0.32 1");
            v.Text("83u4sv", "Changing the layout keeps your things. Downsizing moves what no longer fits into your locker. New rent from the next payment.");
        }

        void FillApsLeave(BasePlayer p, View v)
        {
            var a = AptOf(p.userID); if (a == null) return; var d = DoorOf(a);
            long unused = Math.Max(0, (a.PaidUntil - Now()) / 86400) * RentFor(a, p), dep = a.Overdue > 0 ? 0 : a.Deposit;
            v.Text("w9fjhp", d.Label + "  -  door #" + d.Id).Text("fv20we", Money(unused)).Text("fswiqq", Money(dep)).Text("09ms1m", Money(unused + dep));
            v.Text("vsoyeg", "You hand back every key. Anything left inside goes to your storage locker for " + cfg.LockerDays + " days (/aps locker).");
        }

        void FillApsWarn(BasePlayer p, View v)
        {
            var a = AptOf(p.userID);
            if (a == null) { v.Text("cbf5wd", "RENT DUE (TEST)").Text("qdqaii", "You have no apartment").Text("wuwh33", ""); return; }
            var left = a.PaidUntil - Now(); var d = DoorOf(a);
            v.Text("cbf5wd", left > 0 ? "RENT DUE IN " + Up(Dur(left)) : "RENT OVERDUE");
            v.Text("qdqaii", "Pay with /myapt or you are evicted " + (left > 0 ? "at " + Date(a.PaidUntil + cfg.GraceHours * 3600L) : "at " + Date(a.Overdue + cfg.GraceHours * 3600L)));
            v.Text("wuwh33", d.Label + "  -  " + Money(RentFor(a, p)) + " needed, you have " + Money(D(p).Cash));
        }

        // ---------- admin
        void ApsAdmin(BasePlayer p, string[] a)
        {
            if (!IsAdmin(p)) { Msg(p, "Admins only."); return; }
            var v = AV(p); AptDoor d;
            switch (Arg(a, 0))
            {
                case "": AaOpen(p); return;
                case "edit": v.AdminSel = ArgInt(a, 1); if (v.AdminSel != 0) v.Last = v.AdminSel; if (apsData.Doors.TryGetValue(v.AdminSel, out d)) Msg(p, "Editing #" + d.Id + " " + d.Label + ". Type rent, label or design on the right and press Enter. /aps admin type <cell|apartment|vip>, /aps admin block <name>, /aps admin disable."); break;
                case "adddoor":
                case "create":
                {
                    var e = LookAt(p, 8f) as global::Door;
                    if (e == null) { Msg(p, "Look at a map door (within 8 m) first."); return; }
                    if (doorByNet.ContainsKey(e.net.ID.Value)) { v.AdminSel = doorByNet[e.net.ID.Value]; Msg(p, "That door is already #" + v.AdminSel + "."); break; }
                    d = AddDoor(e, p.transform.position, false);
                    if (Arg(a, 0) == "create") { int r; if (int.TryParse(GetOr(adminInputs, p.userID + "rent"), out r)) d.Rent = r; var l = GetOr(adminInputs, p.userID + "label"); if (l != "") d.Label = l; }
                    v.AdminSel = d.Id; Log("aps", p.displayName + " added door #" + d.Id + " " + d.Label);
                    Msg(p, "Added door #" + d.Id + " (" + d.Label + ", " + TypeName(d.Type) + "). Exit spot = where you stand. It is FREE to rent now."); break;
                }
                case "rent": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { int r; if (int.TryParse(Arg(a, 1), out r) && r >= 0 && r <= 100000) { d.Rent = r; Log("aps", p.displayName + " set rent of #" + d.Id + " to " + r); } else Msg(p, "Rent must be a whole number 0-100000."); } else adminInputs[p.userID + "rent"] = Arg(a, 1); break;
                case "label": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { var l = Rest(a, 1); if (l.Length > 0 && l.Length <= 24) d.Label = l; } else adminInputs[p.userID + "label"] = Rest(a, 1); break;
                case "design": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { var ds = designs.FirstOrDefault(x => x.Name == Arg(a, 1).Replace(".json", "")); if (ds == null) Msg(p, "No design called " + Arg(a, 1) + ". Designs: " + string.Join(", ", designs.Select(x => x.Name).ToArray())); else { d.Type = ds.Size == "large" ? "vip" : ds.Size == "small" ? "cell" : "apartment"; Msg(p, "#" + d.Id + " now uses " + ds.Name + " (" + TypeName(d.Type) + ")."); } } break;
                case "type": if (apsData.Doors.TryGetValue(v.AdminSel, out d) && new[] { "cell", "apartment", "vip" }.Contains(Arg(a, 1))) d.Type = Arg(a, 1); break;
                case "block": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) d.Block = Rest(a, 1); break;
                case "disable": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { d.Enabled = !d.Enabled; Msg(p, "#" + d.Id + (d.Enabled ? " enabled." : " disabled.")); } break;
                case "remove": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { if (d.Apt != 0) { Msg(p, "Evict the renter first."); break; } apsData.Doors.Remove(d.Id); foreach (var k in doorByNet.Where(x => x.Value == d.Id).Select(x => x.Key).ToList()) doorByNet.Remove(k); Msg(p, "Door #" + d.Id + " removed."); } break;
                case "lockspot": if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { var pos = p.transform.position; d.EX = pos.x; d.EY = pos.y; d.EZ = pos.z; Msg(p, "Exit spot of #" + d.Id + " moved to where you stand."); } break;
                case "evict":
                case "reset":
                    if (!apsData.Doors.TryGetValue(ArgInt(a, 1), out d) || d.Apt == 0) { Msg(p, "Nobody rents that door."); break; }
                    if (v.ArmWhat != Arg(a, 0) + d.Id || Now() - v.ArmAt > 5) { v.ArmWhat = Arg(a, 0) + d.Id; v.ArmAt = Now(); Msg(p, "Click " + Up(Arg(a, 0)) + " again within 5 s to confirm for #" + d.Id + "."); break; }
                    v.ArmWhat = "";
                    if (Arg(a, 0) == "evict") { Evict(AptOfDoor(d), "evicted by an admin"); Log("aps", p.displayName + " evicted #" + d.Id); }
                    else { var apt = AptOfDoor(d); foreach (var e in ThingsIn(apt)) e.Kill(); foreach (var bp in apt.Pieces) { KillPiece(bp); } apt.Pieces.Clear(); BuildShell(apt, null); Log("aps", p.displayName + " reset #" + d.Id); Msg(p, "#" + d.Id + " rebuilt empty, renter kept."); }
                    break;
                case "reload": LoadDesigns(); Msg(p, designs.Count + " designs loaded."); break;
                case "homes":
                    if (apsData.Doors.TryGetValue(v.AdminSel, out d)) { if (d.Apt != 0) { Msg(p, "Rented doors can't be NPC homes."); break; } d.NpcHome = !d.NpcHome; Msg(p, "#" + d.Id + (d.NpcHome ? " is an NPC home now (never rentable)." : " is rentable again.")); }
                    Msg(p, "NPC homes: " + string.Join(", ", apsData.Doors.Values.Where(x => x.NpcHome).Select(x => "#" + x.Id + " " + x.Label).DefaultIfEmpty("none").ToArray()) + ". Select a door with edit, then NPC HOMES toggles it.");
                    break;
                case "houses":
                {
                    cfg.DefaultHouses = !cfg.DefaultHouses; SaveConfig();
                    if (cfg.DefaultHouses)
                    {
                        var list = new List<global::Door>(); Vis.Entities(p.transform.position, 250f, list); int added = 0;
                        foreach (var e in list) if (e != null && e.net != null && e.OwnerID == 0 && !doorByNet.ContainsKey(e.net.ID.Value) && !gateByNet.ContainsKey(e.net.ID.Value) && e.transform.position.y < cfg.SkyHeight - 50f) { AddDoor(e, e.transform.position - e.transform.forward * 1.5f, true); added++; }
                        Msg(p, "Default houses ON: " + added + " map doors within 250 m are rentable now (auto labels; edit them in the table).");
                    }
                    else { foreach (var x in apsData.Doors.Values.Where(x => x.Auto && x.Apt == 0)) x.Enabled = false; Msg(p, "Default houses OFF: free auto-added doors are disabled."); }
                    break;
                }
                default:
                {
                    var r = ApsAdminMore(p, v, a); if (r == true) break; if (r == false) { ApsSave(); return; }
                    Msg(p, "aps admin: filter, sort, search, selmode, pick, delete, reload, bulk, backups, edit <id>, adddoor, create, rent, label, design, type, block, disable, remove, lockspot, evict <id>, reset <id>, reload, homes, houses toggle"); return;
                }
            }
            ApsSave(); Refresh(p, "aps_admin");
        }
        readonly Dictionary<string, string> adminInputs = new Dictionary<string, string>();

        AptDoor AddDoor(global::Door e, Vector3 exit, bool auto)
        {
            var pos = e.transform.position;
            var near = apsData.Doors.Values.Where(x => x.Block != "" && (x.Pos - pos).sqrMagnitude < 60f * 60f).GroupBy(x => x.Block).OrderByDescending(g => g.Count()).FirstOrDefault();
            var block = near != null ? near.Key : ((char)('A' + apsData.Doors.Count / 20 % 6)).ToString();
            var d = new AptDoor { Id = apsData.NextDoor++, X = pos.x, Y = pos.y, Z = pos.z, EX = exit.x, EY = exit.y, EZ = exit.z, Block = block, Auto = auto };
            d.Label = block + "-" + (apsData.Doors.Values.Count(x => x.Block == block) + 1).ToString("00");
            d.Type = e.ShortPrefabName.Contains("toptier") ? "vip" : e.ShortPrefabName.Contains("metal") || e.ShortPrefabName.Contains("cell") ? "cell" : "apartment";
            apsData.Doors[d.Id] = d; doorByNet[e.net.ID.Value] = d.Id; protectedNet.Add(e.net.ID.Value); doorEnt[d.Id] = e;
            ApsSave(); return d;
        }

