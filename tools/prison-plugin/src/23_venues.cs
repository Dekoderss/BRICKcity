        // ======== venues: a public door with a PROFILE (restaurant, store, hotel...) gets its own sky room, built from a saved
        // layout design, with or without the design's interior (furniture). A design with no interior yet is made on the spot:
        // the admin is taken into a fresh copy of the layout, places furniture, types /aps design done and comes back.
        // Door rules used: R["profile"], R["design"], R["interior"] (on/off), R["venue"] (the room's Apt id).

        // profile -> rule presets (key=value); picking a profile sets these on the door, the RULES tab can change them after
        static readonly string[][] VenueProfiles = {
            new[] { "restaurant", "RESTAURANT", "tpin=on,hours=on,clock=server,from=20,to=24,once=on,who=everyone" },
            new[] { "store", "STORE", "tpin=on,hours=on,clock=game,from=8,to=20,once=off,who=everyone" },
            new[] { "hotel", "HOTEL", "tpin=on,hours=off,once=off,who=everyone,fee=50" },
            new[] { "event", "EVENT", "tpin=on,hours=on,clock=server,from=18,to=22,once=on,who=everyone" },
            new[] { "club", "CLUB", "tpin=on,hours=on,clock=server,from=22,to=4,once=off,who=everyone,level=5" },
            new[] { "gym", "GYM", "tpin=on,hours=off,once=off,who=residents,cooldown=300" },
            new[] { "office", "OFFICE", "tpin=on,hours=on,clock=game,from=8,to=18,once=off,who=guards" },
        };
        partial class ApsView { public List<int> VenueNext = new List<int>(); }   // doors to build once the interior is designed
        readonly Dictionary<ulong, Vector3> venueBack = new Dictionary<ulong, Vector3>();
        readonly Dictionary<ulong, int> venueStage = new Dictionary<ulong, int>();

        Design DesignOf(Apt a) { return a == null || a.Design == "" ? null : designs.FirstOrDefault(x => x.Name == a.Design); }
        Design DoorDesign(AptDoor d) { var n = RuleGet(d, "design"); return n == "" ? null : designs.FirstOrDefault(x => x.Name == n); }
        Apt VenueOf(AptDoor d) { int id; Apt a; return int.TryParse(RuleGet(d, "venue"), out id) && apsData.Apts.TryGetValue(id, out a) ? a : null; }
        static string ProfileName(string k) { var p = VenueProfiles.FirstOrDefault(x => x[0] == k); return p != null ? p[1] : "NONE"; }

        void VenueProfile(AptDoor d, string prof)
        {
            var p = VenueProfiles.FirstOrDefault(x => x[0] == prof);
            if (p == null) { d.R.Remove("profile"); d.R["tpin"] = "off"; DoorApply(d); return; }
            if (d.Cat == "apartment" && d.Apt == 0) d.Cat = "public";   // a venue is a public door with a room behind it
            d.R["profile"] = prof;
            foreach (var kv in p[2].Split(',')) { var x = kv.Split('='); RuleSet(d, x[0], x[1]); }
            DoorApply(d);
        }

        // builds (or rebuilds) the door's room; false = the interior is missing and has to be designed first
        bool VenueBuild(BasePlayer admin, AptDoor d)
        {
            var des = DoorDesign(d); if (des == null) { Msg(admin, d.Label + ": pick a layout design first."); return true; }
            bool inside = RuleGet(d, "interior") == "on";
            if (inside && des.Interior.Count == 0) return false;
            VenueRemove(d);
            var a = new Apt { Id = apsData.NextApt++, Door = d.Id, OwnerName = ProfileName(RuleGet(d, "profile")), Size = des.Size, Since = Now(), Slot = FreeSlot(),
                PaidUntil = long.MaxValue / 4, Venue = true, Design = des.Name, Profile = RuleGet(d, "profile"), WithInterior = inside, Exits = 0 };
            foreach (var bp in des.Plan) a.Pieces.Add(new BPiece { X = bp.X, Y = bp.Y, F = bp.F, Rot = bp.Rot, Piece = bp.Piece, Tier = bp.Tier });
            apsData.Apts[a.Id] = a; d.R["venue"] = a.Id.ToString();
            BuildShell(a, null);
            timer.Once(3f, () => { if (apsData.Apts.ContainsKey(a.Id)) SpawnPieces(a, a.Pieces.Where(x => x.Net == 0).ToList()); });
            if (inside) timer.Once(6f, () => { if (apsData.Apts.ContainsKey(a.Id)) SpawnInterior(a, des); });
            Msg(admin, d.Label + ": " + a.OwnerName.ToLower() + " room is being built from " + des.Name + (inside ? " with its interior" : "") + ". E on the door takes players in.");
            Log("aps", admin.displayName + " built venue room for #" + d.Id + " (" + des.Name + ")");
            return true;
        }
        void VenueRemove(AptDoor d)
        {
            var old = VenueOf(d); d.R.Remove("venue"); if (old == null) return;
            foreach (var x in BasePlayer.activePlayerList.Where(x => AptAt(x.transform.position) == old).ToList()) Teleport(x, d.Exit);
            ClearRoom(old, false); RemoveAutoZones(old); apsData.Apts.Remove(old.Id);
        }
        void SpawnInterior(Apt a, Design des) { ServerMgr.Instance.StartCoroutine(SpawnInteriorRoutine(a, des.Interior.ToList())); }
        IEnumerator SpawnInteriorRoutine(Apt a, List<DThing> list)
        {
            var o = Origin(a); int i = 0;
            foreach (var t in list)
            {
                if (unloading) yield break;
                var e = SpawnThing(t.Prefab, o + new Vector3(t.X, t.Y, t.Z), Quaternion.Euler(0f, t.Yaw, 0f), a.BuildingId);
                if (e != null)
                {
                    if (t.Skin != 0) { e.skinID = t.Skin; e.SendNetworkUpdate(); }
                    var ce = e as BaseCombatEntity; if (ce != null) ce.pickup.enabled = false;   // the city's furniture stays put
                    if (e.net != null) protectedNet.Add(e.net.ID.Value);
                }
                if (++i % 8 == 0) yield return CoroutineEx.waitForSeconds(0.1f);
            }
        }

        // ---------- design the interior now: a staging copy of the layout in the sky, the admin goes in
        void VenueStage(BasePlayer p, Design des)
        {
            int old; if (venueStage.TryGetValue(p.userID, out old)) { Msg(p, "You are already designing. /aps design done (save) or /aps design cancel."); return; }
            var a = new Apt { Id = apsData.NextApt++, OwnerName = "DESIGN " + des.Name, Size = des.Size, Since = Now(), Slot = FreeSlot(), PaidUntil = long.MaxValue / 4,
                Venue = true, Staging = true, Design = des.Name };
            foreach (var bp in des.Plan) a.Pieces.Add(new BPiece { X = bp.X, Y = bp.Y, F = bp.F, Rot = bp.Rot, Piece = bp.Piece, Tier = bp.Tier });
            apsData.Apts[a.Id] = a; venueStage[p.userID] = a.Id; venueBack[p.userID] = p.transform.position;
            Close(p, "aps_admin");
            BuildShell(a, p);
            timer.Once(3f, () => { if (apsData.Apts.ContainsKey(a.Id)) SpawnPieces(a, a.Pieces.Where(x => x.Net == 0).ToList()); });
            if (des.Interior.Count > 0) timer.Once(6f, () => { if (apsData.Apts.ContainsKey(a.Id)) SpawnInterior(a, des); });   // editing an existing interior
            Msg(p, "Designing the interior of " + des.Name + ". Place furniture like normal (admin: no limits). /aps design done = save and go back, /aps design cancel = throw away.");
        }
        void VenueDesignCmd(BasePlayer p, string what)
        {
            int id; Apt a;
            if (!venueStage.TryGetValue(p.userID, out id) || !apsData.Apts.TryGetValue(id, out a)) { venueStage.Remove(p.userID); Msg(p, "You are not designing an interior. Start one in APARTMENTS ADMIN > RULES on a door with a profile."); return; }
            if (what != "done" && what != "cancel") { Msg(p, "/aps design done (save) or /aps design cancel."); return; }
            var des = DesignOf(a); int n = 0;
            if (what == "done" && des != null)
            {
                var o = Origin(a); var pieces = new HashSet<ulong>(a.Pieces.SelectMany(x => new[] { x.Net, x.Net2, x.Net3, x.Net4 }));
                des.Interior.Clear();
                foreach (var e in ThingsIn(a))
                {
                    if (e is BuildingBlock || e is DroppedItem || e is DroppedItemContainer || e is BaseCorpse || e is BaseNpc || e.GetParentEntity() != null || pieces.Contains(e.net.ID.Value)) continue;
                    var q = e.transform.position - o;
                    des.Interior.Add(new DThing { Prefab = e.PrefabName, X = q.x, Y = q.y, Z = q.z, Yaw = e.transform.eulerAngles.y, Skin = e.skinID }); n++;
                }
                Save("designs", designs);
                Log("aps", p.displayName + " saved the interior of " + des.Name + " (" + n + " things)");
            }
            venueStage.Remove(p.userID);
            ClearRoom(a, false); RemoveAutoZones(a); apsData.Apts.Remove(a.Id);
            Vector3 back; if (venueBack.TryGetValue(p.userID, out back)) { Teleport(p, back); venueBack.Remove(p.userID); }
            Msg(p, what == "done" ? "Interior of " + (des != null ? des.Name : "?") + " saved: " + n + " things." : "Design thrown away.");
            // doors that were waiting for this interior get their rooms now
            var s = AV(p); var next = s.VenueNext.ToList(); s.VenueNext.Clear();
            if (what == "done") foreach (var did in next) { AptDoor d; if (apsData.Doors.TryGetValue(did, out d)) VenueBuild(p, d); }
            s.Side = "rules"; AaOpen(p);
        }

        // ---------- RULES tab rows for doors that are not apartments: profile, layout, interior, build
        void AaVenueRows(List<string> o, ApsView s, List<AptDoor> ts, Action<string> head, Action<string, string, string, string, bool> row)
        {
            var vs = ts.Where(d => d.Cat != "apartment").ToList(); if (vs.Count == 0) return;
            var f = vs[0]; var des = DoorDesign(f); bool inside = RuleGet(f, "interior") == "on";
            head("PROFILE AND ROOM" + (vs.Count > 1 ? "  (" + vs.Count + " doors)" : ""));
            row("vprof", "Profile (sets its rules)", ProfileName(RuleGet(f, "profile")), "bcp.c aps admin venue profile", RuleGet(f, "profile") != "");
            row("vdes", "Layout design", des != null ? des.Name + " (" + SizeName(des.Size) + ")" : "NONE", "bcp.c aps admin venue design", des != null);
            row("vint", "Interior (furniture)", inside ? "WITH" : "WITHOUT", "bcp.c aps admin venue interior", inside);
            if (des != null) row("vedit", inside && des.Interior.Count == 0 ? "No interior made for " + des.Name + " yet" : "Interior of " + des.Name + ": " + des.Interior.Count + " things",
                AaArmed(s, "vmake") ? "CLICK AGAIN" : des.Interior.Count == 0 ? "DESIGN NOW" : "EDIT", "bcp.c aps admin venue make", inside && des.Interior.Count == 0);
            var built = vs.Count(d => VenueOf(d) != null);
            row("vbuild", "Room: " + built + "/" + vs.Count + " built", built > 0 ? "REBUILD" : "BUILD", "bcp.c aps admin venue build", false);
            if (built > 0) row("vdel", "Remove the room(s)", AaArmed(s, "vdel") ? "CLICK AGAIN" : "REMOVE", "bcp.c aps admin venue remove", false);
        }
        bool AaVenueCmd(BasePlayer p, ApsView s, string what)
        {
            var vs = AaTargets(s).Where(d => d.Cat != "apartment").ToList();
            if (vs.Count == 0) { Msg(p, "Click (or select) a public or shop door first."); return true; }
            var f = vs[0];
            switch (what)
            {
                case "profile":
                {
                    int i = Array.FindIndex(VenueProfiles, x => x[0] == RuleGet(f, "profile"));
                    var next = i + 1 < VenueProfiles.Length ? VenueProfiles[i + 1][0] : "";
                    foreach (var d in vs) VenueProfile(d, next);
                    Msg(p, vs.Count + " door(s) set to " + ProfileName(next) + "."); break;
                }
                case "design":
                {
                    if (designs.Count == 0) { Msg(p, "No layout designs yet: make one with /build (or put them in designs.json)."); break; }
                    var cur = RuleGet(f, "design"); int i = designs.FindIndex(x => x.Name == cur);
                    var next = i + 1 < designs.Count ? designs[i + 1].Name : "";
                    foreach (var d in vs) d.R["design"] = next; break;
                }
                case "interior": { var on = RuleGet(f, "interior") != "on"; foreach (var d in vs) d.R["interior"] = on ? "on" : "off"; break; }
                case "make":
                {
                    var des = DoorDesign(f); if (des == null) { Msg(p, "Pick a layout design first."); break; }
                    if (!AaArm(s, "vmake")) return true;
                    s.VenueNext = vs.Where(d => DoorDesign(d) == des).Select(d => d.Id).ToList();
                    VenueStage(p, des); return false;
                }
                case "build":
                {
                    var missing = vs.Where(d => !VenueBuild(p, d)).ToList();
                    if (missing.Count > 0)
                    {
                        // the interior isn't made yet: the admin is asked to make it now, the rooms follow when it is saved
                        var des = DoorDesign(missing[0]);
                        Msg(p, des.Name + " has no interior yet. Press DESIGN NOW (twice) to make it: you go in, place furniture, /aps design done, and " + missing.Count + " room(s) build after.");
                    }
                    break;
                }
                case "remove": if (!AaArm(s, "vdel")) return true; foreach (var d in vs) VenueRemove(d); Msg(p, "Room(s) removed."); break;
                default: return true;
            }
            Log("aps", p.displayName + " venue " + what + " on " + vs.Count + " door(s)"); return true;
        }
