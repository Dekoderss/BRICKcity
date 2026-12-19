        // Zones: boxes/spheres with rules (PvP, weapons, build, loot, guards, crimes), banner, airlock timer, zone_list, zone_penal, zone_admin.
        class ZoneDef
        {
            public string Id = "", Name = "", Type = "custom", Preset = "", Sub = "", Shape = "box";
            public bool Enabled = true, Auto; public int Priority = 4, DoorId, AptId;
            public float X, Y, Z, SizeX, SizeY, SizeZ, Yaw;
            public Dictionary<string, string> Rules = new Dictionary<string, string>();
            [JsonIgnore] public Vector3 Centre { get { return new Vector3(X, Y, Z); } }
        }
        class ZoneFile { public List<ZoneDef> Zones = new List<ZoneDef>(); public Dictionary<string, Dictionary<string, string>> Types = new Dictionary<string, Dictionary<string, string>>(); }
        ZoneFile zoneData;
        List<ZoneDef> zones { get { return zoneData.Zones; } }

        // ---------- rule catalog: key | label | group | type | default | options
        class RuleDef { public string Key, Label, Group, Type, Def; public string[] Opt; public int Sev, Stars, Rep; public bool Noise; }
        static readonly List<RuleDef> Catalog = new List<RuleDef>();
        static readonly Dictionary<string, RuleDef> RuleByKey = new Dictionary<string, RuleDef>();
        static readonly string[] CrimeGroups = { "WEAPONS", "VIOLENCE", "PROPERTY", "TRESPASS", "CONTRABAND", "ORDER", "LAW", "GOOD" };
        const string RuleTable = @"
pvp|PvP|PLAYERS|bool|true
any.damage.to.players|Any damage to players|PLAYERS|bool|true
damage.to.sleepers|Damage to sleepers|PLAYERS|bool|true
wanted.players.are.protected|Wanted players are protected|PLAYERS|bool|true
criminals.unprotected.min|Criminals unprotected (min)|PLAYERS|int|0|0,5,10,15,30,60
fall.damage|Fall damage|PLAYERS|bool|true
teleports|Teleports|PLAYERS|bool|true
weapons.drawn|Weapons drawn|PLAYERS|bool|true
explosives.in.hand|Explosives in hand|PLAYERS|bool|true
heal.per.second|Heal per second (HP)|PLAYERS|int|0|0,1,2,5,10
show.zone.name.on.hud|Show zone name on HUD|PLAYERS|bool|false
max.stars.inside|Max stars allowed inside|PLAYERS|int|5|0,1,2,3,4,5
gang.access|Gang access|PLAYERS|choice|any|any,lawful,crooked,staff
rollcall|Roll call: muster or checked|PLAYERS|choice|off|off,muster,checked
crafting|Crafting|PLAYERS|bool|true
gathering|Gathering|PLAYERS|bool|true
mount.vehicles|Mount vehicles|PLAYERS|bool|true
build.who|Who may build|BUILDING|choice|anyone|anyone,owner,owner+guests,admins
sleeping.bags|Sleeping bags and beds|BUILDING|bool|true
decay|Decay|BUILDING|bool|true
damage.to.buildings|Damage to buildings|BUILDING|bool|true
damage.to.deployables|Damage to deployables|BUILDING|bool|true
damage.to.vehicles|Damage to vehicles|BUILDING|bool|true
explosive.damage|Explosive damage|BUILDING|bool|true
loot.placed.storage|Who may open placed storage|LOOT|choice|anyone|anyone,owner+guests,owner
loot.corpses|Loot corpses|LOOT|bool|true
rust.npcs.hostile|Rust NPCs may target players|NPCS|bool|true
npcs.fight.back|Brick City NPCs fight back|NPCS|bool|false
guards.search|Guards search players|GUARDS|bool|true
guards.search.chance|Search chance %|GUARDS|int|25|0,10,25,35,50,75,100
guards.sight|Guard sight range (m)|GUARDS|int|40|0,15,30,40,60,100,150
guards.fov|Guard field of view (deg)|GUARDS|int|120|60,90,120,180,360
guards.hearing|Gunshot hearing (m)|GUARDS|int|100|0,50,100,150,300
guards.response.1|Response to green crimes|GUARDS|choice|warn|ignore,warn,fine,search,arrest,attack
guards.response.2|Response to yellow crimes|GUARDS|choice|fine|ignore,warn,fine,search,arrest,attack
guards.response.3|Response to red crimes|GUARDS|choice|arrest|ignore,warn,fine,search,arrest,attack
guards.shoot.at.stars|Shoot on sight from stars (0 off)|GUARDS|int|0|0,1,2,3,4,5
guards.bribe|Guards take bribes|GUARDS|bool|true
guards.bribe.cost|Bribe cost per star ($)|GUARDS|int|250|0,100,250,500,1000
guards.bribe.chance|Bribe success %|GUARDS|int|50|0,25,50,75,100
witness.civilians|Civilian NPCs report crimes|GUARDS|bool|true
witness.delay|Civilian report delay (s)|GUARDS|int|10|0,5,10,20,30,60
wanted.decay|Lose a star after unseen (s, 0 never)|GUARDS|int|180|0,60,120,180,240,300,600
wanted.max|Max stars from crimes here|GUARDS|int|5|0,1,2,3,4,5
curfew|Curfew (in-game hours)|GUARDS|choice|off|off,22-6,20-6,0-5
msg.enter|Banner text on enter|MESSAGES|text|
msg.leave|Chat line on leave|MESSAGES|text|";
        // key | label | group | sev | stars | rep | on | noise
        const string CrimeTable = @"
