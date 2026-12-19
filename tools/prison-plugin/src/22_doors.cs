        // Doors: every map door the city manages is an APS door in one of three categories, each with its own rules.
        //  apartment = rentable, leads to a sky room (20_aps.cs);  business = rentable shop, the renter opens it to customers;
        //  public = nobody owns it, the rules decide who opens it (hours, who, wanted, fee...).
        // Admins: /aps select (look at a door, press E; /aps select all = every map door of that kind; /aps select done = add them),
        // then the DOORS window (/doors, /aps admin or the APS card in /bca): door list, category tabs, multi-select, rule list.
        // Players: /mydoors (the APS card in /bc) shows only what they rent or hold a key to, with the owner options.
        // Access: the plugin puts its own code lock on a door (rule "lock") and answers CanUseLockedEntity from the rules;
        // without a lock the door is shut again in OnDoorOpened when the rules say no.

        // key|label|categories (A apartment, P public, B business)|kind|default|choices|hint
        static readonly string[] DoorRuleText =
        {
            "GENERAL|on|Door works|APB|bool|on||Off = closed for everyone but admins.",
            "GENERAL|label|Name|APB|text|||What players see.",
            "GENERAL|block|Block / area|APB|text|||Groups doors in lists.",
            "GENERAL|desc|Description|APB|text|||Shown in the rent window.",
            "GENERAL|unbreakable|Can't be damaged|APB|bool|on||No damage to the door and its lock.",
            "GENERAL|lock|Code lock on the door|APB|bool|on||The city's own lock; the rules decide who opens it. Players can't put locks on city doors.",
            "GENERAL|autoclose|Closes by itself after|PB|int|0|0,3,5,10,20,30|Seconds; 0 = stays open.",
            "GENERAL|log|Keep an entry log|APB|bool|on||Who opened it and who was turned away.",
            "ACCESS|who|Who can open it|P|choice|everyone|everyone,residents,guards,vip,admins,nobody|Residents = anyone who rents a place.",
            "ACCESS|hours|Opening hours|PB|bool|off||Only opens between the hours below (game time).",
            "ACCESS|from|Opens at (hour)|PB|int|8|0,6,7,8,9,10,12,14,16,18,20,22|",
            "ACCESS|to|Closes at (hour)|PB|int|20|2,4,6,12,16,18,20,21,22,23,24|",
            "ACCESS|clock|Opening hours follow|PB|choice|game|game,server|game = Rust day/night clock, server = the server's real clock.",
            "ACCESS|guards|Guards always get in|APB|bool|on||Players with the guard job.",
            "ACCESS|wanted|Keep out at wanted stars|APB|int|0|0,1,2,3,4,5|0 = off.",
            "ACCESS|jailed|Keep out jailed players|APB|bool|on||",
            "ACCESS|level|Minimum level|PB|int|0|0,2,5,10,15,20,30,40|",
            "ACCESS|perm|Permission needed|P|text|||Oxide permission, e.g. brickcityprison.vip. Empty = none.",
            "ACCESS|fee|Entry fee ($)|P|int|0|0,5,10,25,50,100|Paid at most once a minute per door.",
            "ACCESS|cooldown|Seconds between uses|P|int|0|0,5,10,30,60,300|Per player.",
            "ACCESS|combat|No entry right after a fight|AB|bool|on||30 seconds after hitting or being hit.",
            "ACCESS|trespass|Trying it without access is a crime|APB|bool|on||Trespass (try locked door).",
            "ACCESS|alarm|Alert guards when someone tries it|APB|bool|off||Guards online get a chat alert.",
            "ACCESS|openmsg|Message when opened|P|text|||Chat line to whoever opens it.",
            "ACCESS|denymsg|Message when refused|APB|text|||Empty = the plain reason.",
            "RENT|rent|Rent per day ($)|AB|int|0|0,25,50,100,150,200,250,300,400,500,750,1000|0 = default (apartment: by room size, business: $250).",
            "RENT|maxdays|Pay ahead up to (days)|B|int|7|1,3,5,7,14,30|",
            "RENT|grace|Hours to pay before losing it|B|int|24|6,12,24,48,72|",
            "RENT|waitlist|Waitlist when taken|A|bool|on||",
            "APARTMENT|size|Room size|A|choice|apartment|cell,apartment,vip|Starter cell 4x4, loft 6x6 2 floors, penthouse 8x8 3 floors (VIP).",
            "APARTMENT|vip|VIP players only|A|bool|off||",
            "APARTMENT|npc|NPC home (never for rent)|A|bool|off||",
            "APARTMENT|pieces|Building piece limit|A|int|0|0,20,40,60,80,100,150,200|0 = server default (Pieces per home). Skills add to it.",
            "APARTMENT|squares|Room size (floor squares)|A|int|0|0,4,6,8,12,16,20,24,32,48,64|0 = half the lot. The Floor Plan skill adds more.",
            "APARTMENT|storage|Storage points for the renter|A|int|0|0,10,20,30,50,80,120,200|0 = server default (/limits). Storage skills add to it.",
            "APARTMENT|airsafe|Airlock is a safe zone|A|bool|on||Nobody in the airlock gets hurt or hurts anyone.",
            "APARTMENT|airclear|Squares kept clear behind the airlock|A|int|2|0,1,2,3|Nothing can be placed there: no traps at the door.",
            "APARTMENT|keys|Keys the renter can give|A|int|5|0,1,2,3,5,8,10|",
            "APARTMENT|pin|Ally PIN allowed|A|bool|on||",
            "APARTMENT|party|Team walks in without a key|A|bool|on||",
            "APARTMENT|upgrades|Layout changes allowed|A|bool|on||",
            "APARTMENT|exits|Emergency exits allowed|A|bool|on||",
            "APARTMENT|furnish|Furnishing service|A|bool|on||",
            "BUSINESS|owneropen|Renter decides open / closed|B|bool|on||Off = always open to customers.",
            "BUSINESS|customers|Customers when open|B|choice|everyone|everyone,notwanted,vip,residents|",
            "BUSINESS|staff|Staff keys the renter can give|B|int|3|0,1,2,3,5,8|",
            "BUSINESS|rename|Renter can name the shop|B|bool|on||",
            "BUSINESS|knock|Tell the renter about visitors when closed|B|bool|on||",
            "INTERACT|prompt|Rent popup when looked at|A|bool|on||Off = no RENT popup and E does nothing on a free door.",
            "INTERACT|tpin|E takes them inside (teleport)|PB|bool|off||E on the door = teleport to the inside spot (APARTMENTS ADMIN > RULES > SET INSIDE SPOT). Outside opening hours E does nothing.",
            "INTERACT|once|Only once per 24 h (a shift)|PB|bool|off||With E takes them inside: each player gets in once a day.",
            "INTERACT|pickable|Can be lockpicked (E with a lockpick)|APB|bool|off||Players without access press E holding a lockpick (cfg Lockpicks).",
            "INTERACT|picklevel|Lockpick difficulty|APB|int|2|1,2,3|1 = 3 easy pins, 3 = 5 hard pins.",
            "INTERACT|pickalarm|Tell the renter about a pick attempt|APB|bool|on||",
            "INTERACT|pickin|A picked apartment lets them in|A|bool|on||Off = the lock clicks but the room stays shut.",
        };
        class DoorRule { public string Group, Key, Label, Cats, Kind, Def, Hint; public string[] Opts; }
        static readonly List<DoorRule> DoorRules = DoorRuleText.Select(s => s.Split('|')).Select(f => new DoorRule { Group = f[0], Key = f[1], Label = f[2], Cats = f[3], Kind = f[4], Def = f[5], Opts = f[6] == "" ? new string[0] : f[6].Split(','), Hint = f[7] }).ToList();
        static string CatLetter(string cat) { return cat == "public" ? "P" : cat == "business" ? "B" : "A"; }
        static bool RuleFits(DoorRule r, AptDoor d) { return r.Cats.Contains(CatLetter(d.Cat)); }
        static string CatName(string c) { return c == "public" ? "Public" : c == "business" ? "Business" : "Apartment"; }

        // rules that live in the door's own fields
        string RuleGet(AptDoor d, string key)
        {
            switch (key)
            {
                case "on": return d.Enabled ? "on" : "off";
                case "label": return d.Label;
                case "block": return d.Block;
                case "desc": return d.Desc;
                case "rent": return d.Rent.ToString();
                case "size": return d.Type;
                case "npc": return d.NpcHome ? "on" : "off";
            }
            string v; if (d.R.TryGetValue(key, out v)) return v;
            var r = DoorRules.FirstOrDefault(x => x.Key == key); return r != null ? r.Def : "";
        }
        void RuleSet(AptDoor d, string key, string v)
        {
            switch (key)
            {
                case "on": d.Enabled = v == "on"; break;
                case "label": if (v != "") d.Label = v.Length > 24 ? v.Substring(0, 24) : v; break;
                case "block": d.Block = v; break;
                case "desc": d.Desc = v.Length > 200 ? v.Substring(0, 200) : v; break;
                case "rent": int r; if (int.TryParse(v, out r)) d.Rent = Mathf.Clamp(r, 0, 100000); break;
                case "size": if (new[] { "cell", "apartment", "vip" }.Contains(v)) d.Type = v; break;
                case "npc": if (d.Apt == 0) d.NpcHome = v == "on"; break;
                default:
                    var rule = DoorRules.FirstOrDefault(x => x.Key == key); if (rule == null) return;
                    if (v == rule.Def) d.R.Remove(key); else d.R[key] = v; break;
            }
        }
        bool RB(AptDoor d, string key) { return RuleGet(d, key) == "on"; }
        int RI(AptDoor d, string key) { int n; return int.TryParse(RuleGet(d, key), out n) ? n : 0; }

        // ---------- the door entity, its lock and protection
        readonly Dictionary<int, global::Door> doorEnt = new Dictionary<int, global::Door>();
        readonly HashSet<ulong> cityLocks = new HashSet<ulong>();
        void DoorApply(AptDoor d)
        {
            global::Door e; if (!doorEnt.TryGetValue(d.Id, out e) || e == null || e.IsDestroyed || e.net == null) return;
            if (RB(d, "unbreakable")) protectedNet.Add(e.net.ID.Value); else protectedNet.Remove(e.net.ID.Value);
            var have = e.GetSlot(BaseEntity.Slot.Lock);
            if (RB(d, "lock"))
            {
                var l = have as CodeLock;
                if (l == null)
                {
                    if (have != null && !have.IsDestroyed) have.Kill();
                    l = GameManager.server.CreateEntity("assets/prefabs/locks/keypad/lock.code.prefab", Vector3.zero, Quaternion.identity) as CodeLock;
                    if (l == null) return;
                    l.gameObject.Identity();
                    l.SetParent(e, e.GetSlotAnchorName(BaseEntity.Slot.Lock));
                    LockSpot(d, l);
                    l.Spawn(); e.SetSlot(BaseEntity.Slot.Lock, l);
                    l.code = UnityEngine.Random.Range(1000, 10000).ToString();   // nobody knows it: the rules open the door
                }
                if (!doorPlaces.Values.Any(x => x.Id == d.Id && x.Lock)) LockSpot(d, l);
                l.whitelistPlayers.Clear(); l.guestPlayers.Clear(); l.SetFlag(BaseEntity.Flags.Locked, true); l.SendNetworkUpdate();
                cityLocks.Add(l.net.ID.Value); if (RB(d, "unbreakable")) protectedNet.Add(l.net.ID.Value);
            }
            else if (have != null && have.net != null && cityLocks.Remove(have.net.ID.Value)) { protectedNet.Remove(have.net.ID.Value); have.Kill(); e.SetSlot(BaseEntity.Slot.Lock, null); }
        }
        // shortcut: flip turns the lock 180 around the bone's Y; the lock model's facing axis is a guess, check in game
        static void LockSpot(AptDoor d, BaseEntity l)
        {
            l.transform.localPosition = d.LSet ? new Vector3(d.LX, d.LY, d.LZ) : Vector3.zero;
            l.transform.localRotation = d.LSet && d.LFlip ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
        }

        // ---------- MOVE EXIT / MOVE LOCK: the admin is taken to the door's exit, aims, presses E to save
        class DoorPlace { public int Id; public bool Lock; public List<int> Also = new List<int>(); public Timer T; public Vector3 Hit, Normal; public bool Has; }
        readonly Dictionary<ulong, DoorPlace> doorPlaces = new Dictionary<ulong, DoorPlace>();
        void PlaceStart(BasePlayer p, AptDoor d, bool lockMode)
        {
            PlaceStop(p, false);
            global::Door e; doorEnt.TryGetValue(d.Id, out e);
            if (lockMode && (e == null || e.IsDestroyed || !(e.GetSlot(BaseEntity.Slot.Lock) is CodeLock))) { Msg(p, "That door has no city lock (rule \"Code lock on the door\" is off)."); return; }
            var k = new DoorPlace { Id = d.Id, Lock = lockMode };
            if (lockMode) k.Also = Targets(DU(p)).Where(x => x.Id != d.Id).Select(x => x.Id).ToList();   // the other ticked doors get the same spot on E
            doorPlaces[p.userID] = k;
            CuiHelper.DestroyUi(p, "bcp.doors"); CloseTop(p);
            Teleport(p, d.Exit);
            Msg(p, lockMode ? "MOVE LOCK for " + d.Label + (k.Also.Count > 0 ? " (+" + k.Also.Count + " ticked doors)" : "") + ": aim at the door, the lock follows. E = save, /doors = cancel." : "MOVE EXIT for " + d.Label + ": aim where players should come out (green ball). E = save, /doors = cancel.");
            k.T = timer.Every(0.1f, () => PlaceTick(p, k));
            timer.Once(180f, () => { DoorPlace cur; if (doorPlaces.TryGetValue(p.userID, out cur) && cur == k) { PlaceStop(p, true); Msg(p, "Placing timed out, nothing saved."); } });
        }
        void PlaceTick(BasePlayer p, DoorPlace k)
        {
            AptDoor d; global::Door e;
            if (p == null || !p.IsConnected || !apsData.Doors.TryGetValue(k.Id, out d)) { PlaceStop(p, true); return; }
            doorEnt.TryGetValue(k.Id, out e);
            var l = e != null ? e.GetSlot(BaseEntity.Slot.Lock) : null;
            k.Has = false;
            foreach (var h in Physics.RaycastAll(p.eyes.HeadRay(), 15f, LookMask, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                var he = h.GetEntity();
                if (he == p || (l != null && he == l)) continue;
                if (k.Lock && he != e) break;   // the lock only sits on its own door
                k.Hit = h.point; k.Normal = h.normal; k.Has = true; break;
            }
            if (!k.Lock) { if (k.Has && p.IsAdmin) p.SendConsoleCommand("ddraw.sphere", 0.15f, Color.green, k.Hit, 0.25f); return; }
            if (!k.Has || l == null) return;
            var bone = l.transform.parent; if (bone == null) return;
            l.transform.localPosition = bone.InverseTransformPoint(k.Hit + k.Normal * 0.03f);
            l.transform.localRotation = Vector3.Dot(k.Normal, bone.forward) < 0 ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            l.SendNetworkUpdate_Position();
        }
        bool PlaceUse(BasePlayer p)
        {
            DoorPlace k; AptDoor d; if (!doorPlaces.TryGetValue(p.userID, out k)) return false;
            if (!apsData.Doors.TryGetValue(k.Id, out d)) { PlaceStop(p, true); return true; }
            if (!k.Has) { Msg(p, k.Lock ? "Aim at the door itself." : "Aim at the ground."); return true; }
            if (k.Lock)
            {
                global::Door e; doorEnt.TryGetValue(k.Id, out e); var l = e != null ? e.GetSlot(BaseEntity.Slot.Lock) : null;
                if (l == null || l.transform.parent == null) { PlaceStop(p, true); return true; }
                var lp = l.transform.localPosition; d.LX = lp.x; d.LY = lp.y; d.LZ = lp.z; d.LSet = true; d.LFlip = l.transform.localRotation != Quaternion.identity;
                int n = 0; foreach (var id in k.Also) { AptDoor o2; if (!apsData.Doors.TryGetValue(id, out o2)) continue; o2.LX = d.LX; o2.LY = d.LY; o2.LZ = d.LZ; o2.LSet = true; o2.LFlip = d.LFlip; DoorApply(o2); n++; }
                Msg(p, "Lock spot saved for " + d.Label + (n > 0 ? " and " + n + " other ticked door(s)" : "") + ".");
            }
            else { var x = k.Hit + Vector3.up * 0.1f; d.EX = x.x; d.EY = x.y; d.EZ = x.z; Msg(p, "Exit spot saved for " + d.Label + ". COPY EXIT gives the ticked doors the same spot."); }
            DoorLog(d, (k.Lock ? "Lock" : "Exit") + " moved by " + p.displayName);
            PlaceStop(p, false); ApsSave();
            DU(p).Focus = d.Id; DoorsDraw(p);
            return true;
        }
        void PlaceStop(BasePlayer p, bool revert)
        {
            DoorPlace k; if (p == null || !doorPlaces.TryGetValue(p.userID, out k)) return;
            doorPlaces.Remove(p.userID); if (k.T != null) k.T.Destroy();
            AptDoor d; if (revert && apsData.Doors.TryGetValue(k.Id, out d)) DoorApply(d);
        }
        // copy the focused door's exit / lock spot to the other ticked doors, each measured from its own door
        void CopySpot(BasePlayer p, DoorUi u, bool lockSpot)
        {
            AptDoor src; global::Door se;
            if (!apsData.Doors.TryGetValue(u.Focus, out src)) { Msg(p, "Click the door to copy from first."); return; }
            var to = Targets(u).Where(d => d.Id != src.Id).ToList();
            if (to.Count == 0) { Msg(p, "Tick the doors to copy to (the door you're looking at is the source)."); return; }
            if (!lockSpot && (!doorEnt.TryGetValue(src.Id, out se) || se == null || se.IsDestroyed)) { Msg(p, src.Label + " has no door on the map right now."); return; }
            doorEnt.TryGetValue(src.Id, out se);
            int n = 0;
            foreach (var d in to)
            {
                if (lockSpot) { d.LX = src.LX; d.LY = src.LY; d.LZ = src.LZ; d.LSet = src.LSet; d.LFlip = src.LFlip; DoorApply(d); n++; continue; }
                global::Door te; if (!doorEnt.TryGetValue(d.Id, out te) || te == null || te.IsDestroyed) continue;
                var w = te.transform.TransformPoint(se.transform.InverseTransformPoint(src.Exit)); d.EX = w.x; d.EY = w.y; d.EZ = w.z; n++;
            }
            Msg(p, (lockSpot ? "Lock spot" : "Exit spot") + " of " + src.Label + " copied to " + n + " door(s).");
        }

        AptDoor DoorOfLock(BaseLock l)
        {
            var e = l != null ? l.GetParentEntity() as global::Door : null; int id; AptDoor d;
            return e != null && e.net != null && doorByNet.TryGetValue(e.net.ID.Value, out id) && apsData.Doors.TryGetValue(id, out d) ? d : null;
        }

        object CanUseLockedEntity(BasePlayer p, BaseLock l)
        {
            if (p == null || l == null) return null;
            var d = DoorOfLock(l); if (d == null) return null;
            var de = l.GetParentEntity() as global::Door; if (de != null && de.IsOpen()) return true;   // closing is always fine
            if (d.Cat != "apartment" && RB(d, "tpin") && !IsAdmin(p)) return false;   // E teleports inside instead (AaTryEnter)
            if (d.Cat == "apartment")
            {
                if (!d.Enabled || d.NpcHome) { Msg(p, d.NpcHome ? "Somebody lives here. No answer." : "This door is closed for now."); return IsAdmin(p) ? (object)true : false; }
                var apt = AptOfDoor(d);
                if (apt == null) { AV(p).Door = d.Id; Open(p, "aps_rent"); return false; }
                if (CanEnter(apt, p.userID) || IsAdmin(p)) return true;
                DoorRefused(p, d, d.Label + " is rented by " + apt.OwnerName + ". Know the ally PIN? /aps knock " + d.Id + " <pin>");
                var owner = BasePlayer.FindByID(apt.Owner); if (owner != null) Msg(owner, p.displayName + " knocked on your door.");
                return false;
            }
            var why = DoorDeny(p, d);
            if (why == "FREE") { BizOffer(p, d); return false; }
            if (why != null) { DoorRefused(p, d, why); return false; }
            DoorAllowed(p, d);
            return true;
        }
        object OnCodeEntered(CodeLock l, BasePlayer p, string code) { return l != null && l.net != null && cityLocks.Contains(l.net.ID.Value) ? (object)true : null; }
        object CanChangeCode(BasePlayer p, CodeLock l, string code, bool guest) { return l != null && l.net != null && cityLocks.Contains(l.net.ID.Value) ? (object)false : null; }
        object CanPickupLock(BasePlayer p, BaseLock l) { return l != null && l.net != null && cityLocks.Contains(l.net.ID.Value) ? (object)false : null; }
        object CanDeployItem(BasePlayer p, Deployer dep, NetworkableId id)
        {
            var t = BaseNetworkable.serverEntities.Find(id) as global::Door;
            if (t == null || t.net == null) return null;
            if (protectedNet.Contains(t.net.ID.Value) && !doorByNet.ContainsKey(t.net.ID.Value)) { Msg(p, "The airlock door stays open to everyone: no locks on it."); return false; }
            if (!doorByNet.ContainsKey(t.net.ID.Value)) return null;
            Msg(p, "City doors have their own lock. Renters manage it in /mydoors.");
            return false;
        }

        // the doors that aren't apartments, when they open (also without a lock: then it is shut again if the rules say no)
        void DoorOpenedOther(BasePlayer p, global::Door door, AptDoor d)
        {
            if (RB(d, "tpin") && !IsAdmin(p)) { door.SetOpen(false); return; }
            var locked = door.GetSlot(BaseEntity.Slot.Lock) != null && cityLocks.Contains(door.GetSlot(BaseEntity.Slot.Lock).net.ID.Value);
            if (!locked)
            {
                var why = DoorDeny(p, d);
                if (why != null) { door.SetOpen(false); if (why == "FREE") BizOffer(p, d); else DoorRefused(p, d, why); return; }
                DoorAllowed(p, d);
            }
            var secs = RI(d, "autoclose");
            if (secs > 0) timer.Once(secs, () => { if (door != null && !door.IsDestroyed && door.IsOpen()) door.SetOpen(false); });
        }

        // null = may open; "FREE" = a business nobody rents; else the reason
        readonly Dictionary<string, long> doorPaid = new Dictionary<string, long>(), doorUsed = new Dictionary<string, long>();
        string DoorDeny(BasePlayer p, AptDoor d)
        {
            if (IsAdmin(p)) return null;
            if (!d.Enabled) return "This door is closed for now.";
            if (RB(d, "guards") && permission.UserHasPermission(p.UserIDString, PermGuard)) return null;
            if (d.Cat == "business" && (d.Owner == p.userID || d.Keys.Contains(p.userID))) return null;
            if (RB(d, "jailed") && IsJailed(p.userID)) return "Not while you're in jail.";
            var ws = RI(d, "wanted"); if (ws > 0 && D(p).Stars >= ws) return "Wanted players are kept out.";
            if (RB(d, "combat") && InCombat(p)) return "You were just in a fight. Not now.";
            if (d.Cat == "business")
            {
                if (d.Owner == 0) return "FREE";
                var name = d.ShopName != "" ? d.ShopName : d.Label;
                if (RB(d, "owneropen") && !d.ShopOpen) return name + " is closed.";
                if (RB(d, "hours") && !InHours(d)) return name + " is open " + RI(d, "from") + ":00 - " + RI(d, "to") + ":00.";
                switch (RuleGet(d, "customers"))
                {
                    case "notwanted": if (D(p).Stars > 0) return name + " doesn't serve wanted players."; break;
                    case "vip": if (!IsVip(p)) return name + " is for VIP customers."; break;
                    case "residents": if (AptOf(p.userID) == null) return name + " is for residents only."; break;
                }
                return null;
            }
            // public
            if (RB(d, "hours") && !InHours(d)) return "Open " + RI(d, "from") + ":00 - " + RI(d, "to") + ":00" + (RuleGet(d, "clock") == "server" ? "." : " (game time).");
            switch (RuleGet(d, "who"))
            {
                case "residents": if (AptOf(p.userID) == null && !apsData.Apts.Values.Any(a => a.Keys.ContainsKey(p.userID))) return "Residents only."; break;
                case "guards": return "Guards only.";
                case "vip": if (!IsVip(p)) return "VIP only."; break;
                case "admins": return "Staff only.";
                case "nobody": return "This door stays shut.";
            }
            if (D(p).Level < RI(d, "level")) return "You need level " + RI(d, "level") + ".";
            var perm = RuleGet(d, "perm"); if (perm != "" && !permission.UserHasPermission(p.UserIDString, perm)) return "You don't have access.";
            var key = p.userID + ":" + d.Id; long t;
            var cd = RI(d, "cooldown"); if (cd > 0 && doorUsed.TryGetValue(key, out t) && Now() - t < cd) return "Wait " + (cd - (Now() - t)) + " s.";
            var fee = RI(d, "fee");
            if (fee > 0 && !(doorPaid.TryGetValue(key, out t) && Now() - t < 60))
            {
                if (!TakeCash(p, fee, "door fee " + d.Label)) return "Entry costs " + Money(fee) + ".";
                doorPaid[key] = Now(); Msg(p, "Paid " + Money(fee) + " to go through " + d.Label + ".");
            }
            return null;
        }
        bool InHours(AptDoor d) { float h = RuleGet(d, "clock") == "server" ? DateTime.Now.Hour + DateTime.Now.Minute / 60f : GameHour(); int a = RI(d, "from"), b = RI(d, "to"); return a <= b ? h >= a && h < b : h >= a || h < b; }

        void DoorAllowed(BasePlayer p, AptDoor d)
        {
            doorUsed[p.userID + ":" + d.Id] = Now();
            var m = RuleGet(d, "openmsg"); if (m != "" && d.Cat == "public") Msg(p, m);
            DoorLog(d, p.displayName + " came in");
        }
        void DoorRefused(BasePlayer p, AptDoor d, string why)
        {
            var m = RuleGet(d, "denymsg"); Msg(p, m != "" ? m : why);
            DoorLog(d, p.displayName + " was turned away");
            Interface.CallHook("OnBcDoorTried", p, doorEnt.ContainsKey(d.Id) ? doorEnt[d.Id] : null, false);
            if (RB(d, "trespass")) ReportCrime(p, "act.trespass.try_locked_door");
            if (RB(d, "alarm")) foreach (var g in BasePlayer.activePlayerList.Where(x => permission.UserHasPermission(x.UserIDString, PermGuard))) Msg(g, "ALARM: " + p.displayName + " tried " + d.Label + " (" + d.Block + ").");
            if (d.Cat == "business" && d.Owner != 0 && RB(d, "knock")) { var o = BasePlayer.FindByID(d.Owner); if (o != null) Msg(o, p.displayName + " is at " + (d.ShopName != "" ? d.ShopName : d.Label) + "."); }
        }
        void DoorLog(AptDoor d, string text)
        {
            if (!RB(d, "log")) return;
            d.Log.Insert(0, DateTime.Now.ToString("MMM dd HH:mm", CultureInfo.InvariantCulture).ToUpperInvariant() + "|" + text);
            if (d.Log.Count > 30) d.Log.RemoveAt(30);
        }

        // ---------- businesses: rent, keys, open / closed
        int BizRent(AptDoor d) { return d.Rent > 0 ? d.Rent : 250; }
        void BizOffer(BasePlayer p, AptDoor d)
        {
            if (!d.Enabled) { Msg(p, "This shop is closed for now."); return; }
            AV(p).Door = d.Id; MyDoorsDraw(p, d.Id);
        }
        void BizRentDays(BasePlayer p, AptDoor d, int days)
        {
            if (d.Cat != "business" || !d.Enabled) return;
            if (d.Owner != 0 && d.Owner != p.userID) { Msg(p, d.Label + " is already rented."); return; }
            if (d.Owner == 0 && apsData.Doors.Values.Count(x => x.Owner == p.userID) >= 2) { Msg(p, "You already run 2 businesses."); return; }
            long from = Math.Max(d.Owner == p.userID ? d.PaidUntil : 0, Now()), max = Now() + RI(d, "maxdays") * 86400L;
            days = Math.Min(days, (int)((max - from) / 86400)); if (days <= 0) { Msg(p, "You can pay at most " + RI(d, "maxdays") + " days ahead."); return; }
            long cost = (long)BizRent(d) * days;
            if (!TakeCash(p, cost, "business rent " + d.Label)) { Msg(p, "Not enough cash: " + days + " day(s) cost " + Money(cost) + "."); return; }
            var fresh = d.Owner == 0;
            if (fresh) { d.Owner = p.userID; d.OwnerName = p.displayName; d.Keys.Clear(); d.ShopOpen = false; d.ShopName = ""; d.Since = Now(); }
            d.PaidUntil = from + days * 86400L; d.Overdue = 0; RentPaid(p.userID, p.displayName, cost);
            DoorLog(d, (fresh ? "Rented by " : "Rent paid by ") + p.displayName + " +" + days + "d");
            Msg(p, (fresh ? "You run " + d.Label + " now. Open it to customers in /mydoors." : "Paid " + days + " day(s).") + " Rent runs until " + Date(d.PaidUntil) + ".");
            Log("aps", p.displayName + (fresh ? " rented business " : " paid business ") + d.Label); ApsSave();
        }
        void BizRelease(AptDoor d, string why)
        {
            var o = BasePlayer.FindByID(d.Owner); if (o != null) Msg(o, "You lost " + d.Label + " (" + why + ").");
            Log("aps", d.Label + " business released: " + d.OwnerName + " (" + why + ")");
            DoorLog(d, "Released (" + why + ")");
            d.Owner = 0; d.OwnerName = ""; d.Keys.Clear(); d.ShopOpen = false; d.ShopName = ""; d.PaidUntil = 0; d.Overdue = 0;
            global::Door e; if (doorEnt.TryGetValue(d.Id, out e) && e != null && !e.IsDestroyed && e.IsOpen()) e.SetOpen(false);
        }
        void BizTick60()
        {
            var now = Now();
            foreach (var d in apsData.Doors.Values.Where(x => x.Cat == "business" && x.Owner != 0))
            {
                if (d.PaidUntil < now && d.Overdue == 0)
                {
                    d.Overdue = now; var o = BasePlayer.FindByID(d.Owner);
                    if (o != null) Msg(o, "Rent for " + d.Label + " ran out. Pay within " + RI(d, "grace") + " h in /mydoors or you lose it.");
                }
                if (d.Overdue > 0 && now - d.Overdue > RI(d, "grace") * 3600L) BizRelease(d, "rent not paid");
            }
        }

        // ---------- /aps select: pick doors by looking at them and pressing E
        class DoorPick { public HashSet<ulong> Nets = new HashSet<ulong>(); public string Prefab = ""; }
        readonly Dictionary<ulong, DoorPick> doorPicks = new Dictionary<ulong, DoorPick>();
        bool DoorPickUse(BasePlayer p)
        {
            if (PlaceUse(p)) return true;
            DoorPick k; if (!doorPicks.TryGetValue(p.userID, out k)) return false;
            var e = LookAt(p, 8f) as global::Door; if (e == null || e.net == null) return false;
            if (gateByNet.ContainsKey(e.net.ID.Value)) { Msg(p, "That's an apartment's own gate."); return true; }
            k.Prefab = e.PrefabName;
            if (p.serverInput.IsDown(BUTTON.SPRINT)) { CmdDoorSelect(p, new[] { "all" }); return true; }   // SHIFT + E: every map door of this kind
            if (k.Nets.Remove(e.net.ID.Value)) Msg(p, "Unselected. " + k.Nets.Count + " door(s) selected.");
            else { k.Nets.Add(e.net.ID.Value); MarkerShow(p, e.transform.position, "goal", 60f); Msg(p, "Selected" + (doorByNet.ContainsKey(e.net.ID.Value) ? " (already a city door)" : "") + ". " + k.Nets.Count + " door(s). E on more, SHIFT + E = every door like it, /aps select done = add them."); }
            return true;
        }
        void CmdDoorSelect(BasePlayer p, string[] a)
        {
            DoorPick k; doorPicks.TryGetValue(p.userID, out k);
            switch (Arg(a, 0))
            {
                case "":
                case "start":
                    doorPicks[p.userID] = new DoorPick(); CloseTop(p); CuiHelper.DestroyUi(p, "bcp.doors");
                    Msg(p, "DOOR SELECT: look at a door and press E (again = unselect). SHIFT + E or /aps select all = every map door of that kind, /aps select near 30 = within 30 m, /aps select done [apartment|public|business] = add them, /aps select cancel.");
                    return;
                case "cancel": doorPicks.Remove(p.userID); Msg(p, "Door select cancelled."); return;
                case "clear": if (k != null) k.Nets.Clear(); Msg(p, "Selection cleared."); return;
                case "all":
                case "near":
                {
                    if (k == null) { doorPicks[p.userID] = k = new DoorPick(); }
                    var look = LookAt(p, 8f) as global::Door; if (look != null) k.Prefab = look.PrefabName;
                    if (k.Prefab == "") { global::Door fe; int fid = AV(p).AdminSel != 0 ? AV(p).AdminSel : DU(p).Focus; if (doorEnt.TryGetValue(fid, out fe) && fe != null && !fe.IsDestroyed) k.Prefab = fe.PrefabName; }
                    if (k.Prefab == "") { Msg(p, "Look at a door first (or select one with E)."); return; }
                    float range = 0; if (Arg(a, 0) == "near" && !float.TryParse(Arg(a, 1, "30"), NumberStyles.Float, CultureInfo.InvariantCulture, out range)) range = 30;
                    int before = k.Nets.Count;
                    foreach (var bn in BaseNetworkable.serverEntities)
                    {
                        var e = bn as global::Door;
                        if (e == null || e.net == null || e.PrefabName != k.Prefab || e.OwnerID != 0 || gateByNet.ContainsKey(e.net.ID.Value) || e.transform.position.y > cfg.SkyHeight - 50f) continue;
                        if (range > 0 && Dist(e.transform.position, p.transform.position) > range) continue;
                        k.Nets.Add(e.net.ID.Value);
                    }
                    Msg(p, "Added " + (k.Nets.Count - before) + " map door(s) like that one" + (range > 0 ? " within " + range + " m" : " on the whole map") + ". " + k.Nets.Count + " selected. /aps select done to add them.");
                    return;
                }
                case "done":
                {
                    if (k == null || k.Nets.Count == 0) { Msg(p, "Nothing selected. /aps select, then look at a door and press E."); return; }
                    var cat = new[] { "apartment", "public", "business" }.Contains(Arg(a, 1)) ? Arg(a, 1) : "";
                    var ids = new List<int>(); int added = 0;
                    foreach (var net in k.Nets)
                    {
                        var e = BaseNetworkable.serverEntities.Find(new NetworkableId(net)) as global::Door; if (e == null) continue;
                        int id; AptDoor d;
                        if (doorByNet.TryGetValue(net, out id) && apsData.Doors.TryGetValue(id, out d)) { }
                        else { d = AddDoor(e, e.transform.position - e.transform.forward * 1.5f, false); added++; }
                        if (cat != "" && d.Apt == 0 && d.Owner == 0) d.Cat = cat;
                        DoorApply(d); ids.Add(d.Id);
                    }
                    doorPicks.Remove(p.userID); ApsSave();
                    Msg(p, ids.Count + " door(s) ready (" + added + " new). Set their category and rules on the right.");
                    var u = DU(p); u.Sel = new HashSet<int>(ids); u.Focus = ids.FirstOrDefault(); u.Cat = "all"; u.Page = 0;
                    DoorsDraw(p); return;
                }
            }
            Msg(p, "/aps select [all | near <m> | done [apartment|public|business] | clear | cancel]");
        }

        // ---------- admin window
        class DoorUi { public string Cat = "all", Find = "", Sure = "", Tag = ""; public int Focus, Page; public HashSet<int> Sel = new HashSet<int>(); }
        readonly Dictionary<ulong, DoorUi> doorUis = new Dictionary<ulong, DoorUi>();
        DoorUi DU(BasePlayer p) { DoorUi u; if (!doorUis.TryGetValue(p.userID, out u)) doorUis[p.userID] = u = new DoorUi(); return u; }
        void DoorsInit() { Route("doors", CmdDoors, true); Route("mydoors", CmdMyDoors); }
        List<AptDoor> DoorList(DoorUi u)
        {
            IEnumerable<AptDoor> q = apsData.Doors.Values;
            if (u.Cat != "all") q = q.Where(d => d.Cat == u.Cat);
            if (u.Tag != "") q = q.Where(d => d.Tags.Contains(u.Tag));
            if (u.Find != "") q = q.Where(d => (string.Join(" ", d.Tags.ToArray()) + " " + d.Label + " " + d.Block + " " + d.OwnerName + " " + d.ShopName + " #" + d.Id + " " + (AptOfDoor(d) != null ? AptOfDoor(d).OwnerName : "")).IndexOf(u.Find, StringComparison.OrdinalIgnoreCase) >= 0);
            return q.OrderBy(d => d.Block).ThenBy(d => d.Label).ToList();
        }
        List<AptDoor> Targets(DoorUi u)
        {
            AptDoor f; apsData.Doors.TryGetValue(u.Focus, out f);
            if (u.Sel.Count > 0 && (f == null || u.Sel.Contains(u.Focus))) return u.Sel.Select(id => { AptDoor d; return apsData.Doors.TryGetValue(id, out d) ? d : null; }).Where(d => d != null).ToList();
            return f != null ? new List<AptDoor> { f } : new List<AptDoor>();
        }
        string DoorStatus(AptDoor d)
        {
            if (!d.Enabled) return "OFF";
            if (d.Cat == "public") return Up(RuleGet(d, "who") == "everyone" ? "open" : RuleGet(d, "who"));
            if (d.Cat == "business") return d.Owner == 0 ? "FREE" : d.Overdue > 0 ? "OVERDUE" : d.ShopOpen ? "OPEN" : "CLOSED";
            return Status(d);
        }

        void CmdDoors(BasePlayer p, string[] a)
        {
            var u = DU(p); var sure = u.Sure; u.Sure = "";
            PlaceStop(p, true);
            var ts = Targets(u);
            switch (Arg(a, 0))
            {
                case "back": CuiHelper.DestroyUi(p, "bcp.doors"); Open(p, "hub_admin"); return;
                case "close": CuiHelper.DestroyUi(p, "bcp.doors"); return;
                case "select": CmdDoorSelect(p, a.Skip(1).ToArray()); return;
                case "cat": u.Cat = Arg(a, 1, "all"); u.Page = 0; break;
                case "find": u.Find = Rest(a, 1); break;
                case "focus": u.Focus = ArgInt(a, 1); break;
                case "pick": { var id = ArgInt(a, 1); if (!u.Sel.Remove(id)) u.Sel.Add(id); u.Focus = id; break; }
                case "selall": foreach (var d in DoorList(u)) u.Sel.Add(d.Id); break;
                case "selnone": u.Sel.Clear(); break;
                case "prison": PrisonDoorsScan(p); return;
                case "tagfilter":   // one cycling button: all -> each tag -> all
                {
                    var tags = AllTags(); var want = TagNorm(Rest(a, 1));
                    u.Tag = want != "" ? want : tags.Count == 0 ? "" : u.Tag == "" ? tags[0] : tags.IndexOf(u.Tag) + 1 < tags.Count ? tags[tags.IndexOf(u.Tag) + 1] : "";
                    u.Page = 0; break;
                }
                case "tagsel": if (u.Tag != "") { u.Sel = new HashSet<int>(apsData.Doors.Values.Where(d => d.Tags.Contains(u.Tag)).Select(d => d.Id)); u.Focus = u.Sel.FirstOrDefault(); Msg(p, "Tag group \"" + u.Tag + "\": " + u.Sel.Count + " door(s) ticked. Rule changes now go to all of them."); } else Msg(p, "Pick a tag first (TAG button)."); break;
                case "tag":
                {
                    var t = TagNorm(Rest(a, 2)); if (t == "") break; int n = 0;
                    foreach (var d in ts) if (Arg(a, 1) == "add" ? TagAdd(d, t) : TagDel(d, t)) n++;
                    if (Arg(a, 1) != "add" && u.Tag == t && !apsData.Doors.Values.Any(d => d.Tags.Contains(t))) u.Tag = "";
                    Msg(p, "Tag \"" + t + "\" " + (Arg(a, 1) == "add" ? "added to " : "removed from ") + n + " door(s).");
                    break;
                }
                case "setcat":
                {
                    var c = Arg(a, 1); if (!new[] { "apartment", "public", "business" }.Contains(c)) break; int skip = 0;
                    foreach (var d in ts) { if (d.Apt != 0 || d.Owner != 0) { skip++; continue; } d.Cat = c; DoorApply(d); }
                    if (skip > 0) Msg(p, skip + " door(s) are rented and kept their category. Evict or release them first.");
                    break;
                }
                case "rule":
                {
                    var r = DoorRules.FirstOrDefault(x => x.Key == Arg(a, 1)); if (r == null) break;
                    foreach (var d in ts.Where(d => RuleFits(r, d)))
                    {
                        var cur = RuleGet(d, r.Key); string nv = cur;
                        if (r.Kind == "bool") nv = cur == "on" ? "off" : "on";
                        else if (Arg(a, 2) == "set") nv = Rest(a, 3);
                        else if (r.Opts.Length > 0) { var i = Array.IndexOf(r.Opts, cur); nv = r.Opts[(i + (Arg(a, 2) == "prev" ? r.Opts.Length - 1 : 1) + r.Opts.Length) % r.Opts.Length]; }
                        if (r.Kind == "int") { int n; if (!int.TryParse(nv, out n)) continue; nv = n.ToString(); }
                        RuleSet(d, r.Key, nv); DoorApply(d);
                    }
                    Log("aps", p.displayName + " set " + r.Key + " on " + ts.Count + " door(s)");
                    break;
                }
                case "reset": foreach (var d in ts) { d.R.Clear(); DoorApply(d); } Msg(p, "Rules back to default on " + ts.Count + " door(s)."); break;
                case "mark": if (ts.Count > 0) { MarkerShow(p, ts[0].Pos, "goal", 300f); Msg(p, ts[0].Label + " is marked (" + (int)Dist(p.transform.position, ts[0].Pos) + " m)."); } break;
                case "go": if (ts.Count > 0) { CuiHelper.DestroyUi(p, "bcp.doors"); Teleport(p, ts[0].Exit); return; } break;
                case "moveexit": case "movelock": { AptDoor f; if (apsData.Doors.TryGetValue(u.Focus, out f) || (f = ts.FirstOrDefault()) != null) PlaceStart(p, f, Arg(a, 0) == "movelock"); else Msg(p, "Click a door first."); return; }
                case "copyexit": CopySpot(p, u, false); break;
                case "copylock": CopySpot(p, u, true); break;
                case "lockdefault": foreach (var d in ts) { d.LSet = false; d.LFlip = false; DoorApply(d); } Msg(p, "Lock back on its normal spot on " + ts.Count + " door(s)."); break;
                case "exit": if (ts.Count == 1) { var pos = p.transform.position; ts[0].EX = pos.x; ts[0].EY = pos.y; ts[0].EZ = pos.z; Msg(p, "Exit spot of " + ts[0].Label + " = where you stand."); } else Msg(p, "Pick one door for the exit spot."); break;
                case "evict":
                    if (sure != "evict") { u.Sure = "evict"; break; }
                    foreach (var d in ts) { var apt = AptOfDoor(d); if (apt != null) Evict(apt, "evicted by an admin"); if (d.Owner != 0) BizRelease(d, "released by an admin"); }
                    break;
                case "remove":
                    if (sure != "remove") { u.Sure = "remove"; break; }
                    foreach (var d in ts)
                    {
                        if (d.Apt != 0 || d.Owner != 0) { Msg(p, d.Label + " is rented: evict first."); continue; }
                        d.R["lock"] = "off"; DoorApply(d); apsData.Doors.Remove(d.Id); doorEnt.Remove(d.Id);
                        foreach (var k in doorByNet.Where(x => x.Value == d.Id).Select(x => x.Key).ToList()) { doorByNet.Remove(k); protectedNet.Remove(k); }
                        u.Sel.Remove(d.Id);
                    }
                    break;
            }
            ApsSave(); CloseTop(p); DoorsDraw(p);
        }

        void DoorsDraw(BasePlayer p)
        {
            var u = DU(p); var list = DoorList(u); var all = apsData.Doors.Values.ToList();
            AptDoor f; if (!apsData.Doors.TryGetValue(u.Focus, out f)) { f = list.FirstOrDefault(); u.Focus = f != null ? f.Id : 0; }
            var ts = Targets(u);
            var o = new List<string>();
            o.Add(E("bcp.doors", "Overlay", "{\"type\":\"UnityEngine.UI.Image\",\"color\":\"0 0 0 0.72\",\"material\":\"assets/content/ui/uibackgroundblur.mat\"}," + Full() + ",{\"type\":\"NeedsCursor\"},{\"type\":\"NeedsKeyboard\"}"));
            o.Add(E("bcp.doors.w", "bcp.doors", Img(PmBg) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 0.5\",\"anchormax\":\"0.5 0.5\",\"offsetmin\":\"-600 -330\",\"offsetmax\":\"600 330\"},{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0 0 0 0.6\",\"distance\":\"2 -2\"}"));
            o.Add(E("bcp.doors.hd", "bcp.doors.w", Img(PmHead) + "," + Rt(0, 0, 1200, 60)));
            o.Add(E("bcp.doors.hd.a", "bcp.doors.hd", Img(PmAcc) + "," + Rt(0, 0, 5, 60)));
            o.Add(E("bcp.doors.hd.t", "bcp.doors.hd", Tx("DOORS", 26, PmAcc, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(22, 2, 300, 40)));
            o.Add(E("bcp.doors.hd.s", "bcp.doors.hd", Tx(all.Count + " city doors  -  " + apsData.Apts.Count + " apartments rented  -  " + all.Count(d => d.Owner != 0) + " businesses run  -  rent today " + Money(apsData.TakenToday), 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(24, 38, 590, 56)));
            Button(o, "bcp.doors.prison", "bcp.doors.hd", 600, 14, 812, 46, "bcp.c doors prison", PmBtn, "PRISON DOORS (SCAN + TAG)", 11, PmText);
            Button(o, "bcp.doors.new", "bcp.doors.hd", 820, 14, 1040, 46, "bcp.c doors select", PmAcc, "+  SELECT DOORS IN THE WORLD", 11, "0.08 0.05 0.03 1");
            Button(o, "bcp.doors.back", "bcp.doors.hd", 1048, 14, 1180, 46, "bcp.c doors back", PmBtn, "<  BACK", 13, PmText);
            var cats = new[] { "all", "apartment", "public", "business" }; var names = new[] { "ALL", "APARTMENTS", "PUBLIC", "BUSINESS" };
            for (int i = 0; i < 4; i++)
            {
                var on = u.Cat == cats[i]; var n = cats[i] == "all" ? all.Count : all.Count(d => d.Cat == cats[i]);
                Button(o, "bcp.doors.tab" + i, "bcp.doors.w", 16 + i * 160, 70, 170 + i * 160, 102, "bcp.c doors cat " + cats[i], on ? PmAcc : PmCard, names[i] + "  " + n, 12, on ? "0.08 0.05 0.03 1" : PmText);
            }
            var tagOn = u.Tag != "";
            Button(o, "bcp.doors.tagf", "bcp.doors.w", 664, 70, 864, 102, "bcp.c doors tagfilter", tagOn ? PmAcc : PmCard, "TAG: " + (tagOn ? Up(u.Tag) + "  " + all.Count(d => d.Tags.Contains(u.Tag)) : "ALL  >"), 12, tagOn ? "0.08 0.05 0.03 1" : PmText);
            Button(o, "bcp.doors.tags", "bcp.doors.w", 870, 70, 1030, 102, "bcp.c doors tagsel", tagOn ? PmBtn : PmCard, "TICK TAG GROUP", 11, tagOn ? PmText : PmDim);
            o.Add(E("bcp.doors.tabh", "bcp.doors.w", Tx("TAG cycles your tags. TICK TAG GROUP, then any rule you change goes to the whole group.", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(1036, 70, 1184, 102)));

            // left: the door list
            o.Add(E("bcp.doors.l", "bcp.doors.w", Img(PmCard) + "," + Rt(16, 112, 396, 646)));
            o.Add(E("bcp.doors.l.fb", "bcp.doors.l", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 1 1 0.08\",\"distance\":\"1 -1\"}," + Rt(12, 12, 368, 38)));
            if (u.Find == "") o.Add(E("bcp.doors.l.fp", "bcp.doors.l.fb", Tx("search name, block, renter, #id...", 10, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 350, 26)));
            o.Add(E("bcp.doors.l.fi", "bcp.doors.l.fb", PmInput(u.Find, "bcp.c doors find", 11, "MiddleLeft", 30) + "," + Rt(8, 0, 350, 26)));
            Button(o, "bcp.doors.l.all", "bcp.doors.l", 12, 44, 128, 68, "bcp.c doors selall", PmBtn, "TICK ALL (" + list.Count + ")", 9, PmText);
            Button(o, "bcp.doors.l.none", "bcp.doors.l", 132, 44, 248, 68, "bcp.c doors selnone", PmBtn, "UNTICK (" + u.Sel.Count + ")", 9, PmText);
            o.Add(E("bcp.doors.l.c", "bcp.doors.l", Tx(list.Count + " shown", 9, PmDim, "MiddleRight", "robotocondensed-regular.ttf") + "," + Rt(252, 44, 368, 68)));
            float rh = 42, ch = Math.Max(450, list.Count * rh + 4);
            o.Add(E("bcp.doors.ls", "bcp.doors.l", Img("0 0 0 0.25") + "," + PmScroll(ch) + "," + Rt(12, 74, 368, 526)));
            for (int i = 0; i < list.Count; i++)
            {
                var d = list[i]; var n = "bcp.doors.ls.r" + i; float y = 2 + i * rh; var sel = u.Sel.Contains(d.Id); var foc = d.Id == u.Focus; var st = DoorStatus(d);
                var who = d.Cat == "business" ? (d.Owner != 0 ? (d.ShopName != "" ? d.ShopName + ", " : "") + d.OwnerName : "for rent") : d.Cat == "apartment" ? (AptOfDoor(d) != null ? AptOfDoor(d).OwnerName : "for rent") : RuleGet(d, "who");
                Button(o, n, "bcp.doors.ls", 2, y, 350, y + rh - 4, "bcp.c doors focus " + d.Id, foc ? "0.25 0.16 0.11 1" : i % 2 == 0 ? PmCard : PmCard2, "", 10, PmText);
                o.Add(E(n + ".bar", n, Img(d.Cat == "public" ? "0.47 0.55 0.61 1" : d.Cat == "business" ? "0.85 0.65 0.3 1" : PmGood) + "," + Rt(0, 0, 3, rh - 4)));
                Button(o, n + ".ck", n, 8, 8, 30, 30, "bcp.c doors pick " + d.Id, sel ? PmAcc : "0 0 0 0.4", sel ? "X" : "", 11, "0.08 0.05 0.03 1");
                o.Add(E(n + ".n", n, Tx("#" + d.Id + "  " + d.Label, 12, PmText) + "," + Rt(38, 2, 250, 20)));
                o.Add(E(n + ".i", n, Tx(CatName(d.Cat) + "  -  " + d.Block + "  -  " + who + (d.Tags.Count > 0 ? "  -  #" + string.Join(" #", d.Tags.ToArray()) : ""), 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(38, 19, 270, 36)));
                o.Add(E(n + ".s", n, Tx(st, 9, st == "FREE" || st == "OPEN" || st == "EVERYONE" ? PmGood : st == "OVERDUE" || st == "OFF" ? PmRed : PmDim, "MiddleRight") + "," + Rt(250, 0, 342, 38)));
            }
            if (list.Count == 0) o.Add(E("bcp.doors.ls.none", "bcp.doors.ls", Tx("No doors here yet.\nPress SELECT DOORS IN THE WORLD, look at doors and press E.", 11, PmDim, "MiddleCenter") + "," + Rt(0, 20, 356, 80)));

            // right: the focused door (or the ticked ones) and its rules
            o.Add(E("bcp.doors.r", "bcp.doors.w", Img(PmCard) + "," + Rt(408, 112, 1184, 646)));
            if (f == null) o.Add(E("bcp.doors.r.none", "bcp.doors.r", Tx("Pick a door on the left.", 13, PmDim, "MiddleCenter") + "," + Rt(0, 200, 776, 240)));
            else
            {
                var apt = AptOfDoor(f);
                o.Add(E("bcp.doors.r.t", "bcp.doors.r", Tx(ts.Count > 1 ? ts.Count + " DOORS TICKED" : "#" + f.Id + "  " + Up(f.Label), 18, PmText, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(14, 8, 520, 36)));
                var info = ts.Count > 1 ? "Changes go to all " + ts.Count + " ticked doors (" + string.Join(", ", ts.GroupBy(d => d.Cat).Select(g => g.Count() + " " + CatName(g.Key).ToLower()).ToArray()) + "). Rules a category doesn't have are skipped."
                    : CatName(f.Cat) + " in " + f.Block + "  -  " + DoorStatus(f) + "  -  " + (f.Cat == "apartment" ? (apt != null ? "rented by " + apt.OwnerName + ", paid until " + Date(apt.PaidUntil) : "free, " + Money(DoorRent(f)) + "/day") : f.Cat == "business" ? (f.Owner != 0 ? "run by " + f.OwnerName + ", paid until " + Date(f.PaidUntil) : "free, " + Money(BizRent(f)) + "/day") : "no owner") + (f.Log.Count > 0 ? "  -  last: " + f.Log[0].Replace("|", " ") : "");
                o.Add(E("bcp.doors.r.i", "bcp.doors.r", Tx(info, 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 38, 760, 64)));
                var cs = new[] { "apartment", "public", "business" };
                for (int i = 0; i < 3; i++)
                {
                    var on = ts.All(d => d.Cat == cs[i]);
                    Button(o, "bcp.doors.r.c" + i, "bcp.doors.r", 14 + i * 112, 68, 122 + i * 112, 94, "bcp.c doors setcat " + cs[i], on ? PmAcc : PmBtn, Up(CatName(cs[i])), 10, on ? "0.08 0.05 0.03 1" : PmText);
                }
                var acts2 = new[] { "moveexit|MOVE EXIT", "movelock|MOVE LOCK", "copyexit|COPY EXIT TO TICKED", "copylock|COPY LOCK TO TICKED", "lockdefault|LOCK NORMAL SPOT" };
                for (int i = 0; i < acts2.Length; i++)
                {
                    var x = acts2[i].Split('|'); float x0 = 14 + i * 150;
                    Button(o, "bcp.doors.r.b" + i, "bcp.doors.r", x0, 100, x0 + 146, 124, "bcp.c doors " + x[0], i < 2 ? PmAcc : PmBtn, x[1], 9, i < 2 ? "0.08 0.05 0.03 1" : PmText);
                }
                var acts = new[] { "mark|MARK", "go|GO THERE", "exit|EXIT HERE", "reset|RULES DEFAULT", "evict|" + (u.Sure == "evict" ? "SURE?" : "EVICT"), "remove|" + (u.Sure == "remove" ? "SURE?" : "REMOVE") };
                for (int i = 0; i < acts.Length; i++)
                {
                    var x = acts[i].Split('|'); float x0 = 364 + i * 68;
                    Button(o, "bcp.doors.r.a" + i, "bcp.doors.r", x0, 68, x0 + 64, 94, "bcp.c doors " + x[0], (x[0] == "evict" || x[0] == "remove") && x[1] == "SURE?" ? PmRed : PmBtn, x[1], 9, PmText);
                }
                // tags of the focused / ticked doors: click one to take it off, type one to add it
                o.Add(E("bcp.doors.r.tg", "bcp.doors.r", Tx("TAGS", 11, PmAcc, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(14, 130, 60, 156)));
                var tagN = ts.SelectMany(d => d.Tags).GroupBy(t => t).OrderBy(g => g.Key).ToList(); float tx = 62;
                foreach (var g in tagN)
                {
                    var label = g.Key + (ts.Count > 1 && g.Count() < ts.Count ? " " + g.Count() + "/" + ts.Count : "") + "  x"; float w = 16 + label.Length * 6.5f;
                    if (tx + w > 556) { o.Add(E("bcp.doors.r.tgm", "bcp.doors.r", Tx("+" + (tagN.Count - tagN.IndexOf(g)) + " more", 9, PmDim, "MiddleLeft") + "," + Rt(tx, 130, tx + 60, 156))); break; }
                    Button(o, "bcp.doors.r.t_" + g.Key, "bcp.doors.r", tx, 131, tx + w, 155, "bcp.c doors tag del " + g.Key, PmBtn, label, 9, PmText); tx += w + 4;
                }
                if (tagN.Count == 0) o.Add(E("bcp.doors.r.tg0", "bcp.doors.r", Tx("no tags yet", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(62, 130, 200, 156)));
                o.Add(E("bcp.doors.r.tgb", "bcp.doors.r", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 1 1 0.08\",\"distance\":\"1 -1\"}," + Rt(564, 131, 762, 155)));
                o.Add(E("bcp.doors.r.tgp", "bcp.doors.r.tgb", Tx("+ type a tag, Enter" + (ts.Count > 1 ? " (" + ts.Count + " doors)" : ""), 9, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(6, 0, 192, 24)));
                o.Add(E("bcp.doors.r.tgi", "bcp.doors.r.tgb", PmInput("", "bcp.c doors tag add", 10, "MiddleLeft", 20) + "," + Rt(6, 0, 192, 24)));
                // rules for the focused door's category, grouped
                var rules = DoorRules.Where(r => RuleFits(r, f)).ToList(); var rows = new List<string>(); string grp = "";
                foreach (var r in rules) { if (r.Group != grp) { grp = r.Group; rows.Add("#" + grp); } rows.Add(r.Key); }
                float rowH = 44, cH = Math.Max(420, rows.Count * rowH + 4);
                o.Add(E("bcp.doors.rs", "bcp.doors.r", Img("0 0 0 0.25") + "," + PmScroll(cH) + "," + Rt(14, 162, 762, 526)));
                for (int i = 0; i < rows.Count; i++)
                {
                    var n = "bcp.doors.rs.r" + i; float y = 2 + i * rowH;
                    if (rows[i][0] == '#') { o.Add(E(n, "bcp.doors.rs", Tx(rows[i].Substring(1), 13, PmAcc, "LowerLeft", "permanentmarker.ttf") + "," + Rt(8, y, 700, y + rowH - 6))); continue; }
                    var r = rules.First(x => x.Key == rows[i]); var vals = ts.Where(d => RuleFits(r, d)).Select(d => RuleGet(d, r.Key)).Distinct().ToList();
                    var val = vals.Count == 1 ? vals[0] : vals.Count == 0 ? "" : "MIXED"; var changed = vals.Count != 1 || val != r.Def;
                    o.Add(E(n, "bcp.doors.rs", Img(i % 2 == 0 ? PmCard2 : "0.133 0.125 0.114 0.96") + "," + Rt(2, y, 728, y + rowH - 4)));
                    if (changed && r.Kind != "text") o.Add(E(n + ".b", n, Img(PmAcc) + "," + Rt(0, 0, 3, rowH - 4)));
                    o.Add(E(n + ".l", n, Tx(r.Label, 12, PmText) + "," + Rt(12, 3, 440, 21)));
                    o.Add(E(n + ".h", n, Tx(r.Hint == "" ? "Default: " + (r.Def == "" ? "empty" : r.Def) : r.Hint, 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 20, 470, 38)));
                    var cmd = "bcp.c doors rule " + r.Key;
                    if (r.Kind == "bool")
                    {
                        var on = val == "on";
                        Button(o, n + ".tg", n, 644, 8, 716, 32, cmd, val == "MIXED" ? PmBtn : on ? PmGood : "0.26 0.11 0.09 1", val == "MIXED" ? "MIXED" : on ? "ON" : "OFF", 11, on ? "0.06 0.08 0.03 1" : "1 0.65 0.6 1");
                    }
                    else if (r.Kind == "text")
                    {
                        o.Add(E(n + ".bx", n, Img(PmBox) + "," + Rt(480, 8, 716, 32)));
                        o.Add(E(n + ".in", n + ".bx", PmInput(val == "MIXED" ? "" : val, cmd + " set", 10, "MiddleLeft", 200) + "," + Rt(6, 0, 230, 24)));
                    }
                    else
                    {
                        Button(o, n + ".m", n, 560, 8, 584, 32, cmd + " prev", PmBtn, "<", 12, PmText);
                        o.Add(E(n + ".bx", n, Img(PmBox) + "," + Rt(588, 8, 690, 32)));
                        if (r.Kind == "int") o.Add(E(n + ".in", n + ".bx", PmInput(val, cmd + " set", 12, "MiddleCenter", 7) + "," + Full()));
                        else o.Add(E(n + ".v", n + ".bx", Tx(Up(val), 10, PmText, "MiddleCenter") + "," + Full()));
                        Button(o, n + ".p", n, 692, 8, 716, 32, cmd + " next", PmBtn, ">", 12, PmText);
                    }
                }
            }
            SetSend(p, o, "bcp.doors");
        }

        // ---------- players: what I rent or hold a key to
        void CmdMyDoors(BasePlayer p, string[] a)
        {
            AptDoor d; apsData.Doors.TryGetValue(ArgInt(a, 1), out d);
            var mine = d != null && d.Cat == "business" && d.Owner == p.userID;
            switch (Arg(a, 0))
            {
                case "close": CuiHelper.DestroyUi(p, "bcp.mine"); return;
                case "find": CuiHelper.DestroyUi(p, "bcp.mine"); AV(p).Page = 0; Open(p, "aps_browse"); return;
                case "apt": CuiHelper.DestroyUi(p, "bcp.mine"); Open(p, Arg(a, 1)); return;
                case "aptcmd": CuiHelper.DestroyUi(p, "bcp.mine"); CmdAps(p, a.Skip(1).ToArray()); return;
                case "bizrent": if (d != null) BizRentDays(p, d, Mathf.Clamp(ArgInt(a, 2, 1), 1, 30)); break;
                case "open": if (mine && RB(d, "owneropen")) { d.ShopOpen = !d.ShopOpen; DoorLog(d, (d.ShopOpen ? "Opened" : "Closed") + " by " + p.displayName); } break;
                case "name": if (mine && RB(d, "rename")) { var n = Rest(a, 2); d.ShopName = n.Length > 24 ? n.Substring(0, 24) : n; } break;
                case "staff":
                    if (!mine) break;
                    if (Arg(a, 2) == "add")
                    {
                        var t = FindOnline(Rest(a, 3)); if (t == null || t == p) { Msg(p, "Type an online player's name and press Enter."); break; }
                        if (d.Keys.Count >= RI(d, "staff")) { Msg(p, "At most " + RI(d, "staff") + " staff keys here."); break; }
                        if (!d.Keys.Contains(t.userID)) d.Keys.Add(t.userID); DoorLog(d, "Staff key to " + t.displayName); Msg(t, p.displayName + " gave you a staff key to " + d.Label + ".");
                    }
                    else { ulong id; if (ulong.TryParse(Arg(a, 3), out id) && d.Keys.Remove(id)) DoorLog(d, "Staff key taken from " + NameOf(id)); }
                    break;
                case "giveup": if (mine) { var u = DU(p); if (u.Sure != "giveup" + d.Id) { u.Sure = "giveup" + d.Id; break; } u.Sure = ""; BizRelease(d, "given back"); } break;
                case "mark": if (d != null) { MarkerShow(p, d.Pos, "goal", 300f); Msg(p, d.Label + " is marked."); } break;
            }
            ApsSave(); CloseTop(p); MyDoorsDraw(p, d != null ? d.Id : 0);
        }

        void MyDoorsDraw(BasePlayer p, int offer)
        {
            var apt = AptOf(p.userID); var biz = apsData.Doors.Values.Where(x => x.Cat == "business" && x.Owner == p.userID).ToList();
            var staffOf = apsData.Doors.Values.Where(x => x.Cat == "business" && x.Keys.Contains(p.userID)).ToList();
            var keyApts = apsData.Apts.Values.Where(x => x.Keys.ContainsKey(p.userID)).ToList();
            AptDoor off; apsData.Doors.TryGetValue(offer, out off); if (off != null && (off.Cat != "business" || off.Owner != 0)) off = null;
            var cards = new List<Action<List<string>, string>>();
            var o = new List<string>();
            o.Add(E("bcp.mine", "Overlay", "{\"type\":\"UnityEngine.UI.Image\",\"color\":\"0 0 0 0.72\",\"material\":\"assets/content/ui/uibackgroundblur.mat\"}," + Full() + ",{\"type\":\"NeedsCursor\"},{\"type\":\"NeedsKeyboard\"}"));
            int wAt = o.Count;   // the window goes here once its height is known (it fits what it holds)
            o.Add(E("bcp.mine.hd", "bcp.mine.w", Img("0.094 0.09 0.082 1") + "," + Rt(0, 0, 960, 56)));
            o.Add(E("bcp.mine.hd.bg", "bcp.mine.hd", AaPng("shape-1sl8vd71hi2153.png", PmAcc) + "," + Rt(16, 10, 50, 44)));
            o.Add(E("bcp.mine.hd.i", "bcp.mine.hd", AaPng("shape-16wpar6jnenrw.png", "0.1 0.06 0.04 1") + "," + Rt(21, 15, 45, 39)));
            o.Add(E("bcp.mine.hd.t", "bcp.mine.hd", Tx("MY DOORS", 19, PmText) + "," + Rt(62, 6, 400, 34)));
            o.Add(E("bcp.mine.hd.s", "bcp.mine.hd", Tx("Your apartment, businesses and keys   -   cash <color=#d9b461>" + Money(D(p).Cash) + "</color>", 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(62, 31, 600, 49)));
            AaBtn(o, "bcp.mine.find", "bcp.mine.hd", 726, 13, 904, 43, "bcp.c mydoors find", AaBg, "FIND A PLACE TO RENT", 10, PmText);
            AaBtn(o, "bcp.mine.x", "bcp.mine.hd", 912, 12, 944, 44, "bcp.c mydoors close", "0.62 0.2 0.16 1", "X", 14, "1 1 1 1");
            float y = 68; int k = 0;
            Func<string, float, string> card = (title, h) =>
            {
                var n = "bcp.mine.c" + k++;
                o.Add(E(n, "bcp.mine.w", Img("0.15 0.143 0.134 1") + "," + Rt(16, y, 944, y + h)));
                o.Add(E(n + ".t", n, Tx(title, 15, PmText) + "," + Rt(14, 6, 600, 32)));
                y += h + 8; return n;
            };
            if (off != null)
            {
                var n = card("FOR RENT: " + Up(off.Label), 110);
                o.Add(E(n + ".i", n, Tx("A business in " + off.Block + ". " + Money(BizRent(off)) + " per day, up to " + RI(off, "maxdays") + " days ahead. You get the keys, decide when it's open and can give staff keys." + (off.Desc != "" ? "\n" + off.Desc : ""), 11, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 34, 900, 70)));
                var ds = new[] { 1, 3, 7 };
                for (int i = 0; i < 3; i++) AaBtn(o, n + ".r" + i, n, 14 + i * 170, 74, 178 + i * 170, 102, "bcp.c mydoors bizrent " + off.Id + " " + ds[i], i == 0 ? PmAcc : AaBg, "RENT " + ds[i] + " DAY" + (ds[i] > 1 ? "S" : "") + "  " + Money((long)BizRent(off) * ds[i]), 10, i == 0 ? AaOnText : PmText);
            }
            if (apt != null)
            {
                var d = DoorOf(apt); var left = apt.PaidUntil - Now();
                var n = card("APARTMENT " + Up(d.Label), 108);
                o.Add(E(n + ".i", n, Tx(d.Block + "  -  " + SizeName(apt.Size) + "  -  " + Money(RentFor(apt, p)) + "/day  -  " + (left > 0 ? "paid for " + Dur(left) : "OVERDUE " + Dur(-left)) + "  -  " + apt.Keys.Count + " keys given", 11, left < 12 * 3600 ? "1 0.6 0.5 1" : PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 34, 900, 54)));
                var b = new[] { "aptcmd pay 1|PAY 1 DAY", "aptcmd pay max|PAY MAX", "apt aps_keys|KEYS & PIN", "apt aps_upgrade|LAYOUT", "aptcmd home|GO HOME", "apt aps_leave|GIVE BACK" };
                for (int i = 0; i < b.Length; i++) { var x = b[i].Split('|'); AaBtn(o, n + ".b" + i, n, 14 + i * 151, 64, 159 + i * 151, 94, "bcp.c mydoors " + x[0], i == 0 ? PmAcc : AaBg, x[1], 10, i == 0 ? AaOnText : PmText); }
            }
            foreach (var d in biz)
            {
                var left = d.PaidUntil - Now(); var n = card("BUSINESS " + Up(d.ShopName != "" ? d.ShopName : d.Label), 170);
                o.Add(E(n + ".i", n, Tx(d.Label + ", " + d.Block + "  -  " + Money(BizRent(d)) + "/day  -  " + (left > 0 ? "paid for " + Dur(left) : "OVERDUE, " + RI(d, "grace") + " h to pay") + "  -  " + (d.ShopOpen || !RB(d, "owneropen") ? "OPEN to customers" : "CLOSED"), 11, left < 12 * 3600 ? "1 0.6 0.5 1" : PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 34, 900, 54)));
                if (RB(d, "owneropen")) AaBtn(o, n + ".op", n, 14, 60, 164, 90, "bcp.c mydoors open " + d.Id, d.ShopOpen ? PmGood : "0.26 0.11 0.09 1", d.ShopOpen ? "OPEN  (click to close)" : "CLOSED  (click to open)", 10, d.ShopOpen ? "0.06 0.08 0.03 1" : "1 0.65 0.6 1");
                AaBtn(o, n + ".p1", n, 170, 60, 290, 90, "bcp.c mydoors bizrent " + d.Id + " 1", PmAcc, "PAY 1 DAY", 10, AaOnText);
                AaBtn(o, n + ".p7", n, 296, 60, 416, 90, "bcp.c mydoors bizrent " + d.Id + " 30", AaBg, "PAY MAX", 10, PmText);
                AaBtn(o, n + ".mk", n, 422, 60, 520, 90, "bcp.c mydoors mark " + d.Id, AaBg, "MARK", 10, PmText);
                var sure = DU(p).Sure == "giveup" + d.Id;
                AaBtn(o, n + ".gu", n, 526, 60, 650, 90, "bcp.c mydoors giveup " + d.Id, sure ? PmRed : AaBg, sure ? "SURE? CLICK AGAIN" : "GIVE IT BACK", 10, PmText);
                if (RB(d, "rename"))
                {
                    o.Add(E(n + ".nb", n, Img("0.07 0.068 0.064 1") + "," + Rt(656, 60, 912, 90)));
                    if (d.ShopName == "") o.Add(E(n + ".np", n + ".nb", Tx("shop name, Enter", 10, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 250, 30)));
                    o.Add(E(n + ".ni", n + ".nb", PmInput(d.ShopName, "bcp.c mydoors name " + d.Id, 11, "MiddleLeft", 24) + "," + Rt(8, 0, 250, 30)));
                }
                o.Add(E(n + ".sl", n, Tx("STAFF KEYS " + d.Keys.Count + "/" + RI(d, "staff"), 10, PmDim, "MiddleLeft") + "," + Rt(14, 100, 200, 116)));
                if (d.Keys.Count < RI(d, "staff"))
                {
                    o.Add(E(n + ".sb", n, Img("0.07 0.068 0.064 1") + "," + Rt(14, 122, 214, 152)));
                    o.Add(E(n + ".sp", n + ".sb", Tx("player name, Enter", 10, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 196, 30)));
                    o.Add(E(n + ".si", n + ".sb", PmInput("", "bcp.c mydoors staff " + d.Id + " add", 11, "MiddleLeft", 32) + "," + Rt(8, 0, 196, 30)));
                }
                for (int i = 0; i < d.Keys.Count && i < 5; i++)
                    AaBtn(o, n + ".k" + i, n, 222 + i * 140, 122, 356 + i * 140, 152, "bcp.c mydoors staff " + d.Id + " del " + d.Keys[i], AaBg, NameOf(d.Keys[i]) + "  x", 10, PmText);
            }
            foreach (var d in staffOf) { var n = card("STAFF AT " + Up(d.ShopName != "" ? d.ShopName : d.Label), 70); o.Add(E(n + ".i", n, Tx("Run by " + d.OwnerName + ". Your staff key opens it any time.", 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 34, 700, 60))); AaBtn(o, n + ".mk", n, 780, 34, 912, 60, "bcp.c mydoors mark " + d.Id, AaBg, "MARK", 10, PmText); }
            foreach (var a2 in keyApts) { var d = DoorOf(a2); var n = card("KEY TO " + Up(d.Label), 70); o.Add(E(n + ".i", n, Tx(a2.OwnerName + "'s apartment in " + d.Block + ". Open the door to walk in.", 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 34, 700, 60))); AaBtn(o, n + ".mk", n, 780, 34, 912, 60, "bcp.c mydoors mark " + d.Id, AaBg, "MARK", 10, PmText); }
            if (k == 0)
            {
                var n = card("NOTHING YET", 110);
                o.Add(E(n + ".i", n, Tx("You don't rent anything and hold no keys. Rent an apartment at the housing office, or find a business door marked FOR RENT and try to open it.", 11, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 36, 900, 70)));
                AaBtn(o, n + ".b", n, 14, 72, 250, 100, "bcp.c mydoors find", PmAcc, "FIND AN APARTMENT", 11, AaOnText);
            }
            float H = Math.Min(Math.Max(y + 8, 200), 680);
            o.Insert(wAt, E("bcp.mine.w", "bcp.mine", Img("0.078 0.082 0.086 0.97") + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 0.5\",\"anchormax\":\"0.5 0.5\",\"offsetmin\":\"-480 " + F(-H / 2) + "\",\"offsetmax\":\"480 " + F(H / 2) + "\"}"));
            o.Insert(wAt + 1, E("bcp.mine.cc", "bcp.mine.w", AaPng("textures-tex-concrete.png", "1 1 1 0.05") + "," + Full()));
            if (y > 680) o.Add(E("bcp.mine.more", "bcp.mine.w", Tx("(more below: give back something you don't need)", 9, PmDim, "MiddleCenter") + "," + Rt(0, 660, 960, 678)));
            SetSend(p, o, "bcp.mine");
        }
