        // Prison preset: /zone prison makes one zone per room of the RustEdit prison (BrickCityMAPv2 PRISON v22+, room list from export-v20b)
        // plus one zone over the whole prison; /zone prison doors (or PRISON DOORS in /doors) puts every map door inside it into APS, with tags.
        const string PrisonAllId = "prison_all";
        const float PrisonWall = 0.15f;   // half a wall: zones stop at the wall faces, not the wall centre lines
        // name | xmin | xmax | zmin | zmax | floor y | ceiling y   (wall centre lines, world coordinates)
        const string PrisonRooms = @"
F1 Main hallway|-306|-234|833|837|36.8|41
F1 Barber shop|-270|-254|849|859|36.8|41
F1 Black market stash|-240|-234|849|859|36.8|41
F1 Commissary (business)|-264|-254|837|849|36.8|41
F1 Commissary queue|-270|-264|837|849|36.8|41
F1 Hallway North-east|-254|-250|837|859|36.8|41
F1 Metal shop|-250|-240|849|859|36.8|41
F1 Stairs east|-240|-234|837|849|36.8|41
F1 Workshop|-270|-234|859|865|36.8|41
F1 Workshop tool store|-250|-240|837|849|36.8|41
F1 Hallway North-west|-290|-286|837|865|36.8|41
F1 Kitchen|-306|-290|849|865|36.8|41
F1 Kitchen dry stores|-300|-290|837|849|36.8|41
F1 Mess hall|-286|-270|837|853|36.8|41
F1 Pantry + mop store|-286|-270|853|865|36.8|41
F1 Stairs west|-306|-300|837|849|36.8|41
F1 Admin lobby|-270|-254|823|833|36.8|41
F1 Armory|-250|-234|811|817|36.8|41
F1 Case managers office|-270|-254|817|823|36.8|41
F1 Guard post|-250|-234|817|823|36.8|41
F1 Hallway South-east|-254|-250|811|833|36.8|41
F1 Mail room|-270|-262|811|817|36.8|41
F1 Records store|-262|-254|811|817|36.8|41
F1 Staff room / briefing|-250|-234|823|833|36.8|41
F1 Warden office|-270|-234|805|811|36.8|41
F1 Hallway South-west|-290|-286|811|833|36.8|41
F1 Holding tank 1|-286|-270|817|823|36.8|41
F1 Holding tank 2|-286|-270|811|817|36.8|41
F1 Intake & processing|-286|-270|823|833|36.8|41
F1 Lawyer visit room|-306|-296|811|817|36.8|41
F1 Phone room|-296|-290|811|817|36.8|41
F1 Strip search + property store|-306|-270|805|811|36.8|41
F1 Visiting room|-306|-290|823|833|36.8|41
F1 Visitor waiting|-306|-290|817|823|36.8|41
F2 Cell A01|-304|-300|805|810|41.3|45.5
F2 Cell A02|-300|-296|805|810|41.3|45.5
F2 Cell A03|-296|-292|805|810|41.3|45.5
F2 Cell A04|-292|-288|805|810|41.3|45.5
F2 Cell A05|-288|-284|805|810|41.3|45.5
F2 Cell A06|-284|-280|805|810|41.3|45.5
F2 Cell A07|-280|-276|805|810|41.3|45.5
F2 Cell A08|-276|-272|805|810|41.3|45.5
F2 Cell A09|-302|-298|814|819|41.3|45.5
F2 Cell A10|-298|-294|814|819|41.3|45.5
F2 Cell A11|-294|-290|814|819|41.3|45.5
F2 Cell A12|-290|-286|814|819|41.3|45.5
F2 Cell A13|-286|-282|814|819|41.3|45.5
F2 Cell A14|-282|-278|814|819|41.3|45.5
F2 Cell A15|-278|-274|814|819|41.3|45.5
F2 Cell A16|-302|-298|819|824|41.3|45.5
F2 Cell A17|-298|-294|819|824|41.3|45.5
F2 Cell A18|-294|-290|819|824|41.3|45.5
F2 Cell A19|-290|-286|819|824|41.3|45.5
F2 Cell A20|-286|-282|819|824|41.3|45.5
F2 Cell A21|-282|-278|819|824|41.3|45.5
F2 Cell A22|-278|-274|819|824|41.3|45.5
F2 Cell A23|-302|-298|828|833|41.3|45.5
F2 Cell A24|-298|-294|828|833|41.3|45.5
F2 Cell A25|-294|-290|828|833|41.3|45.5
F2 Cell A26|-290|-286|828|833|41.3|45.5
F2 Cell A27|-286|-282|828|833|41.3|45.5
F2 Cell A28|-282|-278|828|833|41.3|45.5
F2 Cell A29|-278|-274|828|833|41.3|45.5
F2 Cell Block A dayroom|-306|-270|805|833|41.3|45.5
F2 Cell B01|-268|-264|805|810|41.3|45.5
F2 Cell B02|-264|-260|805|810|41.3|45.5
F2 Cell B03|-260|-256|805|810|41.3|45.5
F2 Cell B04|-256|-252|805|810|41.3|45.5
F2 Cell B05|-252|-248|805|810|41.3|45.5
F2 Cell B06|-248|-244|805|810|41.3|45.5
F2 Cell B07|-244|-240|805|810|41.3|45.5
F2 Cell B08|-240|-236|805|810|41.3|45.5
F2 Cell B09|-266|-262|814|819|41.3|45.5
F2 Cell B10|-262|-258|814|819|41.3|45.5
F2 Cell B11|-258|-254|814|819|41.3|45.5
F2 Cell B12|-254|-250|814|819|41.3|45.5
F2 Cell B13|-250|-246|814|819|41.3|45.5
F2 Cell B14|-246|-242|814|819|41.3|45.5
F2 Cell B15|-242|-238|814|819|41.3|45.5
F2 Cell B16|-266|-262|819|824|41.3|45.5
F2 Cell B17|-262|-258|819|824|41.3|45.5
F2 Cell B18|-258|-254|819|824|41.3|45.5
F2 Cell B19|-254|-250|819|824|41.3|45.5
F2 Cell B20|-250|-246|819|824|41.3|45.5
F2 Cell B21|-246|-242|819|824|41.3|45.5
F2 Cell B22|-242|-238|819|824|41.3|45.5
F2 Cell B23|-266|-262|828|833|41.3|45.5
F2 Cell B24|-262|-258|828|833|41.3|45.5
F2 Cell B25|-258|-254|828|833|41.3|45.5
F2 Cell B26|-254|-250|828|833|41.3|45.5
F2 Cell B27|-250|-246|828|833|41.3|45.5
F2 Cell B28|-246|-242|828|833|41.3|45.5
F2 Cell B29|-242|-238|828|833|41.3|45.5
F2 Cell Block B dayroom|-270|-234|805|833|41.3|45.5
F2 Main hallway|-306|-234|833|837|41.3|45.5
F2 Control room (blocks A-B)|-250|-240|837|849|41.3|45.5
F2 Guard post north|-250|-240|849|859|41.3|45.5
F2 Gym storage|-240|-234|849|859|41.3|45.5
F2 Hallway North-east|-254|-250|837|859|41.3|45.5
F2 Infirmary treatment|-270|-254|837|849|41.3|45.5
F2 Infirmary ward|-270|-254|849|859|41.3|45.5
F2 Showers east|-270|-234|859|865|41.3|45.5
F2 Stairs east|-240|-234|837|849|41.3|45.5
F2 Changing west|-306|-290|849|859|41.3|45.5
F2 Gym|-306|-270|859|865|41.3|45.5
F2 Hallway North-west|-290|-286|837|859|41.3|45.5
F2 Laundry (drying & folding)|-286|-276|849|859|41.3|45.5
F2 Laundry (washers)|-286|-270|837|849|41.3|45.5
F2 Linen store|-276|-270|849|859|41.3|45.5
F2 Showers west|-300|-290|837|849|41.3|45.5
F2 Stairs west|-306|-300|837|849|41.3|45.5
F3 Cell Block C dayroom|-306|-270|805|833|45.8|50
F3 Cell C01|-304|-300|805|810|45.8|50
F3 Cell C02|-300|-296|805|810|45.8|50
F3 Cell C03|-296|-292|805|810|45.8|50
F3 Cell C04|-292|-288|805|810|45.8|50
F3 Cell C05|-288|-284|805|810|45.8|50
F3 Cell C06|-284|-280|805|810|45.8|50
F3 Cell C07|-280|-276|805|810|45.8|50
F3 Cell C08|-276|-272|805|810|45.8|50
F3 Cell C09|-302|-298|814|819|45.8|50
F3 Cell C10|-298|-294|814|819|45.8|50
F3 Cell C11|-294|-290|814|819|45.8|50
F3 Cell C12|-290|-286|814|819|45.8|50
F3 Cell C13|-286|-282|814|819|45.8|50
F3 Cell C14|-282|-278|814|819|45.8|50
F3 Cell C15|-278|-274|814|819|45.8|50
F3 Cell C16|-302|-298|819|824|45.8|50
F3 Cell C17|-298|-294|819|824|45.8|50
F3 Cell C18|-294|-290|819|824|45.8|50
F3 Cell C19|-290|-286|819|824|45.8|50
F3 Cell C20|-286|-282|819|824|45.8|50
F3 Cell C21|-282|-278|819|824|45.8|50
F3 Cell C22|-278|-274|819|824|45.8|50
F3 Cell C23|-302|-298|828|833|45.8|50
F3 Cell C24|-298|-294|828|833|45.8|50
F3 Cell C25|-294|-290|828|833|45.8|50
F3 Cell C26|-290|-286|828|833|45.8|50
F3 Cell C27|-286|-282|828|833|45.8|50
F3 Cell C28|-282|-278|828|833|45.8|50
F3 Cell C29|-278|-274|828|833|45.8|50
F3 Cell Block D dayroom|-270|-234|805|833|45.8|50
F3 Cell D01|-268|-264|805|810|45.8|50
F3 Cell D02|-264|-260|805|810|45.8|50
F3 Cell D03|-260|-256|805|810|45.8|50
F3 Cell D04|-256|-252|805|810|45.8|50
F3 Cell D05|-252|-248|805|810|45.8|50
F3 Cell D06|-248|-244|805|810|45.8|50
F3 Cell D07|-244|-240|805|810|45.8|50
F3 Cell D08|-240|-236|805|810|45.8|50
F3 Cell D09|-266|-262|814|819|45.8|50
F3 Cell D10|-262|-258|814|819|45.8|50
F3 Cell D11|-258|-254|814|819|45.8|50
F3 Cell D12|-254|-250|814|819|45.8|50
F3 Cell D13|-250|-246|814|819|45.8|50
F3 Cell D14|-246|-242|814|819|45.8|50
F3 Cell D15|-242|-238|814|819|45.8|50
F3 Cell D16|-266|-262|819|824|45.8|50
F3 Cell D17|-262|-258|819|824|45.8|50
F3 Cell D18|-258|-254|819|824|45.8|50
F3 Cell D19|-254|-250|819|824|45.8|50
F3 Cell D20|-250|-246|819|824|45.8|50
F3 Cell D21|-246|-242|819|824|45.8|50
F3 Cell D22|-242|-238|819|824|45.8|50
F3 Cell D23|-266|-262|828|833|45.8|50
F3 Cell D24|-262|-258|828|833|45.8|50
F3 Cell D25|-258|-254|828|833|45.8|50
F3 Cell D26|-254|-250|828|833|45.8|50
F3 Cell D27|-250|-246|828|833|45.8|50
F3 Cell D28|-246|-242|828|833|45.8|50
F3 Cell D29|-242|-238|828|833|45.8|50
F3 Main hallway|-306|-234|833|837|45.8|50
F3 Cell E1 (APS rentable)|-250|-245|837|849|45.8|50
F3 Cell E2 (APS rentable)|-245|-240|837|849|45.8|50
F3 Cell E3 (APS rentable)|-250|-234|849|859|45.8|50
F3 Cell E4 (APS rentable)|-270|-254|843|851|45.8|50
F3 Cell E5 (APS rentable)|-270|-254|851|859|45.8|50
F3 Common room (mission board)|-270|-234|859|865|45.8|50
F3 Hallway North-east|-254|-250|837|859|45.8|50
F3 Solitary 1|-270|-266|837|843|45.8|50
F3 Solitary 2|-266|-262|837|843|45.8|50
F3 Solitary 3|-262|-258|837|843|45.8|50
F3 Solitary desk|-258|-254|837|843|45.8|50
F3 Stairs east|-240|-234|837|849|45.8|50
F3 Book store|-300|-290|837|849|45.8|50
F3 Chapel|-306|-270|859|865|45.8|50
F3 Classroom|-286|-270|837|849|45.8|50
F3 Classroom 2|-286|-270|849|859|45.8|50
F3 Computer lab|-306|-298|849|859|45.8|50
F3 Hallway North-west|-290|-286|837|859|45.8|50
F3 Library|-298|-290|849|859|45.8|50
F3 Stairs west|-306|-300|837|849|45.8|50
";
        void CmdZonePrison(BasePlayer p, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "": case "build": PrisonZonesBuild(p, false); return;
                case "reset": PrisonZonesBuild(p, true); return;
                case "clear": { var n = zones.RemoveAll(z => z.Preset == "prison"); ZoneGridBuild(); ZonesSave(true); Msg(p, n + " prison zone(s) removed."); return; }
                case "doors": PrisonDoorsScan(p); return;
            }
            Msg(p, "/zone prison [build | reset | clear | doors]  build = add missing room zones (keeps your edits), reset = rebuild all with default settings, doors = put the prison's doors into APS with tags.");
        }
        void PrisonZonesBuild(BasePlayer p, bool reset)
        {
            int made = 0, kept = 0; float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f, y0 = 1e9f, y1 = -1e9f;
            foreach (var line in PrisonRooms.Split('\n'))
            {
                var f = line.Trim().Split('|'); if (f.Length < 7) continue;
                var v = f.Skip(1).Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
                x0 = Mathf.Min(x0, v[0]); x1 = Mathf.Max(x1, v[1]); z0 = Mathf.Min(z0, v[2]); z1 = Mathf.Max(z1, v[3]); y0 = Mathf.Min(y0, v[4]); y1 = Mathf.Max(y1, v[5]);
                var id = "pr_" + Slug(f[0]);
                var old = zones.FirstOrDefault(z => z.Id == id);
                if (old != null && !reset) { kept++; continue; }
                if (old != null) zones.Remove(old);
                var cell = f[0].Contains(" Cell ") && !f[0].Contains("dayroom");
                var bottom = v[4] - 0.25f; var top = v[5] - 0.05f;   // feet stand on the floor; stop under the next floor's slab
                zones.Add(new ZoneDef
                {
                    Id = id, Name = f[0], Sub = "Prison floor " + f[0].Substring(1, 1), Type = "custom", Preset = "prison",
                    Priority = cell ? 7 : f[0].Contains("dayroom") || f[0].Contains("allway") || f[0].Contains("Stairs") ? 5 : 6,
                    X = (v[0] + v[1]) / 2f, Z = (v[2] + v[3]) / 2f, Y = (bottom + top) / 2f,
                    SizeX = v[1] - v[0] - 2 * PrisonWall, SizeZ = v[3] - v[2] - 2 * PrisonWall, SizeY = top - bottom,
                });
                made++;
            }
            var all = zones.FirstOrDefault(z => z.Id == PrisonAllId);
            if (all == null || reset)
            {
                if (all != null) zones.Remove(all);
                const float m = 0.5f;   // a bit past the outer walls so doors in them count
                zones.Add(new ZoneDef { Id = PrisonAllId, Name = "Brick City Prison", Sub = "Whole prison", Type = "custom", Preset = "prison", Priority = 3,
                    X = (x0 + x1) / 2f, Z = (z0 + z1) / 2f, Y = (y0 - 1f + y1 + 1f) / 2f, SizeX = x1 - x0 + 2 * m, SizeZ = z1 - z0 + 2 * m, SizeY = y1 - y0 + 2f });
                made++;
            }
            else kept++;
            ZoneGridBuild(); ZonesSave(true);
            Msg(p, "Prison zones: " + made + " made, " + kept + " kept (" + zones.Count(z => z.Preset == "prison") + " in all, default settings). Edit them in /zadmin (search \"F1\", \"Cell\"...). Next: /zone prison doors.");
        }
        static string Slug(string s) { var sb = new System.Text.StringBuilder(); foreach (var c in s.ToLowerInvariant()) sb.Append(char.IsLetterOrDigit(c) ? c : '_'); return System.Text.RegularExpressions.Regex.Replace(sb.ToString(), "_+", "_").Trim('_'); }

        // ---------- door tags (also used by the DOORS window)
        static string TagNorm(string t) { var s = Slug(t ?? ""); return s.Length > 20 ? s.Substring(0, 20) : s; }
        static bool TagAdd(AptDoor d, string t) { t = TagNorm(t); if (t == "" || d.Tags.Contains(t)) return false; d.Tags.Add(t); d.Tags.Sort(); return true; }
        static bool TagDel(AptDoor d, string t) { return d.Tags.Remove(TagNorm(t)); }
        List<string> AllTags() { return apsData.Doors.Values.SelectMany(d => d.Tags).Distinct().OrderBy(t => t).ToList(); }
        // what kind of room a door leads into
        static string PrisonTag(string room)
        {
            Func<string[], bool> has = ws => ws.Any(w => room.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
            if (room.Contains(" Cell ") && !room.Contains("dayroom")) return "cell";
            if (has(new[] { "Solitary" })) return "solitary";
            if (has(new[] { "Warden", "Armory", "Guard post", "Records", "Mail room", "Staff room", "Case managers", "Control room", "Admin lobby" })) return "staff";
            if (has(new[] { "Holding", "Intake", "Strip search", "Lawyer", "Visit", "Phone" })) return "intake";
            if (has(new[] { "Kitchen", "Pantry", "Workshop", "Metal shop", "Laundry", "Linen", "store" })) return "work";
            if (has(new[] { "Infirmary" })) return "medical";
            if (has(new[] { "Hallway", "Stairs" })) return "hallway";
            return "common";
        }
        void PrisonDoorsScan(BasePlayer p)
        {
            var all = zones.FirstOrDefault(z => z.Id == PrisonAllId);
            if (all == null) { Msg(p, "No prison zone yet: run /zone prison first."); return; }
            var rooms = zones.Where(z => z.Preset == "prison" && z.Id != PrisonAllId && z.SizeX > 0).ToList();
            int found = 0, added = 0, rented = 0; var count = new Dictionary<string, int>(); var ids = new List<int>();
            foreach (var bn in BaseNetworkable.serverEntities.ToList())
            {
                var e = bn as global::Door;
                if (e == null || e.net == null || e.IsDestroyed || e.OwnerID != 0 || gateByNet.ContainsKey(e.net.ID.Value)) continue;
                var pos = e.transform.position; if (!Inside(all, pos + Vector3.up)) continue;
                found++;
                // a door sits in a wall: look 0.8 m to each side (the wall itself is in no room zone) and take the smaller room
                var hits = new List<KeyValuePair<ZoneDef, Vector3>>();
                foreach (var dir in new[] { e.transform.forward, -e.transform.forward, e.transform.right, -e.transform.right })
                {
                    var s = pos + Vector3.up + new Vector3(dir.x, 0, dir.z).normalized * 0.8f;
                    var z = rooms.Where(r => Inside(r, s)).OrderBy(r => r.SizeX * r.SizeZ).FirstOrDefault();
                    if (z != null) hits.Add(new KeyValuePair<ZoneDef, Vector3>(z, s));
                }
                var room = hits.OrderBy(h => h.Key.SizeX * h.Key.SizeZ).Select(h => h.Key).FirstOrDefault();
                var outside = hits.OrderByDescending(h => h.Key.SizeX * h.Key.SizeZ).Select(h => h.Value).FirstOrDefault();
                var exit = hits.Count > 1 ? new Vector3(outside.x, pos.y, outside.z) : pos - e.transform.forward * 1.5f;
                var rname = room != null ? room.Name : "Prison";
                int id; AptDoor d;
                if (!(doorByNet.TryGetValue(e.net.ID.Value, out id) && apsData.Doors.TryGetValue(id, out d)))
                {
                    d = AddDoor(e, exit, false); added++;
                    d.Block = rname; var shortName = rname.Length > 3 && rname[0] == 'F' && rname[2] == ' ' ? rname.Substring(3) : rname;
                    var n = apsData.Doors.Values.Count(x => x.Block == rname);
                    d.Label = n > 1 ? shortName + " " + n : shortName;
                }
                if (d.Apt == 0 && d.Owner == 0) d.Cat = "public"; else rented++;
                var tag = PrisonTag(rname); TagAdd(d, "prison"); TagAdd(d, tag);
                count[tag] = (count.ContainsKey(tag) ? count[tag] : 0) + 1;
                DoorApply(d); ids.Add(d.Id);
            }
            ApsSave();
            Log("aps", p.displayName + " scanned the prison: " + found + " doors, " + added + " new");
            Msg(p, found + " door(s) in the prison zone, " + added + " new in APS" + (rented > 0 ? ", " + rented + " rented ones kept their category" : "") + ". Tags: " + string.Join(", ", count.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value).ToArray()) + ". All are also tagged \"prison\".");
            var u = DU(p); u.Cat = "all"; u.Tag = "prison"; u.Find = ""; u.Page = 0; u.Sel = new HashSet<int>(ids); u.Focus = ids.FirstOrDefault();
            DoorsDraw(p);
        }