act.weapons.draw_firearm|Drawing a firearm|WEAPONS|2|1|-5|on|no
act.weapons.draw_melee|Drawing a melee weapon|WEAPONS|1|0|-2|on|no
act.weapons.hold_rifle|Holding a non-pistol gun|WEAPONS|3|2|-10|on|no
act.weapons.aim_at_player|Aiming at a player|WEAPONS|2|1|-5|off|no
act.weapons.fire|Firing a gun in public|WEAPONS|2|2|-10|on|yes
act.weapons.fire_unlicensed|Firing an unlicensed gun|WEAPONS|3|3|-20|on|yes
act.weapons.throw_explosive|Throwing an explosive|WEAPONS|3|4|-30|on|yes
act.weapons.launch_rocket|Launching a rocket|WEAPONS|3|5|-40|on|yes
act.weapons.place_trap|Placing a trap or landmine|WEAPONS|3|3|-25|on|no
act.weapons.armed_enter|Entering the zone armed|WEAPONS|2|1|-5|off|no
act.violence.punch|Punching a player|VIOLENCE|1|1|-5|on|no
act.violence.melee_hit|Melee attack on a player|VIOLENCE|2|2|-10|on|no
act.violence.shoot_player|Shooting a player|VIOLENCE|3|3|-20|on|yes
act.violence.run_over|Running someone over|VIOLENCE|2|2|-15|off|no
act.violence.down_player|Downing a player|VIOLENCE|3|3|-20|on|no
act.violence.murder|Murder|VIOLENCE|3|4|-40|on|no
act.violence.kill_downed|Finishing off a downed player|VIOLENCE|3|5|-50|on|no
act.violence.kill_unarmed|Killing an unarmed player|VIOLENCE|3|4|-35|on|no
act.violence.kill_civilian_npc|Killing a civilian NPC|VIOLENCE|3|4|-30|on|no
act.property.loot_body|Looting someone's body|PROPERTY|2|1|-10|on|no
act.property.rob_sleeper|Robbing a sleeping player|PROPERTY|3|3|-25|on|no
act.property.steal_box|Stealing from a storage box|PROPERTY|2|2|-15|on|no
act.property.pickpocket|Pickpocketing|PROPERTY|2|1|-10|off|no
act.property.damage_door|Damaging a door|PROPERTY|2|2|-10|on|yes
act.property.damage_wall|Damaging building walls|PROPERTY|2|2|-10|on|yes
act.property.destroy_deployable|Destroying someone's deployable|PROPERTY|2|1|-8|on|no
act.property.steal_vehicle|Stealing a vehicle|PROPERTY|2|2|-15|on|no
act.property.lockpick|Picking a rented lock|PROPERTY|3|2|-15|on|no
act.trespass.enter_apartment|Entering another's apartment|TRESPASS|2|2|-10|on|no
act.trespass.airlock_loiter|Lingering in another's airlock|TRESPASS|1|0|-3|on|no
act.trespass.try_locked_door|Trying someone's locked door|TRESPASS|1|0|-2|on|no
act.trespass.code_guess|Guessing a door code|TRESPASS|2|1|-5|on|no
act.trespass.lockpick_start|Lockpicking a door|TRESPASS|3|2|-15|on|no
act.trespass.break_in|Successful break-in|TRESPASS|3|3|-25|on|no
act.trespass.restricted_area|Entering a restricted area|TRESPASS|2|2|-10|off|no
act.trespass.wall_climb|Climbing the city wall|TRESPASS|3|3|-20|off|no
act.contraband.carry_lockpick|Carrying lockpicks|CONTRABAND|2|1|-5|on|no
act.contraband.carry_explosive|Carrying explosives|CONTRABAND|3|3|-20|on|no
act.contraband.blackmarket_gun|Carrying a black-market gun|CONTRABAND|3|3|-20|on|no
act.contraband.pickup_contraband|Picking up contraband|CONTRABAND|2|1|-5|off|no
act.contraband.craft_explosive|Crafting explosives|CONTRABAND|3|2|-15|on|no
act.contraband.blackmarket_deal|Black-market dealing|CONTRABAND|2|2|-10|on|no
act.order.littering|Littering|ORDER|1|0|-2|off|no
act.order.nudity|Public nudity|ORDER|1|0|-3|on|no
act.order.loitering|Loitering|ORDER|1|0|-1|off|no
act.order.masked|Wearing a mask in public|ORDER|1|0|-2|off|no
act.order.illegal_build|Building without a permit|ORDER|2|1|-10|off|no
act.order.curfew|Out after curfew|ORDER|1|1|-3|on|no
act.order.miss_roll_call|Missing roll call|ORDER|2|1|-10|on|no
act.order.chop_park_tree|Chopping park trees|ORDER|1|0|-5|off|no
act.law.resist_search|Resisting a search|LAW|2|2|-10|on|no
act.law.flee_guard|Fleeing from guards|LAW|2|1|-10|on|no
act.law.bribe_attempt|Failed bribe attempt|LAW|2|1|-10|on|no
act.law.assault_guard|Assaulting a guard|LAW|3|4|-30|on|no
act.law.kill_guard|Killing a guard|LAW|3|5|-50|on|no
act.law.jail_escape|Escaping jail|LAW|3|4|-25|on|no
act.good.revive_player|Reviving a downed player|GOOD|1|0|10|on|no
act.good.kill_wanted|Taking down a wanted player|GOOD|1|0|15|on|no
act.good.pay_fine|Paying a fine|GOOD|1|0|5|on|no
act.good.report_crime|Reporting a crime|GOOD|1|0|5|off|no
act.good.pickup_litter|Picking up litter|GOOD|1|0|1|off|no
act.good.surrender|Surrendering to guards|GOOD|1|0|8|on|no";
        static void BuildCatalog()
        {
            if (Catalog.Count > 0) return;
            foreach (var line in RuleTable.Split('\n'))
            {
                var f = line.Trim().Split('|'); if (f.Length < 5) continue;
                var r = new RuleDef { Key = f[0], Label = f[1], Group = f[2], Type = f[3], Def = f[4], Opt = f.Length > 5 ? f[5].Split(',') : new string[0] };
                Catalog.Add(r); RuleByKey[r.Key] = r;
            }
            foreach (var line in CrimeTable.Split('\n'))
            {
                var f = line.Trim().Split('|'); if (f.Length < 8) continue;
                var r = new RuleDef { Key = f[0], Label = f[1], Group = "CRIMES", Type = "act", Sev = int.Parse(f[3]), Stars = int.Parse(f[4]), Rep = int.Parse(f[5]), Noise = f[7] == "yes", Opt = new string[0] };
                r.Def = f[6] + ":" + f[3] + ":" + f[4] + ":" + f[5];
                Catalog.Add(r); RuleByKey[r.Key] = r;
            }
        }
        static string CrimeGroup(RuleDef r) { var k = r.Key.Split('.'); return k.Length > 1 ? k[1].ToUpperInvariant() : ""; }

        static Dictionary<string, Dictionary<string, string>> DefaultTypes()
        {
            Func<string, Dictionary<string, string>> D = s => { var d = new Dictionary<string, string>(); foreach (var kv in s.Split(';')) { if (kv.Trim() == "") continue; var i = kv.IndexOf('='); d[kv.Substring(0, i).Trim()] = kv.Substring(i + 1).Trim(); } return d; };
            return new Dictionary<string, Dictionary<string, string>>
            {
                ["city"] = D("decay=false;show.zone.name.on.hud=true;rust.npcs.hostile=false;msg.enter=Welcome to Brick's City;msg.leave=You left the city: anything goes out there"),
                ["building"] = D("build.who=admins;sleeping.bags=false"),
                ["apartment"] = D("build.who=owner+guests;loot.placed.storage=owner+guests;pvp=false;any.damage.to.players=false;decay=false;damage.to.buildings=false;act.trespass.enter_apartment=on:2:2:-10"),
                ["airlock"] = D("pvp=false;any.damage.to.players=false;damage.to.sleepers=false;wanted.players.are.protected=false;criminals.unprotected.min=30;weapons.drawn=false;explosives.in.hand=false;build.who=admins;sleeping.bags=false;crafting=false;guards.search=false;explosive.damage=false;show.zone.name.on.hud=false"),
                ["custom"] = D(""),
            };
        }
        class ZonePreset { public string Type; public int Priority; public string Rules; }
        static readonly Dictionary<string, ZonePreset> ZonePresets = new Dictionary<string, ZonePreset>
        {
            ["cell_block"] = new ZonePreset { Type = "building", Priority = 4, Rules = "pvp=false;weapons.drawn=false;explosives.in.hand=false;show.zone.name.on.hud=true;heal.per.second=1;build.who=admins;guards.search=true;guards.search.chance=35;guards.sight=30;guards.response.1=warn;guards.response.2=fine;guards.response.3=arrest;witness.civilians=true;wanted.decay=240;curfew=0-5;act.weapons.draw_firearm=on:2:1:-5;act.weapons.draw_melee=on:1:1:-2;act.violence.punch=on:1:1:-5;act.contraband.carry_lockpick=on:2:1:-5;act.order.loitering=off:1:0:-1;msg.enter=Cell Block: lights out at midnight. Guards are watching." },
            ["yard"] = new ZonePreset { Type = "building", Priority = 3, Rules = "rollcall=muster;pvp=true;wanted.players.are.protected=false;weapons.drawn=true;explosives.in.hand=false;show.zone.name.on.hud=true;guards.sight=60;guards.fov=180;guards.response.1=ignore;guards.response.2=warn;guards.response.3=arrest;guards.shoot.at.stars=5;act.violence.punch=off:1:0:0;act.violence.melee_hit=on:1:1:-3;act.weapons.draw_melee=off:1:0:0;act.weapons.draw_firearm=on:2:1:-5;act.weapons.fire=on:3:2:-10;msg.enter=The Yard: fists are fine, guns are not." },
            ["main_street_safe"] = new ZonePreset { Type = "city", Priority = 2, Rules = "pvp=false;any.damage.to.players=true;damage.to.sleepers=false;wanted.players.are.protected=false;criminals.unprotected.min=10;weapons.drawn=false;explosives.in.hand=false;build.who=admins;show.zone.name.on.hud=true;heal.per.second=0;teleports=true;guards.sight=40;guards.search.chance=20;act.order.nudity=on:1:0:-3;act.order.masked=on:1:0:-2;msg.enter=Main Street: safe zone. Keep weapons holstered." },
            ["workshop"] = new ZonePreset { Type = "building", Priority = 4, Rules = "pvp=false;weapons.drawn=true;explosives.in.hand=false;crafting=true;gathering=true;build.who=admins;show.zone.name.on.hud=true;guards.search.chance=10;act.weapons.draw_firearm=off:2:0:0;act.weapons.draw_melee=off:1:0:0;act.contraband.craft_explosive=on:3:2:-15;msg.enter=Workshop: work hours. Tools out, guns down." },
            ["airlock_checkpoint"] = new ZonePreset { Type = "airlock", Priority = 8, Rules = "guards.search=true;guards.search.chance=100;guards.sight=15;max.stars.inside=2;weapons.drawn=false;teleports=false;act.weapons.armed_enter=on:2:1:-5;act.trespass.airlock_loiter=on:1:0:-3;msg.enter=Checkpoint: papers ready." },
            ["lawless"] = new ZonePreset { Type = "custom", Priority = 5, Rules = "pvp=true;any.damage.to.players=true;wanted.players.are.protected=false;weapons.drawn=true;explosives.in.hand=true;teleports=false;show.zone.name.on.hud=true;guards.sight=0;guards.hearing=0;witness.civilians=false;wanted.decay=0;msg.enter=No guards past this line. You are on your own." },
            ["black_market"] = new ZonePreset { Type = "building", Priority = 5, Rules = "pvp=false;gang.access=crooked;guards.sight=0;witness.civilians=false;act.contraband.blackmarket_deal=off:2:0:0;show.zone.name.on.hud=true;msg.enter=Black Market: you didn't see us, we didn't see you." },
            ["jail"] = new ZonePreset { Type = "building", Priority = 9, Rules = "pvp=false;any.damage.to.players=false;weapons.drawn=false;explosives.in.hand=false;teleports=false;crafting=false;build.who=admins;sleeping.bags=false;mount.vehicles=false;show.zone.name.on.hud=true;msg.enter=Holding cells. Do your time." },
            ["admin_area"] = new ZonePreset { Type = "building", Priority = 10, Rules = "gang.access=staff;pvp=false;any.damage.to.players=false;build.who=admins;teleports=true;max.stars.inside=0;act.trespass.restricted_area=on:3:3:-25;show.zone.name.on.hud=true;msg.enter=Staff only." },
            ["work_zone"] = new ZonePreset { Type = "building", Priority = 4, Rules = "pvp=false;weapons.drawn=false;show.zone.name.on.hud=true;guards.search.chance=15;msg.enter=Work zone: clock in, keep it clean." },
        };
        void ApplyPreset(ZoneDef z, string name)
        {
            ZonePreset pr; if (!ZonePresets.TryGetValue(name, out pr)) return;
            z.Type = pr.Type; z.Priority = pr.Priority; z.Preset = name; z.Rules.Clear();
            foreach (var kv in pr.Rules.Split(';')) { var i = kv.IndexOf('='); if (i > 0) z.Rules[kv.Substring(0, i)] = kv.Substring(i + 1); }
        }
        List<ZoneDef> ShippedZones()
        {
            Func<string, string, string, string, ZoneDef> Z = (id, name, sub, preset) => { var z = new ZoneDef { Id = id, Name = name, Sub = sub }; ApplyPreset(z, preset); return z; };
            return new List<ZoneDef>
            {
                Z("main_street", "Main Street", "Downtown", "main_street_safe"), Z("cell_block_c", "Cell Block C", "Prison core", "cell_block"),
                Z("the_yard", "The Yard", "Open ground", "yard"), Z("warden_office", "Warden Office", "Restricted", "admin_area"),
                Z("black_market", "Black Market", "Underground", "black_market"), Z("laundry_room", "Laundry Room", "Work zone", "work_zone"),
                Z("riverside_docks", "Riverside Docks", "Shipping", "lawless"), Z("gym_hall", "Gym Hall", "Training", "workshop"),
                Z("holding_cells", "Holding Cells", "Jail", "jail"), Z("workshop", "Workshop", "Crafting", "workshop"),
                Z("cell_block_d", "Cell Block D", "Prison core", "cell_block"), Z("m1_flat", "Flat C-14", "Mission 1", "cell_block"),
                Z("north_road", "North Road", "Outskirts", "lawless"), Z("tunnels", "Tunnels", "Underground", "lawless"),
            };
        }

        // ---------- load, grid, sets
        const float ZoneCell = 32f;
        readonly Dictionary<long, List<ZoneDef>> zoneGrid = new Dictionary<long, List<ZoneDef>>();
        readonly Dictionary<ulong, List<ZoneDef>> playerZones = new Dictionary<ulong, List<ZoneDef>>();
        readonly Dictionary<string, Dictionary<string, string>> setCache = new Dictionary<string, Dictionary<string, string>>();
        class ZoneState { public float AirlockStart; public bool LetIn; public long SlowTick; public Vector3 LastPos; public float StillSince; public float BannerAt; public long UnprotectedUntil; }
        readonly Dictionary<ulong, ZoneState> zstate = new Dictionary<ulong, ZoneState>();
        ZoneState ZS(BasePlayer p) { ZoneState s; if (!zstate.TryGetValue(p.userID, out s)) zstate[p.userID] = s = new ZoneState { LastPos = p.transform.position, StillSince = Time.realtimeSinceStartup }; return s; }
        static readonly Dictionary<string, string> NoRules = new Dictionary<string, string>();

        void ZonesInit()
        {
            BuildCatalog();
            Route("zones", CmdZones);
            Route("crimes", (p, a) => { ZV(p).Penal = TopZoneOf(p) ?? ZV(p).Sel; ZV(p).Pcat = "WEAPONS"; Open(p, "zone_penal"); });
            Route("zadmin", (p, a) => { ZEdStart(p); Open(p, "zone_admin"); }, true);
            Route("zone", CmdZone, true);
            Route("zonebanner", (p, a) => { var z = TopZone(Zs(p)); if (z != null) Banner(p, z); else Popup(p, "zone_banner", 5f); }, true);   // admin preview of the popup
            Route("airlock", (p, a) => Popup(p, "zone_airlock", 5f), true);   // admin preview of the popup
            Fill("zone_banner", FillZoneBanner); Fill("zone_airlock", FillAirlock); Fill("zone_list", FillZoneList); Fill("zone_penal", FillZonePenal); Fill("zone_admin", FillZoneAdmin);
            ZonesLoad();
        }
        void ZonesLoad()
        {
            zoneData = DataExists("zones") ? Load<ZoneFile>("zones") : new ZoneFile();
            if (zoneData.Zones.Count == 0) zoneData.Zones = ShippedZones();
            var def = DefaultTypes(); foreach (var kv in def) if (!zoneData.Types.ContainsKey(kv.Key)) zoneData.Types[kv.Key] = kv.Value;
            ZoneGridBuild();
            ZonesSave(true);
        }
        void ZonesSave(bool force) { Save("zones", zoneData); }
        void ZonesStart() { }
        bool ZoneReady(ZoneDef z) { return z.Enabled && z.SizeX > 0; }
        void ZoneGridBuild()
        {
            zoneGrid.Clear(); setCache.Clear();
            foreach (var z in zones.Where(ZoneReady))
            {
                var r = (z.Shape == "sphere" ? z.SizeX / 2f : Mathf.Sqrt(z.SizeX * z.SizeX + z.SizeZ * z.SizeZ) / 2f) + 1f;
                for (int x = Mathf.FloorToInt((z.X - r) / ZoneCell); x <= Mathf.FloorToInt((z.X + r) / ZoneCell); x++)
                    for (int c = Mathf.FloorToInt((z.Z - r) / ZoneCell); c <= Mathf.FloorToInt((z.Z + r) / ZoneCell); c++)
                    {
                        var k = ((long)x << 32) ^ (uint)c; List<ZoneDef> l; if (!zoneGrid.TryGetValue(k, out l)) zoneGrid[k] = l = new List<ZoneDef>(); l.Add(z);
                    }
            }
            foreach (var kv in playerZones.ToList()) playerZones[kv.Key] = kv.Value.Where(z => zones.Contains(z) && ZoneReady(z)).ToList();
        }
        static bool Inside(ZoneDef z, Vector3 pos)
        {
            var d = pos - z.Centre;
            if (z.Shape == "sphere") return d.magnitude <= z.SizeX / 2f;
            if (z.Yaw != 0) d = Quaternion.Euler(0, -z.Yaw, 0) * d;
            return Mathf.Abs(d.x) <= z.SizeX / 2f && Mathf.Abs(d.y) <= z.SizeY / 2f && Mathf.Abs(d.z) <= z.SizeZ / 2f;
        }
        List<ZoneDef> ZonesAt(Vector3 pos)
        {
            var k = ((long)Mathf.FloorToInt(pos.x / ZoneCell) << 32) ^ (uint)Mathf.FloorToInt(pos.z / ZoneCell);
            List<ZoneDef> l; var res = new List<ZoneDef>();
            if (zoneGrid.TryGetValue(k, out l)) foreach (var z in l) if (Inside(z, pos)) res.Add(z);
            res.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            return res;
        }
        List<ZoneDef> Zs(BasePlayer p) { List<ZoneDef> l; return p != null && playerZones.TryGetValue(p.userID, out l) ? l : new List<ZoneDef>(); }
        static ZoneDef TopZone(List<ZoneDef> set) { return set.Count > 0 ? set[0] : null; }
        Dictionary<string, string> RulesOf(List<ZoneDef> set)
        {
            if (set.Count == 0) return NoRules;
            var key = string.Join(",", set.Select(z => z.Id).ToArray());
            Dictionary<string, string> r; if (setCache.TryGetValue(key, out r)) return r;
            r = new Dictionary<string, string>();
            foreach (var z in set.AsEnumerable().Reverse())   // lowest priority first, higher ones overwrite
            {
                Dictionary<string, string> t; if (zoneData.Types.TryGetValue(z.Type, out t)) foreach (var kv in t) r[kv.Key] = kv.Value;
                foreach (var kv in z.Rules) r[kv.Key] = kv.Value;
            }
            setCache[key] = r; return r;
        }
        // effective value of one rule for a player / a spot
        string Rv(Dictionary<string, string> rules, string key) { string v; if (rules.TryGetValue(key, out v)) return v; RuleDef d; return RuleByKey.TryGetValue(key, out d) ? d.Def : ""; }
        string RuleOf(BasePlayer p, string key) { return Rv(RulesOf(Zs(p)), key); }
        string RuleAt(Vector3 pos, string key) { return Rv(RulesOf(ZonesAt(pos)), key); }
        bool RuleBool(BasePlayer p, string key) { return RuleOf(p, key) != "false"; }
        int RuleInt(BasePlayer p, string key) { int n; return int.TryParse(RuleOf(p, key), out n) ? n : 0; }
        string Eff(ZoneDef z, string key) { return Rv(RulesOf(new List<ZoneDef> { z }), key); }

        bool ZoneExists(string id) { return zones.Any(z => z.Id == id && ZoneReady(z)); }
        bool InZone(BasePlayer p, string id) { return Zs(p).Any(z => z.Id == id); }
        string ZoneName(string id) { var z = zones.FirstOrDefault(x => x.Id == id); return z != null ? z.Name : id == "" ? "" : id; }
        string TopZoneOf(BasePlayer p) { var z = TopZone(Zs(p).Where(x => !x.Auto || x.Type == "apartment").ToList()); return z != null ? z.Id : null; }
        string TopZoneAt(Vector3 pos) { var z = TopZone(ZonesAt(pos)); return z != null ? z.Id : null; }

        // ---------- the 1 s tick per player
        void ZonesTick(BasePlayer p)
        {
            var now = ZonesAt(p.transform.position); var old = Zs(p); var st = ZS(p);
            if (!now.Select(z => z.Id).SequenceEqual(old.Select(z => z.Id)))
            {
                playerZones[p.userID] = now;
                foreach (var z in old.Where(z => !now.Contains(z))) ZoneLeft(p, z);
                var entered = now.Where(z => !old.Contains(z)).ToList();
                foreach (var z in entered) ZoneEntered(p, z);
                if (entered.Count > 0) { var top = entered.OrderByDescending(z => z.Priority).First(); if (Eff(top, "show.zone.name.on.hud") == "true" || Eff(top, "msg.enter") != "") Banner(p, top); }
            }
            var rules = RulesOf(now);
            var heal = 0; int.TryParse(Rv(rules, "heal.per.second"), out heal);
            if (heal > 0 && p.health < p.MaxHealth() && !p.IsWounded()) p.Heal(heal);
            AirlockTick(p, now, st);
            // slow checks every 5 s
            if (++st.SlowTick % 5 == 0) SlowCrimeChecks(p, rules, st);
        }
        void ZoneEntered(BasePlayer p, ZoneDef z)
        {
            Interface.CallHook("OnBcZoneEnter", p, z.Id);
            QuestEvent(p, "VISIT", z.Id, 1);
            var stars = D(p).Stars;
            int max; if (int.TryParse(Eff(z, "max.stars.inside"), out max) && stars > max) ReportCrime(p, "act.trespass.restricted_area");
            var gang = Eff(z, "gang.access");
            if (gang != "any" && !GangAllowed(p, gang)) { Msg(p, z.Name + ": " + (gang == "staff" ? "staff only." : gang + " path only.")); ReportCrime(p, "act.trespass.restricted_area"); }
            if (z.Type == "apartment" && z.AptId != 0) { Apt a; if (apsData.Apts.TryGetValue(z.AptId, out a) && !CanEnter(a, p.userID) && !IsAdmin(p)) ReportCrime(p, "act.trespass.enter_apartment"); }
            var held = p.GetActiveItem(); if (held != null && IsGun(held.info.shortname)) ReportCrime(p, "act.weapons.armed_enter");
            LawZoneEntered(p, z);
        }
        void ZoneLeft(BasePlayer p, ZoneDef z)
        {
            Interface.CallHook("OnBcZoneExit", p, z.Id);
            var msg = Eff(z, "msg.leave"); if (msg != "" && z.Type != "airlock") Msg(p, msg);
            if (z.Type == "airlock") { var st = ZS(p); st.AirlockStart = 0; st.LetIn = false; Close(p, "zone_airlock"); }
            LawZoneLeft(p, z);
        }
        bool GangAllowed(BasePlayer p, string gang)
        {
            if (IsAdmin(p)) return true;
            if (gang == "staff") return permission.UserHasPermission(p.UserIDString, PermGuard);
            var path = D(p).Path;
            return gang == "lawful" ? path >= 0 : gang == "crooked" ? path < 0 : true;
        }
        void SlowCrimeChecks(BasePlayer p, Dictionary<string, string> rules, ZoneState st)
        {
            if (rules.Count == 0) return;
            if (Rv(rules, "act.order.nudity").StartsWith("on") && p.inventory.containerWear.itemList.Count == 0) ReportCrime(p, "act.order.nudity");
            if (Rv(rules, "act.order.masked").StartsWith("on") && p.inventory.containerWear.itemList.Any(i => cfg.Masks.Contains(i.info.shortname))) ReportCrime(p, "act.order.masked");
            if (Dist(p.transform.position, st.LastPos) > 1f) { st.LastPos = p.transform.position; st.StillSince = Time.realtimeSinceStartup; }
            else if (Rv(rules, "act.order.loitering").StartsWith("on") && Time.realtimeSinceStartup - st.StillSince > 300 && !p.IsSleeping()) { ReportCrime(p, "act.order.loitering"); st.StillSince = Time.realtimeSinceStartup; }
            var cur = Rv(rules, "curfew");
            if (cur != "off" && cur.Contains("-") && Rv(rules, "act.order.curfew").StartsWith("on"))
            {
                var parts = cur.Split('-'); int from, to; var h = GameHour();
                if (int.TryParse(parts[0], out from) && int.TryParse(parts[1], out to) && (from > to ? (h >= from || h < to) : (h >= from && h < to))) ReportCrime(p, "act.order.curfew");
            }
        }
        void ZonesLeft(BasePlayer p) { playerZones.Remove(p.userID); zstate.Remove(p.userID); zviews.Remove(p.userID); }

        // ---------- banner
        readonly Dictionary<ulong, string> bannerZone = new Dictionary<ulong, string>();
        void Banner(BasePlayer p, ZoneDef z)
        {
            var st = ZS(p); if (Time.realtimeSinceStartup - st.BannerAt < 3f) return;
            st.BannerAt = Time.realtimeSinceStartup; bannerZone[p.userID] = z.Id; Popup(p, "zone_banner", 5f);
        }
        void FillZoneBanner(BasePlayer p, View v)
        {
            string id; bannerZone.TryGetValue(p.userID, out id);
            var z = zones.FirstOrDefault(x => x.Id == id) ?? TopZone(Zs(p)); if (z == null) return;
            v.Text("5ang2n", Up(z.Name)).Text("1pvua8", Up(z.Type)).Text("zthm54", Eff(z, "msg.enter") != "" ? Eff(z, "msg.enter") : z.Sub);
            var chips = new List<KeyValuePair<string, string>>();
            if (Eff(z, "weapons.drawn") == "false") chips.Add(new KeyValuePair<string, string>("NO WEAPONS", CYellow));
            chips.Add(Eff(z, "pvp") == "false" ? new KeyValuePair<string, string>("SAFE ZONE", CGreen) : new KeyValuePair<string, string>("PVP ON", CRed));
            int sight; int.TryParse(Eff(z, "guards.sight"), out sight);
            if (sight > 0 && GuardsNear(z.Centre, Mathf.Max(z.SizeX, z.SizeZ) / 2f + sight)) chips.Add(new KeyValuePair<string, string>("GUARDS WATCHING", CBlue));
            var gang = Eff(z, "gang.access"); if (gang != "any") chips.Add(new KeyValuePair<string, string>(Up(gang) + " ONLY", COrange));
            int ms; if (int.TryParse(Eff(z, "max.stars.inside"), out ms) && ms < 5) chips.Add(new KeyValuePair<string, string>("MAX " + ms + " STARS", COrange));
            var ids = new[] { "hi4vls", "5w2p6n", "f3cu3i" }; var boxes = new[] { "9glhlk", "l565yx", "u088ih" };
            for (int i = 0; i < 3; i++) { if (i < chips.Count) v.Text(ids[i], chips[i].Key).TextColor(ids[i], chips[i].Value); else v.Hidden(boxes[i]); }
        }

        // ---------- airlocks: someone else's entrance; loitering is reported
        void AirlockTick(BasePlayer p, List<ZoneDef> set, ZoneState st)
        {
            var air = set.FirstOrDefault(z => z.Type == "airlock" && z.DoorId != 0);
            if (air == null || st.LetIn || CanEnterDoor(air.DoorId, p.userID) || IsAdmin(p)) { if (st.AirlockStart != 0 && air == null) { st.AirlockStart = 0; Close(p, "zone_airlock"); } return; }
            if (st.AirlockStart == 0) { st.AirlockStart = Time.realtimeSinceStartup; Open(p, "zone_airlock"); }
            var left = cfg.AirlockLoiterSeconds - (Time.realtimeSinceStartup - st.AirlockStart);
            if (left <= 0) { ReportCrime(p, "act.trespass.airlock_loiter"); st.AirlockStart = Time.realtimeSinceStartup; }
            if (((int)left) % 2 == 0) Refresh(p, "zone_airlock");
        }
        void AirlockOpened(int doorId)
        {
            foreach (var kv in playerZones)
                if (kv.Value.Any(z => z.Type == "airlock" && z.DoorId == doorId)) { ZoneState st; if (zstate.TryGetValue(kv.Key, out st)) { st.LetIn = true; st.AirlockStart = 0; } var p = BasePlayer.FindByID(kv.Key); if (p != null) Close(p, "zone_airlock"); }
        }
        void FillAirlock(BasePlayer p, View v)
        {
            var air = Zs(p).FirstOrDefault(z => z.Type == "airlock"); var st = ZS(p);
            AptDoor d = null; if (air != null) apsData.Doors.TryGetValue(air.DoorId, out d);
            v.Text("5au49a", "AIRLOCK - " + (d != null ? Up(d.Label) : "PRIVATE"));
            var left = st.AirlockStart == 0 ? cfg.AirlockLoiterSeconds : cfg.AirlockLoiterSeconds - (Time.realtimeSinceStartup - st.AirlockStart);
            v.Text("p5xqk8", Clock((long)Mathf.Max(0, left))).Text("7ce5r2", left < 15 ? "LEAVE NOW" : "MOVE ALONG");
            var fill = menus["zone_airlock"].Els.FirstOrDefault(e => e.Id != null && e.Name.Contains("fill")); if (fill != null) v.Bar(fill.Id, left / Mathf.Max(1, cfg.AirlockLoiterSeconds));
        }
        // the apartment room in the sky and the airlock in front of its street door
        void AutoZonesFor(Apt a)
        {
            var d = DoorOf(a); if (d.Id == 0) return;
            RemoveAutoZones(a);
            var w = SizeW(a.Size) * 3f; var h = SizeFloors(a.Size) * 3f; var o = Origin(a);
            var room = new ZoneDef { Id = "apt_" + a.Id, Name = d.Label, Sub = "Owner: " + a.OwnerName, Type = "apartment", Priority = 6, Auto = true, AptId = a.Id, DoorId = d.Id, X = o.x + w / 2, Y = o.y + h / 2, Z = o.z + w / 2, SizeX = w + 2, SizeY = h + 4, SizeZ = w + 2 };
            var air = new ZoneDef { Id = "airlock_" + d.Id, Name = d.Label + " Airlock", Sub = "Private entrance", Type = "airlock", Priority = 8, Auto = true, AptId = a.Id, DoorId = d.Id, X = d.X, Y = d.Y + 1, Z = d.Z, SizeX = 4, SizeY = 4, SizeZ = 4 };
            zones.Add(room); zones.Add(air); ZoneGridBuild();
        }
        void RemoveAutoZones(Apt a) { if (zones.RemoveAll(z => z.Auto && z.AptId == a.Id) > 0) ZoneGridBuild(); }

        // ---------- hooks (called from the shared hook handlers)
        // null = allowed, string = blocked with that message
        string ZoneBuildBlock(BasePlayer p, string shortname, Construction prefab)
        {
            if (IsAdmin(p)) return null;
            var rules = RulesOf(ZonesAt(p.transform.position));
            var who = Rv(rules, "build.who");
            if (who == "admins") return "You can't build here.";
            if (who == "owner" || who == "owner+guests")
            {
                var z = ZonesAt(p.transform.position).FirstOrDefault(x => x.AptId != 0); Apt a = null;
                if (z == null || !apsData.Apts.TryGetValue(z.AptId, out a) || !(a.Owner == p.userID || (who == "owner+guests" && CanEnter(a, p.userID)))) return "Only the renter can build here.";
            }
            if ((shortname == "sleepingbag" || shortname == "bed") && Rv(rules, "sleeping.bags") == "false") return "No beds or sleeping bags here.";
            return null;
        }
        object ZoneDamage(BaseCombatEntity ent, HitInfo info)
        {
            var rules = ent is BasePlayer ? RulesOf(Zs((BasePlayer)ent)) : RulesOf(ZonesAt(ent.transform.position));
            if (rules.Count == 0) return null;
            var victim = ent as BasePlayer; var attacker = info?.InitiatorPlayer;
            var dt = info?.damageTypes?.GetMajorityDamageType() ?? Rust.DamageType.Generic;
            if (victim != null)
            {
                if (Rv(rules, "any.damage.to.players") == "false") return true;
                if (victim.IsSleeping() && Rv(rules, "damage.to.sleepers") == "false") return true;
                if (dt == Rust.DamageType.Fall && Rv(rules, "fall.damage") == "false") return true;
                if (attacker != null && attacker != victim && Real(attacker) && Real(victim) && Rv(rules, "pvp") == "false")
                {
                    var unprot = Rv(rules, "wanted.players.are.protected") == "false" && D(victim).Stars > 0;
                    ZoneState vs; if (zstate.TryGetValue(victim.userID, out vs) && vs.UnprotectedUntil > Now()) unprot = true;
                    if (!unprot) return true;
                }
                if (attacker == null && info?.Initiator is BaseNpc == false && info?.Initiator is BasePlayer && ((BasePlayer)info.Initiator).IsNpc && !IsBcNpc(info.Initiator) && Rv(rules, "rust.npcs.hostile") == "false") return true;
                return null;
            }
            if (dt == Rust.DamageType.Decay) return Rv(rules, "decay") == "false" ? (object)true : null;
            if (info != null && (dt == Rust.DamageType.Explosion || info.WeaponPrefab is TimedExplosive) && Rv(rules, "explosive.damage") == "false") return true;
            if (ent is BuildingBlock || ent is global::Door) return Rv(rules, "damage.to.buildings") == "false" ? (object)true : null;
            if (ent is BaseVehicle || ent.GetParentEntity() is BaseVehicle) return Rv(rules, "damage.to.vehicles") == "false" ? (object)true : null;
            if (ent.OwnerID != 0 && !(ent is BasePlayer)) return Rv(rules, "damage.to.deployables") == "false" ? (object)true : null;
            return null;
        }
        // weapons.drawn / explosives.in.hand: a blocked item goes back into the main inventory
        bool ZoneHeldBlocked(BasePlayer p, Item item)
        {
            if (item == null || IsAdmin(p)) return false;
            var sn = item.info.shortname; var rules = RulesOf(Zs(p));
            var explosive = item.info.category == ItemCategory.Weapon && (sn.StartsWith("explosive.") || sn.StartsWith("grenade.") || sn == "rocket.launcher");
            var weapon = IsGun(sn) || IsMelee(item);
            if (explosive && Rv(rules, "explosives.in.hand") == "false") { Holster(p, item, "Explosives are not allowed here."); return true; }
            if (weapon && Rv(rules, "weapons.drawn") == "false" && !(permission.UserHasPermission(p.UserIDString, PermGuard) && OnDuty(p)))
            { Holster(p, item, "Weapons stay holstered here."); return true; }
            return false;
        }
        void Holster(BasePlayer p, Item item, string why)
        {
            NextTick(() => { if (p == null || item == null || item.parent != p.inventory.containerBelt) return; if (item.MoveToContainer(p.inventory.containerMain)) Msg(p, why + " (" + item.info.displayName.english + " moved to your bag)"); });
        }
        bool IsGun(string sn) { var def = ItemManager.FindItemDefinition(sn); return def != null && def.GetComponent<ItemModEntity>() != null && def.category == ItemCategory.Weapon && (sn.StartsWith("pistol.") || sn.StartsWith("rifle.") || sn.StartsWith("smg.") || sn.StartsWith("shotgun.") || sn.StartsWith("lmg.") || sn == "rocket.launcher" || sn == "multiplegrenadelauncher" || sn == "hmlmg" || sn == "minigun"); }
        static bool IsMelee(Item it)
        {
            if (it == null || it.info.category != ItemCategory.Weapon) return false;
            var e = it.GetHeldEntity(); return e is BaseMelee && !(e is Jackhammer);
        }
        bool ZoneLootBlocked(BasePlayer p, BaseEntity box)
        {
            if (p == null || box == null || IsAdmin(p)) return false;
            var rules = RulesOf(ZonesAt(box.transform.position));
            if (box is LootableCorpse || box is DroppedItemContainer) return Rv(rules, "loot.corpses") == "false";
            var who = Rv(rules, "loot.placed.storage");
            if (who == "anyone" || box.OwnerID == 0 || box.OwnerID == p.userID) return false;
            var z = ZonesAt(box.transform.position).FirstOrDefault(x => x.AptId != 0); Apt a = null;
            if (z != null && apsData.Apts.TryGetValue(z.AptId, out a) && who == "owner+guests" && CanEnter(a, p.userID)) return false;
            return true;
        }

        // ---------- zone_list and zone_penal
        class ZView { public string Filter = "all", Sel = "", Penal = "", Pcat = "WEAPONS"; public int Page; public long MarkAt; }
        readonly Dictionary<ulong, ZView> zviews = new Dictionary<ulong, ZView>();
        ZView ZV(BasePlayer p) { ZView v; if (!zviews.TryGetValue(p.userID, out v)) zviews[p.userID] = v = new ZView(); return v; }
        List<ZoneDef> ListZones(BasePlayer p, string filter)
        {
            var mine = AptOf(p.userID);
            return zones.Where(z => ZoneReady(z) && (filter == "all" ? !z.Auto : z.Type == filter) && (!z.Auto || (mine != null && z.AptId == mine.Id))).OrderByDescending(z => InZone(p, z.Id)).ThenBy(z => z.Name).ToList();
        }
        void CmdZones(BasePlayer p, string[] a)
        {
            var v = ZV(p);
            switch (Arg(a, 0))
            {
                case "": v.Filter = "all"; v.Page = 0; v.Sel = TopZoneOf(p) ?? ""; break;
                case "filter": v.Filter = Arg(a, 1, "all"); v.Page = 0; break;
                case "sel": v.Sel = Arg(a, 1); break;
                case "page": v.Page += Arg(a, 1) == "prev" ? -1 : 1; break;
                case "pcat": v.Pcat = Up(Arg(a, 1, "WEAPONS")); Open(p, "zone_penal"); Refresh(p, "zone_penal"); return;
                case "penal": v.Penal = v.Sel; v.Pcat = "WEAPONS"; Open(p, "zone_penal"); return;
                case "mark":
                {
                    var z = zones.FirstOrDefault(x => x.Id == Arg(a, 1)); if (z == null) return;
                    if (Now() - v.MarkAt < 10) { Msg(p, "Wait a moment before marking again."); return; }
                    v.MarkAt = Now(); MarkerShow(p, z.Centre, "zone", 60f); Msg(p, z.Name + " is marked for 60 s (" + (int)Dist(p.transform.position, z.Centre) + " m)."); return;
                }
            }
            Open(p, "zone_list"); Refresh(p, "zone_list");
        }
        static string ShortRule(string key, string val)
        {
            if (val == "true") return "ALLOWED"; if (val == "false") return "BLOCKED";
            if (key == "guards.sight") return val + " M"; if (key == "guards.search.chance") return val + "%";
            if (key == "guards.shoot.at.stars") return val == "0" ? "BLOCKED" : val + "+ STARS";
            return Up(val);
        }
        void FillZoneList(BasePlayer p, View v)
        {
            var zv = ZV(p); var list = ListZones(p, zv.Filter);
            var pages = Math.Max(1, (list.Count + 7) / 8); zv.Page = Mathf.Clamp(zv.Page, 0, pages - 1);
            var here = TopZoneOf(p);
            v.Text("aef69d", "YOU: " + (here != null ? Up(ZoneName(here)) : "OUTSIDE"));
            var filters = new[] { new[] { "yvzq2u", "all" }, new[] { "8yreep", "city" }, new[] { "gitocq", "building" }, new[] { "a8zbdl", "apartment" }, new[] { "3fhpox", "airlock" }, new[] { "32krsr", "custom" } };
            foreach (var f in filters) v.Color(f[0], Tab(zv.Filter == f[1])).Command(f[0], "bcp.c zones filter " + f[1]);
            var rows = new[] { new[] { "jpbpik", "40mf0p", "4qfqbz", "l0xz6f", "nv7e5f", "bk824i" }, new[] { "skn6m8", "xlzdz6", "wwgax3", "gia7e3", "jdb9gu", "um3fr8" }, new[] { "cd3lib", "poyc9c", "efsafo", "wv0msh", "pnzghq", "57slwk" },
                               new[] { "tql4lk", "kin6af", "pzl2l5", "yzh5jf", "sipnjd", "idsg0w" }, new[] { "76slm6", "xkvcik", "172576", "v3b5kv", "720cl6", "7fezby" }, new[] { "4xyeoz", "o7qr0u", "hocg7j", "42nqmc", "s5ddl0", "ke83mk" },
                               new[] { "yqz0fb", "njslht", "tafq8x", "tuhoeb", "9g1ljp", "qzou7e" }, new[] { "atf9vj", "hzax75", "jy39ht", "k9ebal", "3o9jqp", "95w0m3" } };
            for (int i = 0; i < 8; i++)
            {
                var k = zv.Page * 8 + i; var r = rows[i];
                if (k >= list.Count) { v.Hidden(r[0]); continue; }
                var z = list[k]; var safe = Eff(z, "pvp") == "false";
                v.Command(r[0], "bcp.c zones sel " + z.Id).Color(r[0], z.Id == zv.Sel ? "1 0.478 0.102 0.22" : InZone(p, z.Id) ? "0.239 0.863 0.518 0.12" : "1 1 1 0.04");
                v.Text(r[1], z.Name + (InZone(p, z.Id) ? "   (you are here)" : "")).Text(r[2], z.Sub).Text(r[3], Up(z.Type)).Text(r[4], RulesOf(new List<ZoneDef> { z }).Count + " rules");
                v.Text(r[5], safe ? "SAFE" : "PVP").TextColor(r[5], safe ? CGreen : CRed);
            }
            v.Text("oxx14d", list.Count == 0 ? "No zones of this type" : "Page " + (zv.Page + 1) + " of " + pages + "  -  " + list.Count + " zones");
            var sel = zones.FirstOrDefault(z => z.Id == zv.Sel && ZoneReady(z)) ?? list.FirstOrDefault();
            if (sel == null) { v.Text("31rcrm", "NO ZONE SELECTED").Text("dtranj", "Pick a zone on the left"); return; }
            zv.Sel = sel.Id;
            var safe2 = Eff(sel, "pvp") == "false";
            v.Text("31rcrm", Up(sel.Name)).Text("nujr3f", Up(sel.Type)).Text("nv9fvq", safe2 ? "SAFE" : "PVP").TextColor("nv9fvq", safe2 ? CGreen : CRed);
            v.Text("dtranj", "Prio " + sel.Priority + "  -  " + (sel.Shape == "sphere" ? "radius " + (int)(sel.SizeX / 2) + " m" : (int)sel.SizeX + " x " + (int)sel.SizeZ + " m"));
            Action<string, string, string> row = (lab, val, key) => { var x = Eff(sel, key); v.Text(val, ShortRule(key, x)).TextColor(val, x == "false" ? CRed : x == "true" ? CGreen : CWhite); };
            row("nrl96v", "3trse5", "pvp"); row("0bqee5", "wfsdfg", "weapons.drawn"); row("2cacew", "b2d7yp", "explosives.in.hand"); row("ry6sub", "z7svcl", "fall.damage");
            row("yrqvlg", "w9uhnl", "build.who"); row("vqa1m0", "jp3i68", "sleeping.bags"); row("qljqd8", "9xzj1h", "damage.to.buildings");
            v.Text("fi98a3", Eff(sel, "guards.search") == "false" ? "NO" : Eff(sel, "guards.search.chance") + "%");
            row("i2jwcs", "wgtpwh", "guards.sight"); row("blrjcp", "ul6lh6", "guards.shoot.at.stars"); row("uu7ltq", "hgt08o", "guards.bribe");
            row("kk7c4v", "hc4igw", "loot.placed.storage"); row("xvhxca", "ihynjz", "loot.corpses");
            v.Command("vzdnbd", "bcp.c zones penal").Command("cieum3", "bcp.c zones mark " + sel.Id);
        }
        void FillZonePenal(BasePlayer p, View v)
        {
            var zv = ZV(p); var z = zones.FirstOrDefault(x => x.Id == (zv.Penal != "" ? zv.Penal : zv.Sel)) ?? TopZone(Zs(p));
            var rules = z != null ? RulesOf(new List<ZoneDef> { z }) : NoRules;
            var tabs = new Dictionary<string, string> { ["WEAPONS"] = "h7k9rq", ["VIOLENCE"] = "xg4243", ["PROPERTY"] = "7lkgt4", ["TRESPASS"] = "ejs1yx", ["CONTRABAND"] = "51wue9", ["ORDER"] = "jay4zi", ["LAW"] = "liuk24", ["GOOD"] = "k5t01z" };
            foreach (var kv in tabs) v.Color(kv.Value, Tab(zv.Pcat == kv.Key)).Command(kv.Value, "bcp.c zones pcat " + kv.Key);
            v.Text("kw37mc", zv.Pcat == "GOOD" ? "GOOD DEEDS" : zv.Pcat + " OFFENCES");
            v.Text("9lblfk", "Zone: " + (z != null ? z.Name + "  -  " + TypeCap(z.Type) : "outside the zones (no guards)"));
            var list = Catalog.Where(r => r.Type == "act" && CrimeGroup(r) == zv.Pcat).ToList();
            var off = new[] { "320oip", "6fujh1", "9be0ip", "raqc5x", "y3s8v6", "ntu6fr", "gtf2n3", "amavab", "m89dag" };
            var chip = new[] { "11a2kl", "8r402q", "bte1l7", "0otfjd", "h863c2", "68b4rx", "9jbl1y", "lkka5e", "f1t3bc" };
            var rep = new[] { "g65zhy", "tpq3dd", "2a9lvk", "ykuyxt", "asnzy7", "8wvpx7", "vtd7re", "2y4ro1", "siqaxv" };
            var stars = N("zone_penal", "Stars").Concat(N("zone_penal", "No stars")).ToArray();
            for (int i = 0; i < off.Length; i++)
            {
                if (i >= list.Count) { v.Hidden(off[i]).Hidden(chip[i]).Hidden(rep[i]); foreach (var s in StarsOfRow(stars, off[i])) v.Hidden(s); continue; }
                var r = list[i]; var a = ParseAct(Rv(rules, r.Key));
                var on = z != null && a.On;
                v.Text(off[i], r.Label + (on ? "" : "   (not a crime here)")).TextColor(off[i], on ? CWhite : CGrey);
                v.Text(chip[i], a.Sev == 1 ? "GREEN" : a.Sev == 2 ? "YELLOW" : "RED").TextColor(chip[i], a.Sev == 1 ? CGreen : a.Sev == 2 ? CYellow : CRed);
                v.Text(rep[i], (a.Rep > 0 ? "+" : "") + a.Rep + " REP  -  " + (zv.Pcat == "GOOD" ? "no fine" : Money(FineFor(a.Sev)))).TextColor(rep[i], a.Rep < 0 ? CRed : CGreen);
                foreach (var s in StarsOfRow(stars, off[i])) v.Text(s, a.Stars == 0 ? "no stars" : "+" + a.Stars + " " + (a.Stars == 1 ? "star" : "stars"));
            }
            if (list.Count == 0) v.Text(off[0], "No crimes of this kind here");
        }
        // the stars text of a penal row: same y as the row's offence text
        IEnumerable<string> StarsOfRow(string[] stars, string offence)
        {
            Func<string, float> y = id => { List<El> l; if (!menus["zone_penal"].ById.TryGetValue(id, out l)) return -1; foreach (JObject c in (JArray)l[0].Obj["components"]) if ((string)c["type"] == "RectTransform") { var mn = ((string)c["offsetmin"]).Split(' '); return float.Parse(mn[1], CultureInfo.InvariantCulture); } return -1; };
            var oy = y(offence); return stars.Where(s => Mathf.Abs(y(s) - oy) < 12f);
        }
        static string TypeCap(string t) { return t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t.Substring(1); }
        struct Act { public bool On; public int Sev, Stars, Rep; }
        static Act ParseAct(string v)
        {
            var f = (v ?? "").Split(':'); var a = new Act { On = f.Length > 0 && f[0] == "on", Sev = 1 };
            if (f.Length >= 4) { int.TryParse(f[1], out a.Sev); int.TryParse(f[2], out a.Stars); int.TryParse(f[3], out a.Rep); }
            a.Sev = Mathf.Clamp(a.Sev, 1, 3); return a;
        }

        // ---------- zone_admin
        class ZEd { public string Sel = "", Cat = "PLAYERS", Find = "", Status = ""; public int RPage; public ZoneDef Draft; public bool Dirty; public int Mode; public Vector3 P1; public long DelArm; }
        readonly Dictionary<ulong, ZEd> zeds = new Dictionary<ulong, ZEd>();
        ZEd ZE(BasePlayer p) { ZEd e; if (!zeds.TryGetValue(p.userID, out e)) zeds[p.userID] = e = new ZEd(); return e; }
        static ZoneDef CloneZone(ZoneDef z) { return JsonConvert.DeserializeObject<ZoneDef>(JsonConvert.SerializeObject(z)); }
        void ZEdStart(BasePlayer p)
        {
            var e = ZE(p); if (e.Draft != null) return;
            var z = zones.FirstOrDefault(x => x.Id == TopZoneOf(p)) ?? zones.FirstOrDefault(x => !x.Auto);
            if (z != null) { e.Sel = z.Id; e.Draft = CloneZone(z); }
        }
        void CmdZone(BasePlayer p, string[] a)
        {
            if (Arg(a, 0) == "prison") { CmdZonePrison(p, a.Skip(1).ToArray()); return; }
            if (Arg(a, 0) != "ed") { Msg(p, "Zone editor: /zadmin  (prison rooms: /zone prison)  (presets: /zone ed preset <" + string.Join("|", ZonePresets.Keys.ToArray()) + ">)"); return; }
            var e = ZE(p); ZEdStart(p); var d = e.Draft; var w = Arg(a, 1); e.Status = "";
            switch (w)
            {
                case "sel":
                {
                    var z = zones.FirstOrDefault(x => x.Id == Arg(a, 2)); if (z == null) break;
                    if (e.Dirty) Msg(p, "Unsaved changes to " + e.Sel + " were dropped.");
                    e.Sel = z.Id; e.Draft = CloneZone(z); e.Dirty = false; e.RPage = 0; break;
                }
                case "find": e.Find = Rest(a, 2).ToLowerInvariant(); break;
                case "new":
                {
                    var n = 1; while (zones.Any(x => x.Id == "zone_" + n)) n++;
                    var pos = p.transform.position;
                    e.Draft = new ZoneDef { Id = "zone_" + n, Name = "New zone", Type = "custom", Priority = 4, X = pos.x, Y = pos.y + 3, Z = pos.z, SizeX = 20, SizeY = 8, SizeZ = 20, Yaw = p.eyes.rotation.eulerAngles.y };
                    e.Sel = e.Draft.Id; e.Dirty = true; e.Mode = 1; e.Status = "New zone: walk to corner 1, press MIDDLE MOUSE (or /zone ed point)"; break;
                }
                case "name": if (d != null && Rest(a, 2).Length > 0 && Rest(a, 2).Length <= 32) { d.Name = Rest(a, 2); e.Dirty = true; } break;
                case "prio": if (d != null) { var n = ArgInt(a, 2); d.Priority = Mathf.Clamp(Arg(a, 2) == "-1" || Arg(a, 2) == "1" || Arg(a, 2) == "+1" ? d.Priority + n : n, 1, 10); e.Dirty = true; } break;
                case "enabled": if (d != null) { d.Enabled = !d.Enabled; e.Dirty = true; } break;
                case "ztype": if (d != null && zoneData.Types.ContainsKey(Arg(a, 2))) { d.Type = Arg(a, 2); e.Dirty = true; } break;
                case "shape": if (d != null) { d.Shape = d.Shape == "box" ? "sphere" : "box"; e.Dirty = true; } break;
                case "preset": if (d != null && ZonePresets.ContainsKey(Arg(a, 2))) { ApplyPreset(d, Arg(a, 2)); e.Dirty = true; e.Status = "Preset " + Arg(a, 2) + " applied"; } else Msg(p, "Presets: " + string.Join(", ", ZonePresets.Keys.ToArray())); break;
                case "cat": { var c = Up(Arg(a, 2, "PLAYERS")); e.RPage = e.Cat == c ? e.RPage + 1 : 0; e.Cat = c; break; }
                case "rpage": e.RPage = Math.Max(0, e.RPage + (Arg(a, 2) == "prev" ? -1 : 1)); break;
                case "rule": if (d != null) ZEdRule(p, e, Arg(a, 2), Rest(a, 3)); break;
                case "val": if (d != null) { var key = ZEdInputKey(e, ArgInt(a, 2)); if (key != null) ZEdRule(p, e, key, Rest(a, 3)); } break;
                case "mode":
                    if (d == null) break;
                    if (Arg(a, 2) == "move") { var pos = p.transform.position; d.X = pos.x; d.Y = pos.y + d.SizeY / 2f - 1; d.Z = pos.z; d.Yaw = p.eyes.rotation.eulerAngles.y; e.Dirty = true; e.Status = "Moved here"; DrawZone(p, d); }
                    else { e.Mode = 1; e.Status = "SET SIZE: corner 1 = MIDDLE MOUSE (or /zone ed point)"; CloseTop(p); Msg(p, "Walk to the first corner and press the middle mouse button (or type /zone ed point)."); return; }
                    break;
                case "point": ZoneMarkPoint(p); return;
                case "tp": if (d != null) Teleport(p, d.Centre); break;
                case "del":
                    if (d == null) break;
                    if (d.Auto) { e.Status = "Apartment zones are removed with their apartment"; break; }
                    if (Now() - e.DelArm > 5) { e.DelArm = Now(); e.Status = "Click DELETE again to delete " + d.Name; break; }
                    zones.RemoveAll(x => x.Id == d.Id); ZoneGridBuild(); ZonesSave(true); Log("zone", p.displayName + " deleted zone " + d.Id);
                    e.Draft = null; e.Sel = ""; e.Dirty = false; ZEdStart(p); e.Status = "Deleted"; break;
                case "save":
                {
                    if (d == null) break;
                    if (d.Name.Length < 1 || d.Name.Length > 32) { e.Status = "Name must be 1-32 letters"; break; }
                    if (d.SizeX <= 0) { e.Status = "Set a size first (SET SIZE)"; break; }
                    var i = zones.FindIndex(x => x.Id == d.Id); var copy = CloneZone(d);
                    if (i >= 0) zones[i] = copy; else zones.Add(copy);
                    ZoneGridBuild(); ZonesSave(true); e.Dirty = false; e.Status = "Saved"; Log("zone", p.displayName + " saved zone " + d.Id); break;
                }
            }
            Open(p, "zone_admin"); Refresh(p, "zone_admin");
        }
        void ZEdRule(BasePlayer p, ZEd e, string key, string val)
        {
            RuleDef r; if (!RuleByKey.TryGetValue(key, out r)) return;
            var d = e.Draft; string own; d.Rules.TryGetValue(key, out own);
            var inherited = Rv(RulesOf(new List<ZoneDef> { new ZoneDef { Type = d.Type } }), key);
            var cur = own ?? inherited;
            string nv = null;
            if (val == "inherit") { d.Rules.Remove(key); e.Dirty = true; return; }
            if (r.Type == "bool") nv = cur == "false" ? "true" : "false";
            else if (r.Type == "choice") { var i = Array.IndexOf(r.Opt, cur); nv = r.Opt[(i + 1) % r.Opt.Length]; }
            else if (r.Type == "act") { if (own == null) nv = "on" + cur.Substring(cur.IndexOf(':')); else if (own.StartsWith("on")) nv = "off" + own.Substring(own.IndexOf(':')); else { d.Rules.Remove(key); e.Dirty = true; return; } }
            else if (r.Type == "int") { int n; if (val == "toggle" || val == "next") { var i = Array.IndexOf(r.Opt, cur); nv = r.Opt.Length > 0 ? r.Opt[(i + 1) % r.Opt.Length] : cur; } else if (int.TryParse(val, out n) && n >= 0 && n <= 100000) nv = n.ToString(); else { Msg(p, r.Label + ": type a number."); return; } }
            else nv = val;
            if (nv == inherited && r.Type != "act") d.Rules.Remove(key); else d.Rules[key] = nv;
            e.Dirty = true;
        }
        // the 16 rule rows: 13 button rows (toggle/cycle) and 3 text-box rows, filled from the selected group
        static readonly string[][] ZBtnRows = {
            new[] { "ptk44k", "p5gmpo" }, new[] { "ceqksx", "u8nlg9" }, new[] { "jxngqi", "dzin11" }, new[] { "k1j7j9", "qojz1o" }, new[] { "02yep6", "bmohqh" }, new[] { "8fv31v", "dr9tsd" }, new[] { "7ycbkk", "kgdtah" },
            new[] { "c94d21", "6ylc0p" }, new[] { "ddkbtp", "sj2qxv" }, new[] { "9crun5", "sb5cu4" }, new[] { "axy4zx", "j7lpf9" }, new[] { "e8wwu9", "yjrn96" }, new[] { "copbso", "e0dbgt" } };
        static readonly string[][] ZInRows = { new[] { "8eum0l", "r1s69e" }, new[] { "l4p2t0", "8h54eo" }, new[] { "bhjs95", "spjmnr" } };
        List<RuleDef> ZEdBtnRules(ZEd e) { return Catalog.Where(r => r.Group == e.Cat && (r.Type == "bool" || r.Type == "choice" || r.Type == "act")).ToList(); }
        List<RuleDef> ZEdInRules(ZEd e) { return Catalog.Where(r => r.Group == e.Cat && (r.Type == "int" || r.Type == "text")).ToList(); }
        int ZEdPages(ZEd e) { return Math.Max(1, Math.Max((ZEdBtnRules(e).Count + 12) / 13, (ZEdInRules(e).Count + 2) / 3)); }
        string ZEdInputKey(ZEd e, int row) { var l = ZEdInRules(e); var k = (e.RPage % ZEdPages(e)) * 3 + row; return k >= 0 && k < l.Count ? l[k].Key : null; }
        void FillZoneAdmin(BasePlayer p, View v)
        {
            var e = ZE(p); ZEdStart(p); var d = e.Draft;
            var list = zones.Where(z => e.Find == "" || z.Id.Contains(e.Find) || z.Name.ToLowerInvariant().Contains(e.Find)).OrderBy(z => z.Auto).ThenByDescending(z => z.Priority).ToList();
            v.Text("ligt79", zones.Count + " zones  -  " + zones.Count(ZoneReady) + " placed  -  " + Catalog.Count(r => r.Type == "act") + " crimes");
            v.Input("tvgbvr", e.Find).Command("tvgbvr", "bcp.c zone ed find");
            var rows = new[] { new[] { "8rn7e7", "kv4o9b", "lsf3ve" }, new[] { "h41msu", "cydmip", "7om0gl" }, new[] { "m0l17a", "vwe4lw", "sk8fd4" }, new[] { "z9ctem", "j1suqj", "kpelbu" }, new[] { "sbvllk", "3elfv7", "mzmttp" },
                               new[] { "30vl01", "jn90c4", "eiw1ay" }, new[] { "0smkun", "2tdu05", "dk0mpg" }, new[] { "2j3agl", "ugb1dd", "30fyyp" }, new[] { "lvzqn2", "bu0na2", "u65fdz" }, new[] { "kqosr8", "mjborc", "vbzle0" } };
            var start = Math.Max(0, Math.Min(list.FindIndex(z => z.Id == e.Sel) - 4, list.Count - rows.Length));
            for (int i = 0; i < rows.Length; i++)
            {
                var k = start + i; if (k >= list.Count) { v.Hidden(rows[i][0]); continue; }
                var z = list[k];
                v.Command(rows[i][0], "bcp.c zone ed sel " + z.Id).Color(rows[i][0], z.Id == e.Sel ? "1 0.478 0.102 0.25" : "1 1 1 0.04");
                v.Text(rows[i][1], z.Name + (ZoneReady(z) ? "" : z.SizeX <= 0 ? "  (no size)" : "  (off)")).TextColor(rows[i][1], ZoneReady(z) ? CWhite : CGrey);
                v.Text(rows[i][2], TypeCap(z.Type) + "  -  prio " + z.Priority + (z.Auto ? "  -  auto" : ""));
            }
            if (d == null) { v.Text("rhw5u8", "No zone. CREATE ZONE to start."); return; }
            v.Input("tv9vbm", d.Name).Command("tv9vbm", "bcp.c zone ed name").Input("jgtgk1", d.Priority.ToString()).Command("jgtgk1", "bcp.c zone ed prio");
            v.Color("1rcs77", d.Enabled ? CGreen : "0.3 0.3 0.32 1").Label("1rcs77", d.Enabled ? "ON" : "OFF", CWhite, 12);
            v.Text("0m761t", "SIZE (" + Up(d.Shape) + ")").Text("5vb3l7", d.SizeX <= 0 ? "not placed: SET SIZE" : d.Shape == "sphere" ? "radius " + F(d.SizeX / 2) + " m" : F(d.SizeX) + " x " + F(d.SizeY) + " x " + F(d.SizeZ) + " m").TextColor("5vb3l7", d.SizeX <= 0 ? CRed : CWhite);
            var types = new[] { new[] { "exu3b7", "city" }, new[] { "lgb0po", "building" }, new[] { "677dr2", "apartment" }, new[] { "gsh09t", "airlock" }, new[] { "xlc27h", "custom" } };
            foreach (var t in types) v.Color(t[0], Tab(d.Type == t[1])).Command(t[0], "bcp.c zone ed ztype " + t[1]);
            v.Text("rhw5u8", e.Status != "" ? e.Status : (e.Dirty ? "UNSAVED CHANGES  -  " : "") + d.Rules.Count + " rules changed" + (d.Preset != "" ? "  -  preset " + d.Preset : "") + "  -  /zone ed preset <name>, /zone ed shape").TextColor("rhw5u8", e.Dirty || e.Status != "" ? CYellow : CGrey);
            var cats = new[] { new[] { "obscn7", "PLAYERS" }, new[] { "2qzmzs", "BUILDING" }, new[] { "bd9d7p", "LOOT" }, new[] { "qakkmi", "NPCS" }, new[] { "eesfft", "GUARDS" }, new[] { "t5qjg2", "MESSAGES" }, new[] { "io6hkw", "CRIMES" } };
            foreach (var c in cats) v.Color(c[0], Tab(e.Cat == c[1])).Command(c[0], "bcp.c zone ed cat " + c[1]);
            var pages = ZEdPages(e); var pg = e.RPage % pages;
            var own = d.Rules; var eff = RulesOf(new List<ZoneDef> { d });
            var btn = ZEdBtnRules(e); var inp = ZEdInRules(e);
            for (int i = 0; i < ZBtnRows.Length; i++)
            {
                var k = pg * 13 + i; var row = ZBtnRows[i];
                if (k >= btn.Count) { v.Hidden(ParentOf("zone_admin", row[0]) ?? row[0]).Hidden(row[1]); continue; }
                var r = btn[k]; var val = Rv(eff, r.Key); var mine = own.ContainsKey(r.Key);
                string shown, col;
                if (r.Type == "act") { var a = ParseAct(val); shown = a.On ? (a.Sev == 1 ? "G" : a.Sev == 2 ? "Y" : "R") + " +" + a.Stars + "* " + a.Rep : "OFF"; col = a.On ? (a.Sev == 3 ? CRed : a.Sev == 2 ? "0.75 0.6 0.1 1" : CGreen) : "0.3 0.3 0.32 1"; }
                else if (r.Type == "bool") { shown = val == "true" ? "ON" : "OFF"; col = val == "true" ? CGreen : "0.45 0.2 0.2 1"; }
                else { shown = Up(val); col = COrange; }
                v.Text(row[0], r.Label + (mine ? "  *" : "")).TextColor(row[0], mine ? COrange : CWhite);
                v.Command(row[1], "bcp.c zone ed rule " + r.Key + " toggle").Color(row[1], col);
                if (row[1] == "sb5cu4") v.Text("sb5cu4", shown); else v.Label(row[1], shown, CWhite, 10);
            }
            for (int i = 0; i < ZInRows.Length; i++)
            {
                var k = pg * 3 + i; var row = ZInRows[i];
                if (k >= inp.Count) { v.Hidden(ParentOf("zone_admin", row[0]) ?? row[0]).Hidden(row[1]); continue; }
                var r = inp[k]; var mine = own.ContainsKey(r.Key);
                v.Text(row[0], r.Label + (mine ? "  *" : "")).TextColor(row[0], mine ? COrange : CWhite);
                v.Input(row[1], Rv(eff, r.Key)).Command(row[1], "bcp.c zone ed val " + i);
            }
            v.Text("xnn080", "Page " + (pg + 1) + " of " + pages + (pages > 1 ? "  -  click " + e.Cat + " again for more" : "") + "   * = set in this zone");
        }

        // SET SIZE: two points with the middle mouse button (or /zone ed point)
        void ZoneMarkPoint(BasePlayer p)
        {
            ZEd e; if (!IsAdmin(p) || !zeds.TryGetValue(p.userID, out e) || e.Mode == 0 || e.Draft == null) return;
            var pos = p.transform.position; var d = e.Draft;
            if (e.Mode == 1) { e.P1 = pos; e.Mode = 2; Msg(p, "Corner 1 set. Walk to the opposite corner and press the middle mouse again."); return; }
            e.Mode = 0;
            if (d.Shape == "sphere") { d.X = e.P1.x; d.Y = e.P1.y; d.Z = e.P1.z; d.SizeX = Mathf.Max(4f, Dist(e.P1, pos) * 2f); }
            else
            {
                var lo = Mathf.Min(e.P1.y, pos.y) - 1f; var hi = Mathf.Max(4f, Mathf.Abs(e.P1.y - pos.y) + 4f);
                d.Yaw = 0; d.X = (e.P1.x + pos.x) / 2; d.Z = (e.P1.z + pos.z) / 2; d.SizeX = Mathf.Max(2f, Mathf.Abs(e.P1.x - pos.x)); d.SizeZ = Mathf.Max(2f, Mathf.Abs(e.P1.z - pos.z)); d.SizeY = hi; d.Y = lo + hi / 2f;
            }
            e.Dirty = true; e.Status = "Size set. SAVE ZONE to keep it.";
            DrawZone(p, d); Msg(p, "Zone size set: " + F(d.SizeX) + " x " + F(d.SizeY) + " x " + F(d.SizeZ) + " m. Open /zadmin and SAVE ZONE.");
            Open(p, "zone_admin");
        }
        void DrawZone(BasePlayer p, ZoneDef z)
        {
            if (!p.IsAdmin) return;
            if (z.Shape == "sphere") { p.SendConsoleCommand("ddraw.sphere", 10f, Color.green, z.Centre, z.SizeX / 2f); return; }
            var rot = Quaternion.Euler(0, z.Yaw, 0); var h = new Vector3(z.SizeX / 2, z.SizeY / 2, z.SizeZ / 2);
            var c = new Vector3[8]; int n = 0;
            foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 }) c[n++] = z.Centre + rot * new Vector3(h.x * sx, h.y * sy, h.z * sz);
            int[,] edges = { { 0, 1 }, { 0, 2 }, { 0, 4 }, { 1, 3 }, { 1, 5 }, { 2, 3 }, { 2, 6 }, { 3, 7 }, { 4, 5 }, { 4, 6 }, { 5, 7 }, { 6, 7 } };
            for (int i = 0; i < 12; i++) p.SendConsoleCommand("ddraw.line", 10f, Color.green, c[edges[i, 0]], c[edges[i, 1]]);
        }
