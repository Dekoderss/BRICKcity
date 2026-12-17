        // NPCs: the city's people, from data/BrickCityPrison/npcs.json. A body is a plain player-prefab BasePlayer with a fake id
        // (no Rust AI): it stands, patrols a recorded path or wanders. E opens npc_talk, taxi drivers are a teleport network,
        // guards stop, search and (when a player is hostile) shoot. Per-player markers and the mission tracker HUD live here too.
        class NpcPt { public float X, Y, Z, Wait; [JsonIgnore] public Vector3 Pos { get { return new Vector3(X, Y, Z); } } }
        class LoadItem { public string Short = "", Slot = "wear"; public ulong Skin; public int Amount = 1; }
        class NpcDef
        {
            public string Id = "", Name = "", Role = "citizen", Move = "stand";
            public float X, Y, Z, Yaw, WanderRadius = 15f, RespawnSeconds = 300f;
            public bool Hurtable, Lootable, Enabled = true, PathLoop = true;
            public List<NpcPt> Path = new List<NpcPt>();
            public List<LoadItem> Loadout = new List<LoadItem>();
            public Dictionary<string, List<string>> Lines = new Dictionary<string, List<string>>();
            public Dictionary<string, string> Opt = new Dictionary<string, string>();
            public List<string> Quests = new List<string>();
            public long Talks, Stops, Fines;
            [JsonIgnore] public bool Placed { get { return X != 0 || Z != 0; } }
            [JsonIgnore] public Vector3 Pos { get { return new Vector3(X, Y, Z); } }
        }
        class NpcFile
        {
            public List<NpcDef> Npcs = new List<NpcDef>();
            public List<float[]> JailSpots = new List<float[]>(); public float[] JailRelease;
            public Dictionary<string, int> TaxiFares = new Dictionary<string, int>();
        }
        class NpcRt
        {
            public NpcDef Def; public BasePlayer Body; public int Idx, Dir = 1; public float WaitUntil, StepAt, RespawnAt, TalkUntil, LastShot;
            public Vector3 Target; public bool HasTarget;
        }
        NpcFile npcData;
        readonly Dictionary<string, NpcRt> npcLive = new Dictionary<string, NpcRt>();
        readonly Dictionary<ulong, NpcRt> npcByNet = new Dictionary<ulong, NpcRt>();
        readonly HashSet<ulong> npcCorpses = new HashSet<ulong>();
        readonly Dictionary<ulong, float> hostile = new Dictionary<ulong, float>();   // player -> realtime until guards shoot
        readonly Dictionary<ulong, string> talkWith = new Dictionary<ulong, string>();
        readonly Dictionary<string, KeyValuePair<string, float>> lineMemo = new Dictionary<string, KeyValuePair<string, float>>();
        readonly Dictionary<ulong, float> talkCd = new Dictionary<ulong, float>(), chatterAt = new Dictionary<ulong, float>();
        Timer walkTimer;
        static readonly string[] Roles = { "quest", "guard", "taxi", "landlord", "profession", "citizen" };
        static readonly Dictionary<string, string> RoleName = new Dictionary<string, string> { ["quest"] = "QUEST GIVER", ["guard"] = "GUARD", ["taxi"] = "TAXI DRIVER", ["landlord"] = "LANDLORD", ["profession"] = "JOB OFFICER", ["citizen"] = "CITIZEN" };
        static readonly Dictionary<string, string[]> RoleLines = new Dictionary<string, string[]>
        {
            ["quest"] = new[] { "Looking for work? I might have something.", "You look like someone who gets things done." },
            ["guard"] = new[] { "Keep it moving, inmate.", "Papers in order? Good. Stay out of trouble.", "I've got my eye on you." },
            ["taxi"] = new[] { "Where to? Meter's running.", "Hop in. Cash only." },
            ["landlord"] = new[] { "Need a roof? Rent is due on time, every time.", "Flats don't rent themselves." },
            ["profession"] = new[] { "Honest work pays. Not much, but it pays.", "Pick a trade. Idle hands end up in the hole." },
            ["citizen"] = new[] { "Nice day for it.", "Don't cause trouble round here.", "Heard the guards are jumpy today." },
        };

        void NpcInit()
        {
            npcData = Load<NpcFile>("npcs");
            if (npcData.Npcs.Count == 0) { npcData.Npcs = NpcPresets(); NpcSave(true); }
            Route("npc", CmdNpc);
            Route("npcadmin", (p, a) => { var n = NearestNpc(p.transform.position, 9999f, null); if (n != null) NA(p).Sel = n.Def.Id; Open(p, "npc_admin"); }, true);
            Route("talk", (p, a) => { var n = NearestNpc(p.transform.position, 6f, null); if (n == null) { Msg(p, "Walk up to someone and press E."); return; } talkWith[p.userID] = n.Def.Id; Open(p, "npc_talk"); });
            Route("taxi", CmdTaxi);
            Fill("npc_talk", FillTalk); Fill("npc_taxi", FillTaxi); Fill("npc_admin", FillNpcAdmin); Fill("npc_tracker", FillTracker);
            OnInput("npc_admin", (p, id, text) => { if (id == "h7gcdi") { NA(p).Search = text.ToLowerInvariant(); NA(p).Page = 0; Refresh(p, "npc_admin"); } });
        }
        void NpcSave(bool force) { if (npcData != null) Save("npcs", npcData); }
        void NpcStart()
        {
            int i = 0;
            foreach (var d in npcData.Npcs.Where(x => x.Enabled && x.Placed).ToList()) { var dd = d; timer.Once(0.1f * (i++ / 5), () => NpcSpawn(dd)); }   // 5 a frame-ish
            walkTimer = timer.Every(0.25f, WalkTick);
        }
        void NpcStop()
        {
            walkTimer?.Destroy();
            foreach (var n in npcLive.Values.ToList()) NpcKillBody(n);
            npcLive.Clear(); npcByNet.Clear();
        }
        void NpcLeft(BasePlayer p) { talkWith.Remove(p.userID); taxiRides.Remove(p.userID); taxiCalls.Remove(p.userID); hostile.Remove(p.userID); bountyTrack.Remove(p.userID); }

        static string NOpt(NpcDef d, string key, string def) { string v; return d.Opt.TryGetValue(key, out v) ? v : def; }
        static float NOpt(NpcDef d, string key, float def) { string v; float f; return d.Opt.TryGetValue(key, out v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : def; }
        NpcDef NpcById(string id) { return npcData.Npcs.FirstOrDefault(x => x.Id == id); }
        bool IsBcNpc(BaseEntity e) { return e != null && e.net != null && npcByNet.ContainsKey(e.net.ID.Value); }
        bool OnShift(NpcDef d)
        {
            var s = NOpt(d, "shift", ""); if (s == "" || TOD_Sky.Instance == null) return true;
            var q = s.Split('-'); int a, b; if (q.Length != 2 || !int.TryParse(q[0], out a) || !int.TryParse(q[1], out b)) return true;
            var h = TOD_Sky.Instance.Cycle.Hour; return a <= b ? h >= a && h < b : h >= a || h < b;
        }
        NpcRt NearestNpc(Vector3 pos, float r, string role)
        {
            NpcRt best = null; float bd = r * r;
            foreach (var n in npcLive.Values)
            {
                if (n.Body == null || n.Body.IsDead() || (role != null && n.Def.Role != role)) continue;
                var d = (n.Body.transform.position - pos).sqrMagnitude; if (d < bd) { bd = d; best = n; }
            }
            return best;
        }
        NpcRt NearestGuard(Vector3 pos, float r) { NpcRt best = null; float bd = r * r; foreach (var n in npcLive.Values) { if (n.Def.Role != "guard" || n.Body == null || n.Body.IsDead() || !OnShift(n.Def)) continue; var d = (n.Body.transform.position - pos).sqrMagnitude; if (d < bd) { bd = d; best = n; } } return best; }
        bool GuardsNear(Vector3 pos, float r) { return NearestGuard(pos, r) != null; }
        Vector3 NpcPos(string id) { NpcRt n; if (npcLive.TryGetValue(id, out n) && n.Body != null && !n.Body.IsDead()) return n.Body.transform.position; var d = NpcById(id); return d != null ? d.Pos : Vector3.zero; }

        // ---------- presets (positions empty: the admin places them with MOVE HOME HERE)
        List<NpcDef> NpcPresets()
        {
            Func<string, string, string, string, NpcDef> N = (id, name, role, opt) =>
            {
                var d = new NpcDef { Id = id, Name = name, Role = role, Hurtable = role == "guard" };
                RoleDefaults(d);
                foreach (var kv in (opt ?? "").Split(';').Where(x => x.Contains("="))) { var i = kv.IndexOf('='); d.Opt[kv.Substring(0, i)] = kv.Substring(i + 1); }
                return d;
            };
            var l = new List<NpcDef>
            {
                N("npc_old_moe", "Old Moe", "quest", "story=m1;board=false"),
                N("npc_sgt_okafor", "Sgt. Okafor", "quest", "story=m2;board=false;permits=true"),
                N("npc_rizzo", "\"Rat\" Rizzo", "citizen", "hidden=true;chatter=false;pathreq=notlawful"),
                N("npc_lefty", "Lefty", "quest", "board=false;pathreq=notlawful"),
                N("npc_warden_hale", "Warden Hale", "quest", "board=false;parole=true"),
                N("npc_cook_marla", "Cook Marla", "quest", "board=true"),
                N("bill", "Bill", "quest", "board=true"),
                N("guard-north-1", "Guard Miller", "guard", "radius=12"),
                N("guard-yard-2", "Guard Diaz", "guard", "radius=20"),
                N("taxi-townhall", "Sal", "taxi", "stop=townhall;stopname=Town hall;info=Mayor, permits, missions"),
                N("taxi-harbour", "Rosa", "taxi", "stop=harbour;stopname=Harbour;info=Docks and fish market"),
                N("taxi-market", "Nico", "taxi", "stop=market;stopname=Market;info=Shops and vending"),
                N("taxi-junk", "Gus", "taxi", "stop=junk;stopname=Junk yard;info=Scrap and recycler"),
                N("taxi-park", "Ines", "taxi", "stop=park;stopname=Park gate;info=Apartments, east side"),
                N("landlord-east", "Landlord Pike", "landlord", "block=C"),
                N("jobs-junk", "Foreman Rusty", "profession", "job="),
                N("cit-market-1", "Market vendor", "citizen", "chatter=true"),
                N("quest-police", "Officer Bell", "quest", "board=true"),
            };
            Action<string, string, string> L = (id, set, line) => { var d = l.First(x => x.Id == id); List<string> s; if (!d.Lines.TryGetValue(set, out s)) d.Lines[set] = s = new List<string>(); s.Add(line); };
            L("npc_old_moe", "default", "Lost my spare keys in the bins round the block. Seen them?");
            L("npc_old_moe", "flag:m1.returned", "There's my honest friend. The kettle's always on for you.");
            L("npc_old_moe", "flag:m1.stole", "You've got some nerve showing your face here.");
            L("npc_sgt_okafor", "default", "Fresh face. Good. I might need one.");
            L("npc_sgt_okafor", "flag:m2.arrested", "Deputy. Keep your nose clean and the work keeps coming.");
            L("npc_sgt_okafor", "flag:m2.bribed", "Funny. Rizzo slipped away right after you got there.");
            L("npc_sgt_okafor", "wanted", "You've got stars on you. Pay up or I take you in.");
            L("npc_rizzo", "default", "Easy, friend. I'm just a businessman.");
            L("npc_lefty", "default", "Heard about C-14. I could use hands like yours.");
            L("npc_lefty", "refuse", "Get lost, cop's pet.");
            L("npc_warden_hale", "default", "Serve your time well and the board listens.");
            L("npc_warden_hale", "grey", "Can't make up your mind, can you?");
            L("npc_cook_marla", "default", "Kitchen's short-handed again. Grab an apron.");
            L("bill", "default", "Well, look who walked out of the yard. This city has work for anyone who wants it.");
            L("quest-police", "default", "The north road's a mess. We need volunteers.");
            L("cit-market-1", "default", "Fresh corn! Fresh fish! Well, fresh-ish.");
            return l;
        }
        void RoleDefaults(NpcDef d)
        {
            Action<string, string> o = (k, v) => { if (!d.Opt.ContainsKey(k)) d.Opt[k] = v; };
            switch (d.Role)
            {
                case "guard": o("radius", "12"); o("permits", "true"); o("zone", ""); o("shift", ""); break;
                case "quest": o("board", "true"); o("story", ""); break;
                case "taxi": o("stop", d.Id.Replace("taxi-", "")); o("stopname", d.Name); break;
                case "landlord": o("block", "C"); break;
                case "profession": o("job", ""); break;
                case "citizen": o("chatter", "true"); break;
            }
        }

        // ---------- bodies
        ulong FakeId(string id)
        {
            uint h = 2166136261; foreach (var c in id) { h ^= c; h *= 16777619; }   // stable per NPC id
            ulong uid = 1000000UL + h % 8999999UL;
            while (npcLive.Values.Any(b => b.Body != null && b.Body.userID == uid) || BasePlayer.FindByID(uid) != null) uid = uid >= 9999999UL ? 1000000UL : uid + 1;
            return uid;
        }
        void NpcSpawn(NpcDef d)
        {
            if (unloading || d == null || !d.Enabled || !d.Placed) return;
            NpcRt n; if (!npcLive.TryGetValue(d.Id, out n)) npcLive[d.Id] = n = new NpcRt { Def = d };
            n.Def = d;
            if (n.Body != null && !n.Body.IsDestroyed && !n.Body.IsDead()) return;
            if (n.Body != null) NpcKillBody(n);
            BasePlayer body = null;
            try
            {
                body = GameManager.server.CreateEntity("assets/prefabs/player/player.prefab", d.Pos, Quaternion.Euler(0f, d.Yaw, 0f), true) as BasePlayer;
                if (body == null) return;
                var uid = FakeId(d.Id);
                body.userID = uid; body.UserIDString = uid.ToString(); body.displayName = d.Name; body.enableSaving = false;
                if (NOpt(d, "hidden", "") == "true") Subscribe(nameof(CanNetworkTo));
                body.Spawn();
                if (body.IsSleeping()) body.EndSleeping();
                BasePlayer.bots.Remove(body);
                body.InitializeHealth(100f, 100f);
                body.modelState.onground = true;
                n.Body = body; n.RespawnAt = 0; n.HasTarget = false; n.Idx = 0; n.Dir = 1;
                npcByNet[body.net.ID.Value] = n;
                NpcDress(n);
                SetYaw(body, d.Yaw);
                body.SendNetworkUpdateImmediate();
            }
            catch (Exception e) { PrintWarning("NPC " + d.Id + " could not spawn: " + e.Message); if (body != null && !body.IsDestroyed) body.Kill(); }
        }
        void NpcDress(NpcRt n)
        {
            var b = n.Body; if (b?.inventory == null) return;
            b.inventory.Strip();
            var kit = n.Def.Loadout.Count > 0 ? n.Def.Loadout : DefaultKit(n.Def.Role);
            Item held = null;
            foreach (var li in kit)
            {
                var it = ItemManager.CreateByName(li.Short, Math.Max(1, li.Amount), li.Skin); if (it == null) continue;
                var c = li.Slot == "belt" ? b.inventory.containerBelt : li.Slot == "main" ? b.inventory.containerMain : b.inventory.containerWear;
                if (!it.MoveToContainer(c)) { it.Remove(); continue; }
                if (li.Slot == "belt" && held == null) held = it;
            }
            if (held != null) b.UpdateActiveItem(held.uid);
            b.SendNetworkUpdate();
        }
        static List<LoadItem> DefaultKit(string role)
        {
            Func<string, string, LoadItem> I = (s, slot) => new LoadItem { Short = s, Slot = slot };
            switch (role)
            {
                case "guard": return new List<LoadItem> { I("coffeecan.helmet", "wear"), I("roadsign.jacket", "wear"), I("hoodie", "wear"), I("pants", "wear"), I("shoes.boots", "wear"), I("pistol.semiauto", "belt") };
                case "taxi": return new List<LoadItem> { I("hat.cap", "wear"), I("jacket", "wear"), I("pants", "wear"), I("shoes.boots", "wear") };
                case "landlord": case "quest": return new List<LoadItem> { I("hat.boonie", "wear"), I("shirt.collared", "wear"), I("pants", "wear"), I("shoes.boots", "wear") };
                default: return new List<LoadItem> { I("tshirt", "wear"), I("pants", "wear"), I("shoes.boots", "wear") };
            }
        }
        void NpcKillBody(NpcRt n)
        {
            var b = n.Body; n.Body = null; if (b == null) return;
            if (b.net != null) npcByNet.Remove(b.net.ID.Value);
            if (!b.IsDestroyed) { try { b.inventory?.Strip(); b.Kill(); } catch { } }
        }
        void NpcRespawn(NpcDef d) { NpcRt n; if (npcLive.TryGetValue(d.Id, out n)) NpcKillBody(n); NpcSpawn(d); }
        // clients draw a body's yaw from viewAngles; set eyes and transform too
        static void SetYaw(BasePlayer b, float yaw) { var q = Quaternion.Euler(0f, yaw, 0f); b.viewAngles = new Vector3(0f, yaw, 0f); if (b.eyes != null) b.eyes.rotation = q; b.ServerRotation = q; }
        static float YawOf(float dx, float dz) { return Mathf.Atan2(dx, dz) * Mathf.Rad2Deg; }
        void NpcFace(string id, Vector3 pos)
        {
            NpcRt n; if (string.IsNullOrEmpty(id) || !npcLive.TryGetValue(id, out n) || n.Body == null) return;
            var dir = pos - n.Body.transform.position; dir.y = 0; if (dir.sqrMagnitude < 0.01f) return;
            SetYaw(n.Body, YawOf(dir.x, dir.z)); n.TalkUntil = Time.realtimeSinceStartup + 6f; n.Body.SendNetworkUpdate();
        }

        // hidden NPCs (Rizzo) and per-player markers: only the right players get the entity
        object CanNetworkTo(BaseNetworkable e, BasePlayer target)
        {
            if (e == null || target == null || e.net == null) return null;
            Mk m; if (markByEnt.TryGetValue(e, out m)) return m.Viewer == target.userID ? null : (object)false;
            NpcRt n; if (npcByNet.TryGetValue(e.net.ID.Value, out n) && NOpt(n.Def, "hidden", "") == "true") return NpcVisible(n.Def, target) ? null : (object)false;
            return null;
        }
        bool NpcVisible(NpcDef d, BasePlayer p) { return NOpt(d, "hidden", "") != "true" || p.IsAdmin || QuestSeesNpc(p, d.Id); }

        // ---------- damage, death, corpses (called from the shared hooks)
        object NpcDamage(BaseCombatEntity ent, HitInfo info)
        {
            var b = ent as BasePlayer; NpcRt n;
            if (b == null || b.net == null || !npcByNet.TryGetValue(b.net.ID.Value, out n)) return null;
            if (!n.Def.Hurtable || info?.InitiatorPlayer == null || !Real(info.InitiatorPlayer)) return true;   // only players hurt hurtable NPCs
            return null;
        }
        void NpcDeath(BaseCombatEntity ent)
        {
            var b = ent as BasePlayer; NpcRt n;
            if (b == null || b.net == null || !npcByNet.TryGetValue(b.net.ID.Value, out n)) return;
            npcByNet.Remove(b.net.ID.Value);
            n.RespawnAt = Time.realtimeSinceStartup + Mathf.Max(10f, n.Def.RespawnSeconds);
        }
        void OnPlayerCorpseSpawned(BasePlayer b, PlayerCorpse corpse)
        {
            if (b == null || corpse == null || b.userID > 76561197960265728UL) return;
            var n = npcLive.Values.FirstOrDefault(x => x.Body == b); if (n == null) return;
            if (!n.Def.Lootable) { NextTick(() => { if (corpse != null && !corpse.IsDestroyed) corpse.Kill(); }); return; }
            if (corpse.net != null) npcCorpses.Add(corpse.net.ID.Value);
        }
        object CanDropActiveItem(BasePlayer b) { return b != null && b.net != null && npcByNet.ContainsKey(b.net.ID.Value) ? (object)false : null; }
        void NpcHurtBy(NpcRt n, BasePlayer att)
        {
            if (att == null) return;
            if (n.Body != null) { NpcFace(n.Def.Id, att.transform.position); NpcSay(n, "Help! Guards!", 25f); }
            foreach (var g in npcLive.Values) if (g.Def.Role == "guard" && g.Body != null && Dist(g.Body.transform.position, att.transform.position) < 40f) { GuardsHostile(att, 60f); break; }
        }
        void NpcSay(NpcRt n, string line, float r)
        {
            if (n.Body == null) return; var pos = n.Body.transform.position;
            foreach (var p in BasePlayer.activePlayerList) if (Real(p) && (p.transform.position - pos).sqrMagnitude < r * r && NpcVisible(n.Def, p)) p.ChatMessage("<color=#f5c518>" + n.Def.Name + "</color>: " + line);
        }

        // ---------- movement (0.25 s, moving NPCs only) and guard fire (0.5 s, only while someone is hostile)
        static readonly int GroundMask = LayerMask.GetMask("Terrain", "World", "Construction", "Default");
        int walkN;
        void WalkTick()
        {
            float now = Time.realtimeSinceStartup; walkN++;
            foreach (var n in npcLive.Values)
            {
                var b = n.Body; if (b == null || b.IsDead() || n.Def.Move == "stand" || now < n.TalkUntil || now < n.WaitUntil || (n.Def.Role == "guard" && HasTarget(n))) continue;
                try { WalkStep(n, b, now); } catch (Exception e) { PrintWarning("NPC walk " + n.Def.Id + ": " + e.Message); n.WaitUntil = now + 10f; }
            }
            if (walkN % 2 == 0 && hostile.Count > 0) GuardsFire(now);
        }
        void WalkStep(NpcRt n, BasePlayer b, float now)
        {
            var d = n.Def;
            if (d.Move == "patrol")
            {
                if (d.Path.Count < 2) return;
                if (n.Idx < 0 || n.Idx >= d.Path.Count) n.Idx = 0;
                n.Target = d.Path[n.Idx].Pos;
            }
            else if (!n.HasTarget)
            {
                var r = Mathf.Max(3f, d.WanderRadius); var c = UnityEngine.Random.insideUnitCircle * r;
                var t = d.Pos + new Vector3(c.x, 0, c.y); RaycastHit hit;
                if (!Physics.Raycast(t + Vector3.up * 10f, Vector3.down, out hit, 25f, GroundMask, QueryTriggerInteraction.Ignore)) { n.WaitUntil = now + 2f; return; }
                n.Target = hit.point; n.HasTarget = true;
            }
            var cur = b.transform.position; var to = n.Target - cur; var flat = new Vector3(to.x, 0, to.z);
            float step = 1.6f * Mathf.Clamp(n.StepAt > 0 ? now - n.StepAt : 0.25f, 0.05f, 0.5f); n.StepAt = now;
            Vector3 next; float fm = flat.magnitude;
            if (fm <= step)
            {
                next = n.Target;
                if (d.Move == "patrol")
                {
                    n.WaitUntil = now + Mathf.Max(0f, d.Path[n.Idx].Wait);
                    if (d.PathLoop) n.Idx = (n.Idx + 1) % d.Path.Count; else { if (n.Idx + n.Dir < 0 || n.Idx + n.Dir >= d.Path.Count) n.Dir = -n.Dir; n.Idx += n.Dir; }
                }
                else { n.HasTarget = false; n.WaitUntil = now + UnityEngine.Random.Range(2f, 8f); }
            }
            else next = cur + flat * (step / fm);
            RaycastHit g; if (Physics.Raycast(next + Vector3.up * 0.6f, Vector3.down, out g, 2.6f, GroundMask, QueryTriggerInteraction.Ignore)) next.y = g.point.y;
            if (flat.sqrMagnitude > 0.0001f) SetYaw(b, YawOf(flat.x, flat.z));
            b.ServerPosition = next; b.SendNetworkUpdate_Position();
        }
        void GuardsHostile(BasePlayer p, float secs) { if (p != null && Real(p)) hostile[p.userID] = Time.realtimeSinceStartup + secs; }
        bool HasTarget(NpcRt n) { return n.LastShot > Time.realtimeSinceStartup - 3f; }
        void GuardsFire(float now)
        {
            foreach (var kv in hostile.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key);
                if (kv.Value < now || p == null || !p.IsConnected || p.IsDead() || IsJailed(kv.Key)) { hostile.Remove(kv.Key); continue; }
                var eye = p.eyes.position;
                foreach (var n in npcLive.Values)
                {
                    var b = n.Body; if (n.Def.Role != "guard" || b == null || b.IsDead() || !OnShift(n.Def)) continue;
                    var from = b.eyes.position; var dist = Vector3.Distance(from, eye); if (dist > 45f || now - n.LastShot < 1f) continue;
                    if (Physics.Linecast(from, eye, GroundMask, QueryTriggerInteraction.Ignore)) continue;
                    NpcFace(n.Def.Id, p.transform.position); n.LastShot = now;
                    var gun = b.GetHeldEntity(); if (gun != null) gun.SignalBroadcast(BaseEntity.Signal.Attack, string.Empty);
                    if (UnityEngine.Random.value < Mathf.Lerp(0.6f, 0.2f, dist / 45f)) p.Hurt(UnityEngine.Random.Range(8f, 16f), Rust.DamageType.Bullet, b, true);
                }
            }
        }

        // ---------- the 1 s tick: respawns, talk distance, path recording, taxi countdowns and calls, chatter
        void NpcTick1()
        {
            float now = Time.realtimeSinceStartup;
            foreach (var n in npcLive.Values.ToList())
            {
                if (!n.Def.Enabled || !n.Def.Placed) { if (n.Body != null) NpcKillBody(n); continue; }
                if (n.Body == null || n.Body.IsDestroyed || n.Body.IsDead())
                {
                    if (n.RespawnAt == 0) n.RespawnAt = now + 5f;
                    if (now >= n.RespawnAt) NpcSpawn(n.Def);
                    continue;
                }
                if (n.Body.IsSleeping()) n.Body.EndSleeping();
                if (n.Def.Move == "stand" && now > n.TalkUntil && (n.Body.transform.position - n.Def.Pos).sqrMagnitude > 1f && !HasTarget(n)) { n.Body.MovePosition(n.Def.Pos); SetYaw(n.Body, n.Def.Yaw); n.Body.SendNetworkUpdateImmediate(); }
            }
            foreach (var kv in talkWith.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); NpcRt n;
                if (p == null || !npcLive.TryGetValue(kv.Value, out n) || n.Body == null || Dist(p.transform.position, n.Body.transform.position) > 6f) { talkWith.Remove(kv.Key); if (p != null && Top(p) == "npc_talk") CloseTop(p); }
                else n.TalkUntil = now + 2f;
            }
            PathRecTick(); TaxiTick(now);
            if (tick % 5 == 0) Chatter(now);
        }
        void Chatter(float now)
        {
            foreach (var n in npcLive.Values)
            {
                if (n.Def.Role != "citizen" || NOpt(n.Def, "chatter", "") != "true" || n.Body == null) continue;
                var pos = n.Body.transform.position;
                foreach (var p in BasePlayer.activePlayerList)
                {
                    if (!Real(p) || (p.transform.position - pos).sqrMagnitude > 16f) continue;
                    float last; if (chatterAt.TryGetValue(p.userID, out last) && now - last < 180f) continue;
                    chatterAt[p.userID] = now; p.ChatMessage("<color=#f5c518>" + n.Def.Name + "</color>: " + PickLine(p, n.Def));
                }
            }
        }

        // ---------- dialog
        bool NpcUse(BasePlayer p)
        {
            var e = LookAt(p, 3.5f) as BasePlayer; NpcRt n;
            if (e == null || e.net == null || !npcByNet.TryGetValue(e.net.ID.Value, out n) || !NpcVisible(n.Def, p)) return false;
            float now = Time.realtimeSinceStartup, last;
            if (talkCd.TryGetValue(p.userID, out last) && now - last < 1f) return true;
            talkCd[p.userID] = now;
            n.Def.Talks++; NpcFace(n.Def.Id, p.transform.position);
            Interface.CallHook("OnBcNpcTalk", p, n.Def.Id, n.Def.Role);
            if (QuestsTalk(p, n.Def)) return true;   // a turn-in, a story step or an offer opened its own menu
            talkWith[p.userID] = n.Def.Id;
            if (n.Def.Role == "taxi") { TaxiOpen(p, n.Def.Id); return true; }
            Open(p, "npc_talk"); return true;
        }
        string PickLine(BasePlayer p, NpcDef n)
        {
            var key = p.userID + "|" + n.Id; KeyValuePair<string, float> memo;
            if (lineMemo.TryGetValue(key, out memo) && memo.Value > Time.realtimeSinceStartup) return memo.Key;
            var d = D(p); List<string> l = null;
            if (NOpt(n, "pathreq", "") != "" && !PathOk(p.userID, NOpt(n, "pathreq", "")) && n.Lines.TryGetValue("refuse", out l) && l.Count > 0) { }
            else
            {
                l = null;
                foreach (var f in d.Flags) { List<string> fl; if (n.Lines.TryGetValue("flag:" + f, out fl) && fl.Count > 0) { l = fl; break; } }
                if (l == null && d.Stars > 0) n.Lines.TryGetValue("wanted", out l);
                if (l == null || l.Count == 0) n.Lines.TryGetValue(PathLabel(p.userID), out l);
                if (l == null || l.Count == 0) n.Lines.TryGetValue("default", out l);
            }
            string line;
            if (l != null && l.Count > 0) line = l[UnityEngine.Random.Range(0, l.Count)];
            else { string[] r; line = RoleLines.TryGetValue(n.Role, out r) ? r[UnityEngine.Random.Range(0, r.Length)] : "..."; }
            line = line.Replace("{player}", p.displayName);
            lineMemo[key] = new KeyValuePair<string, float>(line, Time.realtimeSinceStartup + 180f);
            return line;
        }
        void FillTalk(BasePlayer p, View v)
        {
            string id; talkWith.TryGetValue(p.userID, out id); var n = id != null ? NpcById(id) : null;
            if (n == null) { v.Text("kfgwm6", "NOBODY").Text("de6nh8", "Walk up to someone and press E."); return; }
            var d = D(p); var refused = NOpt(n, "pathreq", "") != "" && !PathOk(p.userID, NOpt(n, "pathreq", ""));
            v.Text("kfgwm6", Up(n.Name)).Text("eqpcg4", RoleName.ContainsKey(n.Role) ? RoleName[n.Role] : Up(n.Role));
            var z = TopZoneAt(NpcPos(n.Id)); v.Text("0yw82w", n.Name + (z != null ? "  -  " + ZoneName(z) : ""));
            v.Text("de6nh8", PickLine(p, n));
            var ch = new List<KeyValuePair<string, string>>();
            if (!refused)
            {
                if (n.Role == "quest")
                {
                    var q = QuestOfferFor(p, n.Id);
                    if (q != null) ch.Add(new KeyValuePair<string, string>("ABOUT THAT FAVOUR YOU MENTIONED", "bcp.c quest offer " + q));
                    if (NOpt(n, "board", "") == "true") ch.Add(new KeyValuePair<string, string>("ANY WORK FOR ME?", "bcp.c missions giver " + n.Id));
                    if (NOpt(n, "parole", "") == "true") ch.Add(new KeyValuePair<string, string>("ABOUT MY PAROLE", "bcp.c parole"));
                }
                if (n.Role == "guard" || NOpt(n, "permits", "") == "true")
                {
                    ch.Add(new KeyValuePair<string, string>("CHECK MY PAPERS, OFFICER", "bcp.c npc papers " + n.Id));
                    if (FinesDue(d) > 0) ch.Add(new KeyValuePair<string, string>("I WANT TO PAY MY FINES (" + Money(FinesDue(d)) + ")", "bcp.c fines pay"));
                }
                if (n.Role == "taxi") ch.Add(new KeyValuePair<string, string>("I NEED A RIDE ACROSS TOWN", "bcp.c taxi from " + n.Id));
                if (n.Role == "landlord") ch.Add(new KeyValuePair<string, string>("LOOKING FOR A PLACE TO STAY", "bcp.c npc landlord " + n.Id));
                if (n.Role == "profession") { ch.Add(new KeyValuePair<string, string>("WHAT JOBS ARE GOING?", "bcp.ui open prof_jobs")); ch.Add(new KeyValuePair<string, string>("SHOW ME MY SKILLS", "bcp.c skills")); }
            }
            var slots = new[] { "phkpmz", "x99fha", "futk26", "2dsg3f", "872erl" };
            for (int i = 0; i < slots.Length; i++)
            {
                if (i >= ch.Count) { v.Hidden(slots[i]); continue; }
                v.Text(slots[i], "                          " + ch[i].Key).Command(slots[i], ch[i].Value);
            }
            v.Text("0g8i5k", refused ? "They won't talk to you. Your reputation precedes you." : "Click a reply. Walking away ends the talk.");
        }

        // ---------- taxi
        class TaxiRide { public string To; public int Fare, Left = 3; public Vector3 From; }
        class TaxiCall { public float At; public Vector3 Pos; public int Fee; }
        readonly Dictionary<ulong, TaxiRide> taxiRides = new Dictionary<ulong, TaxiRide>();
        readonly Dictionary<ulong, TaxiCall> taxiCalls = new Dictionary<ulong, TaxiCall>();
        readonly Dictionary<ulong, string> taxiHere = new Dictionary<ulong, string>();      // driver id the player stands at ("" = a called taxi)
        readonly Dictionary<ulong, float> taxiCalledUntil = new Dictionary<ulong, float>(), taxiCd = new Dictionary<ulong, float>();
        IEnumerable<NpcRt> TaxiStops() { return npcLive.Values.Where(n => n.Def.Role == "taxi" && n.Def.Enabled && n.Def.Placed && NOpt(n.Def, "stop", "") != ""); }
        void TaxiOpen(BasePlayer p, string driver) { taxiHere[p.userID] = driver ?? ""; Open(p, "npc_taxi"); }
        int TaxiFare(BasePlayer p, Vector3 from, NpcDef to, string fromStop)
        {
            int f;
            if (fromStop != null && (npcData.TaxiFares.TryGetValue(fromStop + ">" + NOpt(to, "stop", ""), out f) || npcData.TaxiFares.TryGetValue(NOpt(to, "stop", "") + ">" + fromStop, out f))) { }
            else
            {
                var dist = Vector3.Distance(from, to.Pos);
                f = cfg.TaxiBaseFare + Mathf.CeilToInt(dist / 25f);
                f = Math.Min(cfg.TaxiMaxFare, (f + 4) / 5 * 5);
            }
            var off = Effect(p.userID, "vehicle.fuel"); if (off > 0) f = (int)Math.Round(f * (1 - Math.Min(90, off) / 100.0));
            return Math.Max(0, f);
        }
        string TaxiBlock(BasePlayer p, Vector3 dest)
        {
            var d = D(p);
            if (IsJailed(p.userID)) return "Jailed";
            if (d.Stars >= cfg.TaxiBlockStars) return "Wanted: no rides";
            if (InCombat(p)) return "You're in a fight";
            if (!RuleBool(p, "teleports")) return "No taxis from here";
            if (RuleAt(dest, "teleports") == "false") return "Teleports off there";
            return null;
        }
        bool AtTaxi(BasePlayer p, out string here)
        {
            float until; here = null;
            if (taxiCalledUntil.TryGetValue(p.userID, out until) && until > Time.realtimeSinceStartup) { here = ""; return true; }
            var n = NearestNpc(p.transform.position, 4f, "taxi"); if (n != null) { here = n.Def.Id; return true; }
            return false;
        }
        void CmdTaxi(BasePlayer p, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "from": TaxiOpen(p, Arg(a, 1)); return;
                case "go":
                {
                    var to = TaxiStops().FirstOrDefault(n => NOpt(n.Def, "stop", "") == Arg(a, 1))?.Def;
                    if (to == null) { Msg(p, "That stop is closed."); return; }
                    string here; if (!AtTaxi(p, out here)) { Msg(p, "Walk to a taxi stand or call a taxi."); return; }
                    if (here == to.Id) { Msg(p, "You're already here."); return; }
                    var block = TaxiBlock(p, to.Pos); if (block != null) { Msg(p, "No ride: " + block + "."); return; }
                    float cd; if (taxiCd.TryGetValue(p.userID, out cd) && Time.realtimeSinceStartup - cd < 60f) { Msg(p, "Next taxi in " + (int)(60 - (Time.realtimeSinceStartup - cd)) + " s."); return; }
                    var fare = TaxiFare(p, p.transform.position, to, here != "" ? NOpt(NpcById(here), "stop", "") : null);
                    if (!TakeCash(p, fare, "taxi")) { Msg(p, "The fare is " + Money(fare) + ". You have " + Money(D(p).Cash) + "."); return; }
                    taxiCd[p.userID] = Time.realtimeSinceStartup;
                    taxiRides[p.userID] = new TaxiRide { To = to.Id, Fare = fare, From = p.transform.position };
                    CloseTop(p); GameTip(p, "Taxi leaving in 3... stay close", 3f); return;
                }
                case "call":
                {
                    string here; if (AtTaxi(p, out here)) { TaxiOpen(p, here); return; }
                    if (TaxiStops().Count() == 0) { Msg(p, "No taxis run yet."); return; }
                    var block = TaxiBlock(p, p.transform.position); if (block != null) { Msg(p, "No taxi: " + block + "."); return; }
                    if (!TakeCash(p, cfg.TaxiCallFee, "taxi call")) { Msg(p, "A call costs " + Money(cfg.TaxiCallFee) + "."); return; }
                    taxiCalls[p.userID] = new TaxiCall { At = Time.realtimeSinceStartup + cfg.TaxiCallSeconds, Pos = p.transform.position, Fee = cfg.TaxiCallFee };
                    CloseTop(p); Msg(p, "Taxi on the way: " + cfg.TaxiCallSeconds + " s. Stay here."); return;
                }
                default:
                {
                    string here; AtTaxi(p, out here); TaxiOpen(p, here); return;
                }
            }
        }
        void GameTip(BasePlayer p, string text, float secs)
        {
            p.SendConsoleCommand("gametip.showgametip", text);
            timer.Once(secs, () => { if (p != null && p.IsConnected) p.SendConsoleCommand("gametip.hidegametip"); });
        }
        void TaxiTick(float now)
        {
            foreach (var kv in taxiRides.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var r = kv.Value;
                if (p == null || !p.IsConnected) { taxiRides.Remove(kv.Key); continue; }
                if (Dist(p.transform.position, r.From) > 4f || p.IsDead()) { taxiRides.Remove(kv.Key); GiveCash(p, r.Fare, "taxi refund"); p.SendConsoleCommand("gametip.hidegametip"); Msg(p, "You walked off. Ride cancelled, fare refunded."); continue; }
                if (--r.Left > 0) { p.SendConsoleCommand("gametip.showgametip", "Taxi leaving in " + r.Left + "..."); continue; }
                taxiRides.Remove(kv.Key); taxiCalledUntil.Remove(kv.Key); p.SendConsoleCommand("gametip.hidegametip");
                var to = NpcById(r.To); if (to == null) continue;
                var pos = NpcPos(to.Id); var fwd = Quaternion.Euler(0, to.Yaw, 0) * Vector3.forward;
                Teleport(p, pos + fwd * 2.5f + Vector3.up * 0.2f);
                Interface.CallHook("OnBcTaxiRide", p, taxiHere.ContainsKey(kv.Key) ? taxiHere[kv.Key] : "", to.Id, r.Fare);
                Msg(p, "Here you are: " + NOpt(to, "stopname", to.Name) + ". " + Money(r.Fare) + ".");
            }
            foreach (var kv in taxiCalls.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var c = kv.Value;
                if (p == null || !p.IsConnected) { taxiCalls.Remove(kv.Key); continue; }
                if (Dist(p.transform.position, c.Pos) > 10f || InCombat(p) || p.IsDead()) { taxiCalls.Remove(kv.Key); GiveCash(p, c.Fee / 2, "taxi call refund"); Msg(p, "You left. The taxi turned back (half the fee refunded)."); continue; }
                if (now < c.At) continue;
                taxiCalls.Remove(kv.Key); taxiCalledUntil[kv.Key] = now + 60f;
                Msg(p, "Your taxi is here. Pick a stop within 60 s."); TaxiOpen(p, "");
            }
        }
        void FillTaxi(BasePlayer p, View v)
        {
            string here; taxiHere.TryGetValue(p.userID, out here); var hereDef = string.IsNullOrEmpty(here) ? null : NpcById(here);
            string at; var atTaxi = AtTaxi(p, out at);
            var from = hereDef != null ? hereDef.Pos : p.transform.position;
            var zn = ZoneName(TopZoneOf(p) ?? ""); var hereName = hereDef != null ? NOpt(hereDef, "stopname", hereDef.Name) : atTaxi ? "Your spot" : zn != "" ? zn : "Somewhere";
            v.Text("8dv10c", (hereDef != null ? "Driver: " + hereDef.Name + "     " : "") + "You are at: " + hereName);
            v.Text("al90bh", atTaxi ? "METER ON" : "NO TAXI HERE").TextColor("al90bh", atTaxi ? CGreen : CYellow);
            v.HideAll(new[] { "sysn83", "gx2s8o", "ipka38", "3563fa", "mu1oru", "t0dom3", "6w38w4" });
            v.Text("vo2er2", "Fare = " + Money(cfg.TaxiBaseFare) + " + $1 per 25 m, max " + Money(cfg.TaxiMaxFare) + (Effect(p.userID, "vehicle.fuel") > 0 ? "  -  Wheelman discount " + Effect(p.userID, "vehicle.fuel") + "%" : ""));
            v.Text("iyad1t", hereName).Text("w2oj26", hereDef != null ? NOpt(hereDef, "info", "") : atTaxi ? "A called taxi waits for you" : "Walk to a taxi stand or call a taxi");
            v.Text("dmtgr5", Money(D(p).Cash));
            v.Text("g7y76s", "            " + (atTaxi ? "YOU HAVE A TAXI" : "CALL A TAXI TO ME  (" + Money(cfg.TaxiCallFee) + ")")).Command("g7y76s", "bcp.c taxi call");
            var stops = TaxiStops().Where(n => n.Def.Id != here).OrderBy(n => Vector3.Distance(from, n.Def.Pos)).Take(5).ToList();
            var rows = new[] { new[] { "isjs49", "28aluz", "29gfnn", "f4ky4d", "qoaxno", "ox0ua9" }, new[] { "t96aml", "0ylxee", "s0oy0c", "ozzjmh", "xoho93", "skz7eh" },
                               new[] { "8juytr", "ca3ybw", "zj7z2w", "82wvr1", "kpvrjm", "qg0n0b" }, new[] { "p8kh03", "txtomv", "jng4w6", "a6il5y", "h27kyd", "cli3kv" },
                               new[] { "76he8x", "omo70g", "apt9o5", "9z3on8", "z1437l", "" } };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i];
                if (i >= stops.Count) { v.Hidden(r[0]); continue; }
                var s = stops[i].Def; var dist = Vector3.Distance(from, s.Pos); var block = TaxiBlock(p, s.Pos);
                var fare = TaxiFare(p, from, s, hereDef != null ? NOpt(hereDef, "stop", "") : null);
                v.Text(r[1], NOpt(s, "stopname", s.Name)).Text(r[3], dist >= 1000 ? (dist / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km" : (int)dist + " m").Text(r[4], Money(fare));
                v.Text(r[2], block != null ? "Closed: " + block : NOpt(s, "info", "Driver: " + s.Name)).TextColor(r[2], block != null ? CRed : CGrey);
                var cmd = "bcp.c taxi go " + NOpt(s, "stop", "");
                if (r[5] != "") { if (block != null) v.Hidden(r[5]); else v.Command(r[5], cmd); }
                else { v.Hidden("9i1irq", block == null); if (block == null) v.Button(r[0], "", cmd); }
            }
            if (stops.Count == 0) v.Text("q9p5qn", "NO TAXI STOPS PLACED YET");
        }

        // ---------- the npc command: player parts (papers, permits, guard choices, landlord) and the admin manager
        class NpcAdm { public string Sel = "", Filter = "all", Search = "", Arm = ""; public int Page; public long ArmAt; }
        readonly Dictionary<ulong, NpcAdm> npcAdm = new Dictionary<ulong, NpcAdm>();
        readonly Dictionary<ulong, string> pathRec = new Dictionary<ulong, string>();
        NpcAdm NA(BasePlayer p) { NpcAdm v; if (!npcAdm.TryGetValue(p.userID, out v)) npcAdm[p.userID] = v = new NpcAdm(); return v; }
        void CmdNpc(BasePlayer p, string[] a)
        {
            var sub = Arg(a, 0);
            switch (sub)
            {
                case "guard": case "permit": LawNpcCmd(p, a); return;
                case "taxi": CmdTaxi(p, a.Skip(1).ToArray()); return;
                case "papers":
                {
                    var n = NpcById(Arg(a, 1)); stops[p.userID] = new Stop { View = true, Guard = n != null ? n.Name : "Permit office", GuardId = n != null ? n.Id : "", Place = "Papers" };
                    Open(p, "npc_permits"); return;
                }
                case "landlord":
                {
                    var n = NpcById(Arg(a, 1)); var b = n != null ? NOpt(n, "block", "") : "";
                    AV(p).Filter = b != "" ? "block:" + b : "free"; AV(p).Page = 0; Open(p, "aps_browse"); return;
                }
            }
            if (!IsAdmin(p)) { Msg(p, "Admins only."); return; }
            var av = NA(p); NpcDef d;
            Func<int, NpcDef> Sel = i => { var x = NpcById(Arg(a, i)); if (x != null) av.Sel = x.Id; return x; };
            switch (sub)
            {
                case "admin":
                    switch (Arg(a, 1))
                    {
                        case "search": av.Search = Rest(a, 2).ToLowerInvariant(); av.Page = 0; break;
                        case "filter": av.Filter = Arg(a, 2, "all"); av.Page = 0; break;
                        case "next": av.Page++; break;
                        case "select": Sel(2); break;
                    }
                    break;
                case "select": d = Sel(1); if (d != null) DrawRing(p, NpcPos(d.Id)); break;
                case "add":
                {
                    var role = Roles.Contains(Arg(a, 1)) ? Arg(a, 1) : "citizen"; int k = 1;
                    while (NpcById(role + "-" + k) != null) k++;
                    d = new NpcDef { Id = role + "-" + k, Name = RoleName[role].Substring(0, 1) + RoleName[role].Substring(1).ToLowerInvariant() + " " + k, Role = role, Hurtable = role == "guard" };
                    RoleDefaults(d); SetHome(d, p); npcData.Npcs.Add(d); av.Sel = d.Id; NpcSpawn(d); NpcSave(true);
                    Log("npc", p.displayName + " added NPC " + d.Id); Msg(p, "NPC " + d.Id + " spawned here. Pick its role and name on the right.");
                    break;
                }
                case "here": d = Sel(1) ?? NpcById(av.Sel); if (d == null) break; SetHome(d, p); NpcRespawn(d); NpcSave(true); Msg(p, d.Name + " lives here now."); break;
                case "tp": d = Sel(1); if (d != null && d.Placed) { var pos = NpcPos(d.Id); Teleport(p, pos + Quaternion.Euler(0, d.Yaw, 0) * Vector3.forward * 2f); } return;
                case "remove":
                    d = Sel(1); if (d == null) break;
                    if (av.Arm != d.Id || Now() - av.ArmAt > 5) { av.Arm = d.Id; av.ArmAt = Now(); Msg(p, "Click REMOVE again within 5 s to delete " + d.Name + "."); break; }
                    av.Arm = ""; NpcRt rt; if (npcLive.TryGetValue(d.Id, out rt)) { NpcKillBody(rt); npcLive.Remove(d.Id); }
                    npcData.Npcs.Remove(d); NpcSave(true); av.Sel = ""; Log("npc", p.displayName + " removed NPC " + d.Id); Msg(p, d.Name + " removed.");
                    break;
                case "rename":
                {
                    d = Sel(1); var name = Rest(a, 2);
                    if (d == null || name.Length < 1 || name.Length > 32) { Msg(p, "Names are 1-32 characters."); break; }
                    d.Name = name; NpcRt rr; if (npcLive.TryGetValue(d.Id, out rr) && rr.Body != null) { rr.Body.displayName = name; rr.Body.SendNetworkUpdate(); }
                    break;
                }
                case "role": d = Sel(1); if (d == null || !Roles.Contains(Arg(a, 2))) break; d.Role = Arg(a, 2); RoleDefaults(d); if (d.Role == "guard") d.Hurtable = true; NpcRespawn(d); break;
                case "move":
                    d = Sel(1); if (d == null) break;
                    if (Arg(a, 2) == "patrol" && d.Path.Count < 2) { Msg(p, "Record a path first (RECORD PATH, then walk)."); break; }
                    d.Move = new[] { "stand", "patrol", "wander" }.Contains(Arg(a, 2)) ? Arg(a, 2) : "stand"; NpcRespawn(d); break;
                case "set":
                    d = Sel(1); if (d == null) break;
                    if (Arg(a, 2) == "hurt") d.Hurtable = !d.Hurtable; else if (Arg(a, 2) == "loot") d.Lootable = !d.Lootable; else if (Arg(a, 2) == "enabled") { d.Enabled = !d.Enabled; NpcRespawn(d); }
                    break;
                case "opt":
                    d = Sel(1); if (d == null || Arg(a, 2) == "") { Msg(p, "/npc opt <id> <key> <value>   keys: radius permits zone shift board story stop stopname info block job chatter pathreq hidden parole"); return; }
                    if (Rest(a, 3) == "") d.Opt.Remove(Arg(a, 2)); else d.Opt[Arg(a, 2)] = Rest(a, 3);
                    Msg(p, d.Id + ": " + string.Join("  ", d.Opt.Select(kv => kv.Key + "=" + kv.Value).ToArray())); break;
                case "line":
                {
                    d = Sel(1); var set = Arg(a, 2); if (d == null || set == "") { Msg(p, "/npc line <id> <default|lawful|crooked|grey|wanted|refuse|flag:x> <text|clear>"); return; }
                    if (Rest(a, 3) == "clear") d.Lines.Remove(set);
                    else { List<string> l; if (!d.Lines.TryGetValue(set, out l)) d.Lines[set] = l = new List<string>(); l.Add(Rest(a, 3)); }
                    Msg(p, d.Name + " has " + (d.Lines.ContainsKey(set) ? d.Lines[set].Count : 0) + " " + set + " lines."); return;
                }
                case "path":
                {
                    d = Sel(2) ?? NpcById(av.Sel); if (d == null && Arg(a, 1) != "wait") break;
                    switch (Arg(a, 1))
                    {
                        case "record":
                            string cur;
                            if (pathRec.TryGetValue(p.userID, out cur) && cur == d.Id)
                            {
                                pathRec.Remove(p.userID);
                                if (d.Path.Count >= 2) { d.Move = "patrol"; NpcRespawn(d); }
                                DrawPath(p, d); Msg(p, "Path saved: " + d.Path.Count + " points. " + (d.Path.Count >= 2 ? d.Name + " patrols it now." : "Too short to patrol."));
                            }
                            else { pathRec[p.userID] = d.Id; d.Path.Clear(); d.Path.Add(Pt(p)); Msg(p, "Recording: walk the route (a point every 3 m, max 64). Click RECORD PATH again to stop. /npc path wait <s> sets a wait."); }
                            break;
                        case "wait": { string id; if (!pathRec.TryGetValue(p.userID, out id) || (d = NpcById(id)) == null || d.Path.Count == 0) { Msg(p, "Start recording first."); return; } d.Path[d.Path.Count - 1].Wait = ArgInt(a, 2, 3); Msg(p, "Wait " + d.Path[d.Path.Count - 1].Wait + " s at point " + d.Path.Count + "."); return; }
                        case "clear": d.Path.Clear(); d.Move = "stand"; NpcRespawn(d); Msg(p, "Path cleared."); break;
                        case "loop": d.PathLoop = !d.PathLoop; Msg(p, d.PathLoop ? "Path loops." : "Path goes back and forth."); break;
                    }
                    break;
                }
                case "loadout":
                    d = Sel(2); if (d == null) break;
                    d.Loadout = new List<LoadItem>();
                    foreach (var it in p.inventory.containerWear.itemList) d.Loadout.Add(new LoadItem { Short = it.info.shortname, Skin = it.skin, Slot = "wear" });
                    foreach (var it in p.inventory.containerBelt.itemList) d.Loadout.Add(new LoadItem { Short = it.info.shortname, Skin = it.skin, Amount = it.amount, Slot = "belt" });
                    NpcRt lr; if (npcLive.TryGetValue(d.Id, out lr)) NpcDress(lr);
                    Msg(p, d.Name + " wears your kit now (" + d.Loadout.Count + " items)."); break;
                case "save": NpcSave(true); Log("npc", p.displayName + " saved NPCs"); Msg(p, "NPCs saved."); break;
                case "respawn": foreach (var x in npcData.Npcs) NpcRespawn(x); Msg(p, "All NPCs respawned."); break;
                case "show": if (!adminMarkers.Remove(p.userID)) { adminMarkers.Add(p.userID); AdminMarkersTick(); Msg(p, "Showing NPC homes, paths, jail spots and taxi stops (needs the admin flag). /npc show again hides them."); } else Msg(p, "Markers off."); return;
                case "jail":
                    switch (Arg(a, 1))
                    {
                        case "add": npcData.JailSpots.Add(new[] { p.transform.position.x, p.transform.position.y + 0.2f, p.transform.position.z }); NpcSave(true); Msg(p, "Jail spot " + npcData.JailSpots.Count + " added."); return;
                        case "release": npcData.JailRelease = new[] { p.transform.position.x, p.transform.position.y + 0.2f, p.transform.position.z }; NpcSave(true); Msg(p, "Released prisoners come out here."); return;
                        case "clear": npcData.JailSpots.Clear(); NpcSave(true); Msg(p, "Jail spots cleared."); return;
                        default: Msg(p, npcData.JailSpots.Count + " jail spots" + (npcData.JailRelease != null ? ", release point set" : ", no release point") + ". /npc jail add | release | clear"); return;
                    }
                case "list": Msg(p, string.Join(", ", npcData.Npcs.Select(x => x.Id + (x.Placed ? "" : " (not placed)")).ToArray())); return;
                default: Msg(p, "/npcadmin opens the NPC manager. /npc add <role>, here, tp, opt, line, path, jail, show, list, save."); return;
            }
            Open(p, "npc_admin"); Refresh(p, "npc_admin");
        }
        void SetHome(NpcDef d, BasePlayer p) { var pos = p.transform.position; d.X = pos.x; d.Y = pos.y; d.Z = pos.z; d.Yaw = p.eyes.rotation.eulerAngles.y; }
        static NpcPt Pt(BasePlayer p) { var v = p.transform.position; return new NpcPt { X = v.x, Y = v.y, Z = v.z }; }
        void PathRecTick()
        {
            foreach (var kv in pathRec.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var d = NpcById(kv.Value);
                if (p == null || d == null) { pathRec.Remove(kv.Key); continue; }
                if (d.Path.Count >= 64) { pathRec.Remove(kv.Key); Msg(p, "Path full (64 points): recording stopped."); continue; }
                if (d.Path.Count == 0 || Dist(d.Path[d.Path.Count - 1].Pos, p.transform.position) >= 3f) d.Path.Add(Pt(p));
            }
        }
        // ddraw shows only for clients with the admin flag
        void DrawRing(BasePlayer p, Vector3 pos) { if (p.IsAdmin) p.SendConsoleCommand("ddraw.sphere", 10f, Color.yellow, pos + Vector3.up, 1.2f); }
        void DrawPath(BasePlayer p, NpcDef d)
        {
            if (!p.IsAdmin) return;
            for (int i = 0; i < d.Path.Count; i++)
            {
                p.SendConsoleCommand("ddraw.text", 10f, Color.white, d.Path[i].Pos + Vector3.up, "<size=16>" + (i + 1) + "</size>");
                if (i > 0) p.SendConsoleCommand("ddraw.line", 10f, Color.yellow, d.Path[i - 1].Pos + Vector3.up * 0.3f, d.Path[i].Pos + Vector3.up * 0.3f);
            }
        }
        readonly HashSet<ulong> adminMarkers = new HashSet<ulong>();
        void AdminMarkersTick()
        {
            foreach (var id in adminMarkers.ToList())
            {
                var p = BasePlayer.FindByID(id); if (p == null || !p.IsConnected) { adminMarkers.Remove(id); continue; }
                foreach (var d in npcData.Npcs.Where(x => x.Placed && Dist(x.Pos, p.transform.position) < 300f))
                    p.SendConsoleCommand("ddraw.text", 5.2f, d.Enabled ? Color.green : Color.red, d.Pos + Vector3.up * 2.2f, "<size=14>" + d.Name + " (" + d.Role + ")</size>");
                foreach (var s in npcData.JailSpots) p.SendConsoleCommand("ddraw.text", 5.2f, Color.red, new Vector3(s[0], s[1] + 1.5f, s[2]), "<size=14>JAIL</size>");
            }
        }
        void FillNpcAdmin(BasePlayer p, View v)
        {
            var av = NA(p);
            Func<NpcDef, bool> other = x => x.Role != "guard" && x.Role != "quest";
            var list = npcData.Npcs.Where(x => (av.Filter == "all" || (av.Filter == "other" ? other(x) : x.Role == av.Filter))
                                             && (av.Search == "" || x.Id.Contains(av.Search) || x.Name.ToLowerInvariant().Contains(av.Search))).ToList();
            v.Text("pivx2v", npcData.Npcs.Count(x => x.Placed) + " of " + npcData.Npcs.Count + " NPCs placed  -  click a row to edit, MOVE HOME HERE to place");
            v.Color("igmx9x", Tab(av.Filter == "all")).Command("igmx9x", "bcp.c npc admin filter all");
            v.Color("3bhp1t", Tab(av.Filter == "guard")).Color("9a6d1k", Tab(av.Filter == "quest")).Color("e3umz9", Tab(av.Filter == "other"));
            v.Input("h7gcdi", av.Search);
            var rows = new[] {
                new[] { "kmijho", "2ht5gt", "vvnyg9", "bg04ia", "cs1q3k", "n8kvml", "81a102", "9qb6b1", "7kv0oe" }, new[] { "jsoash", "it6eub", "l3kleu", "7wycq3", "gq7b10", "1x4j12", "nzqris", "2k8hph", "m1oo0w" },
                new[] { "8hajjk", "medi6w", "8841cs", "lc0lak", "4rggf2", "9e7n7j", "s59juo", "kbikiw", "rnj4o2" }, new[] { "bh4ayb", "7wh04u", "i4sekz", "1zfzcb", "urbfbc", "406to4", "wjao55", "uufcmj", "okuoa4" },
                new[] { "05wk12", "kqnt61", "cy9a3q", "sgog73", "ldc8x8", "t4iu0l", "ghvdii", "df0mby", "fdcbpz" }, new[] { "gzg7yv", "g5jvng", "enuc8m", "dv81xi", "m2bzi1", "8my6lh", "xzrdv9", "ghqg9n", "mfn01v" },
                new[] { "blzg7v", "q26hds", "0dtgh0", "uvd0x2", "r6oeng", "uyur3r", "icicly", "8ahsc6", "mjzjtl" }, new[] { "wmo4nm", "mhxtr5", "g07d24", "5y2pj4", "crnt7x", "ftczlq", "j9t4hk", "jzxzft", "xzjqi7" },
                new[] { "8wa6d4", "txj9u0", "be9hft", "j5qg20", "1n43yr", "fhnxsh", "2ywcce", "jc7ev9", "i4pec8" } };
            var pages = Math.Max(1, (list.Count + rows.Length - 1) / rows.Length); if (av.Page >= pages) av.Page = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; var k = av.Page * rows.Length + i;
                if (k >= list.Count) { v.Hidden(r[0]); continue; }
                var d = list[k]; var z = d.Placed ? TopZoneAt(d.Pos) : null;
                v.Command(r[0], "bcp.c npc admin select " + d.Id).Color(r[0], d.Id == av.Sel ? "1 0.478 0.102 0.18" : "1 1 1 0.03");
                v.Text(r[1], d.Name).Text(r[2], d.Id).Text(r[3], RoleName[d.Role]);
                v.Text(r[4], !d.Placed ? "NOT PLACED" : z != null ? ZoneName(z) : (int)d.X + ", " + (int)d.Z).TextColor(r[4], d.Placed ? CWhite : CRed);
                v.Text(r[5], d.Move == "stand" ? "Stand" : d.Move == "patrol" ? "Patrol" : "Wander");
                v.Command(r[6], "bcp.c npc tp " + d.Id).Command(r[7], "bcp.c npc select " + d.Id).Command(r[8], "bcp.c npc remove " + d.Id);
            }
            v.Text("hdp745", "Showing " + Math.Min(list.Count, av.Page * rows.Length + 1) + "-" + Math.Min(list.Count, (av.Page + 1) * rows.Length) + " of " + list.Count + (pages > 1 ? "   -   click here for the next page" : ""));
            if (pages > 1) v.Button("hdp745", "", "bcp.c npc admin next");
            var s = NpcById(av.Sel) ?? list.FirstOrDefault(); if (s == null) { v.Hidden("50p45z"); return; }
            av.Sel = s.Id; var id = s.Id;
            v.Text("6f6kqp", s.Name).Text("osgzuv", s.Id + "   |   " + (s.Placed ? "x " + (int)s.X + "  z " + (int)s.Z : "not placed"));
            v.Button("50p45z", "MOVE HOME HERE", "bcp.c npc here " + id, COrange, CTextDark, 10, "230 -24", "354.67 -6");
            v.Input("fr76tw", s.Name).Command("fr76tw", "bcp.c npc rename " + id);
            var roleBtn = new Dictionary<string, string> { ["quest"] = "y01lis", ["guard"] = "d8119a", ["taxi"] = "d14dan", ["landlord"] = "q22s2a", ["profession"] = "9kqdp1", ["citizen"] = "dt7esr" };
            foreach (var kv in roleBtn) v.Command(kv.Value, "bcp.c npc role " + id + " " + kv.Key).Color(kv.Value, Tab(s.Role == kv.Key));
            v.Command("9pceo9", "bcp.c npc move " + id + " stand").Color("9pceo9", Tab(s.Move == "stand"));
            v.Command("v4r1hk", "bcp.c npc move " + id + " patrol").Color("v4r1hk", Tab(s.Move == "patrol"));
            v.Command("psgmlg", "bcp.c npc move " + id + " wander").Color("psgmlg", Tab(s.Move == "wander"));
            string rec; var recording = pathRec.TryGetValue(p.userID, out rec) && rec == id;
            v.Text("u2k1cq", (recording ? "RECORDING: " : "Path: ") + s.Path.Count + " points" + (s.Path.Count > 0 ? (s.PathLoop ? ", loops" : ", back and forth") : "") + "   " + string.Join(" ", s.Opt.Where(kv => kv.Value != "").Select(kv => kv.Key + "=" + kv.Value).ToArray()));
            v.Command("2kvfig", "bcp.c npc set " + id + " hurt").Color("2kvfig", s.Hurtable ? CGreen : "0.3 0.3 0.32 1");
            v.Command("4mxrga", "bcp.c npc set " + id + " loot").Color("4mxrga", s.Lootable ? CGreen : "0.3 0.3 0.32 1");
            v.Text("altx01", s.Talks.ToString("N0", CultureInfo.InvariantCulture)).Text("npadej", s.Stops.ToString("N0", CultureInfo.InvariantCulture)).Text("opjx1j", Money(s.Fines));
            v.Text("ut56qx", "              " + (recording ? "STOP RECORDING" : "RECORD PATH")).Command("ut56qx", "bcp.c npc path record " + id).Color("ut56qx", recording ? CRed : "0.3 0.3 0.32 1");
            v.Command("2075vt", "bcp.c npc loadout copy " + id).Command("zermou", "bcp.c npc save").Command("n18844", "bcp.c npc remove " + id);
            v.Text("2075vt", "              COPY MY KIT  (" + (s.Loadout.Count > 0 ? s.Loadout.Count + " items" : "default") + ")");
        }

        // ---------- per-player markers: a small painted sign only its viewer's client receives
        class Mk { public ulong Viewer; public string Kind; public BaseEntity Ent; public Vector3 Pos; public float Until, Yaw; }
        readonly Dictionary<string, Mk> marks = new Dictionary<string, Mk>();   // viewer|kind
        readonly Dictionary<BaseNetworkable, Mk> markByEnt = new Dictionary<BaseNetworkable, Mk>();
        static readonly Dictionary<string, string> MarkPng = new Dictionary<string, string>
        {
            ["quest"] = "iVBORw0KGgoAAAANSUhEUgAAAIAAAABABAMAAAAg+GJMAAAAGFBMVEX/zSjrvSbMpCSafR9rWBs9NBchHhUUFBSEqxKCAAAAqElEQVR42u2WMQrCUAyGv9bJrVKXbuIJdHXr1KlH8EpeqUfQwQPoIDgoZBdMb5CKoTwt+daEj8f/EggEwSTIzGqzAV4HqyX3vsAWiFfAbwiU1CFq8gwkeQby14Pk3gVNnoFOZJ0lMogQgw+Y2eWy3endIcj31Xx9k++/cVlAVjvmYAtQOgSr4TvMFhTDLSPfBxeAt0NwBHg6BA8B7RyDpNeFnk+xr8H49DP3JEpsur8qAAAAAElFTkSuQmCC",
            ["prop"] = "iVBORw0KGgoAAAANSUhEUgAAAIAAAABABAMAAAAg+GJMAAAAGFBMVEX/1yj2zyfkwSaxlyGEcR5ZThoxLBcUFBRr6YVpAAAAr0lEQVR42u2WsQ3CMBRE3w/QG4UBoKSMRAkFSzAIDbMhBTECjJABiAgLBBpqg3JIccT/ra2n8+m+fHZAmwwHOCAFwDh6erwCk313BSEND6xPBe7B24OgKgiD3sbf5EDxwFQFlkaUh20ibuKfBMm8J34oGNSnx6oQAG1ZUU7n3Z9wq6A9Cx5cAGoB0AA8+wQEtR/IgAIgFwCzALaNXhmto7u6uGebpRLlfOf/ggO+mRdLxhawWEL2KAAAAABJRU5ErkJggg==",
            ["goal"] = "iVBORw0KGgoAAAANSUhEUgAAAIAAAABAAQMAAADoGO08AAAABlBMVEX///8oqkaoy3TgAAAAfklEQVR42t2TQQ7AIAgEd40Hjj6Bp/g0v9wX0IsYmxQ5txzMhgyQhUjDMwp+n7hIUraErCcqqQDQTkQBAD0RBID+TsDMzGwsFXnps0/sVpeKiDb9xIT4OkKi+jq2YXouobsP7dtwEZ6yMzu2loxoNSNEMqK2jCiaEewuvvsJbxfrIN/IO86LAAAAAElFTkSuQmCC",
        };
        // one marker per player and kind: a new one replaces (moves) the old
        // FileStorage.Store changed its argument order between Rust versions: find it by parameter types so any version works
        static System.Reflection.MethodInfo storeMi;
        uint StorePng(byte[] data, NetworkableId id)
        {
            if (storeMi == null) storeMi = typeof(FileStorage).GetMethods().FirstOrDefault(m => m.Name == "Store" && m.GetParameters().Any(x => x.ParameterType == typeof(byte[])));
            if (storeMi == null) return 0;
            var ps = storeMi.GetParameters(); var args = new object[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                var t = ps[i].ParameterType;
                args[i] = t == typeof(byte[]) ? (object)data : t == typeof(FileStorage.Type) ? (object)FileStorage.Type.png : t == typeof(NetworkableId) ? (object)id
                        : t == typeof(uint) ? (object)0u : ps[i].HasDefaultValue ? ps[i].DefaultValue : (t.IsValueType ? Activator.CreateInstance(t) : null);
            }
            var r = storeMi.Invoke(FileStorage.server, args);
            return r is uint ? (uint)r : 0;
        }
        void MarkerShow(BasePlayer p, Vector3 pos, string kind, float secs)
        {
            if (!Real(p) || !p.IsConnected || unloading) return;
            var png = kind == "prop" ? "prop" : kind == "quest" ? "quest" : "goal";
            var key = p.userID + "|" + kind; var at = pos + Vector3.up * (png == "quest" ? 2.4f : 1.2f);
            Mk m;
            if (marks.TryGetValue(key, out m) && m.Ent != null && !m.Ent.IsDestroyed)
            {
                m.Until = Time.realtimeSinceStartup + secs;
                if ((m.Pos - at).sqrMagnitude > 2.25f) { m.Pos = at; m.Ent.transform.position = at; m.Ent.UpdateNetworkGroup(); m.Ent.SendNetworkUpdate(); }
                return;
            }
            var yaw = YawTo(at, p.transform.position);
            var e = GameManager.server.CreateEntity("assets/prefabs/deployable/signs/sign.small.wood.prefab", at, Quaternion.Euler(0, yaw + 180f, 0), true);
            if (e == null) return;
            m = new Mk { Viewer = p.userID, Kind = kind, Ent = e, Pos = at, Until = Time.realtimeSinceStartup + secs, Yaw = yaw };
            e.enableSaving = false;
            markByEnt[e] = m; marks[key] = m;   // registered before Spawn: the hook must filter the first send
            Subscribe(nameof(CanNetworkTo));
            try
            {
                e.Spawn();
                foreach (var c in e.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                var gw = e.GetComponent<GroundWatch>(); if (gw != null) UnityEngine.Object.Destroy(gw);
                var dg = e.GetComponent<DestroyOnGroundMissing>(); if (dg != null) UnityEngine.Object.Destroy(dg);
                var sign = e as Signage;
                if (sign != null)
                {
                    if (sign.textureIDs == null || sign.textureIDs.Length == 0) sign.textureIDs = new uint[1];
                    sign.textureIDs[0] = StorePng(Convert.FromBase64String(MarkPng[png]), sign.net.ID);
                    sign.SetFlag(BaseEntity.Flags.Locked, true);
                }
                e.SendNetworkUpdate();
            }
            catch (Exception ex) { PrintWarning("Marker failed: " + ex.Message); MarkerKill(key); }
        }
        void MarkerHide(BasePlayer p, string kind) { MarkerKill(p.userID + "|" + kind); }
        void MarkerKill(string key)
        {
            Mk m; if (!marks.TryGetValue(key, out m)) return;
            marks.Remove(key); if (m.Ent != null) { markByEnt.Remove(m.Ent); if (!m.Ent.IsDestroyed) m.Ent.Kill(); }
        }
        static float YawTo(Vector3 from, Vector3 to) { var d = to - from; return d.sqrMagnitude < 0.0001f ? 0f : YawOf(d.x, d.z); }
        void MarkersLeft(BasePlayer p) { foreach (var k in marks.Keys.Where(x => x.StartsWith(p.userID + "|")).ToList()) MarkerKill(k); Close(p, "npc_tracker"); }
        void MarkersStop() { foreach (var k in marks.Keys.ToList()) MarkerKill(k); }
        void MarkNearestNpc(BasePlayer p, string role)
        {
            var n = NearestNpc(p.transform.position, 99999f, role);
            if (n == null) { Msg(p, "Nobody like that is placed yet."); return; }
            MarkerShow(p, n.Body.transform.position, "goal", 120f); Msg(p, n.Def.Name + " is marked (" + (int)Dist(p.transform.position, n.Body.transform.position) + " m).");
        }

        // ---------- 2 s: markers face their viewer and expire; the mission tracker HUD (board missions and bounty hunts)
        class TrackInfo { public string Title = "", Step = ""; public Vector3? Pos; public long Left; public int Round = 1; public bool Search; }
        readonly Dictionary<ulong, KeyValuePair<ulong, float>> bountyTrack = new Dictionary<ulong, KeyValuePair<ulong, float>>();
        void TrackPlayer(BasePlayer p, BasePlayer t, float secs) { bountyTrack[p.userID] = new KeyValuePair<ulong, float>(t.userID, Time.realtimeSinceStartup + secs); Open(p, "npc_tracker"); }
        TrackInfo TrackFor(BasePlayer p)
        {
            KeyValuePair<ulong, float> bt;
            if (bountyTrack.TryGetValue(p.userID, out bt))
            {
                var t = BasePlayer.FindByID(bt.Key);
                if (t == null || !t.IsConnected || bt.Value < Time.realtimeSinceStartup || D(t).Stars == 0) bountyTrack.Remove(p.userID);
                else return new TrackInfo { Title = "BOUNTY: " + t.displayName, Step = Stars(D(t).Stars) + "   " + Money(D(t).Bounty), Pos = t.transform.position, Round = 25 };
            }
            return BoardTrack(p);
        }
        void MarkersTick()
        {
            float now = Time.realtimeSinceStartup;
            foreach (var kv in marks.ToList())
            {
                var m = kv.Value; var p = BasePlayer.FindByID(m.Viewer);
                if (m.Ent == null || m.Ent.IsDestroyed || p == null || !p.IsConnected || m.Until < now) { MarkerKill(kv.Key); continue; }
                var yaw = YawTo(m.Pos, p.transform.position);
                if (Mathf.Abs(Mathf.DeltaAngle(yaw, m.Yaw)) > 10f) { m.Yaw = yaw; m.Ent.transform.rotation = Quaternion.Euler(0, yaw + 180f, 0); m.Ent.SendNetworkUpdate(); }
            }
            if (marks.Count == 0 && !npcLive.Values.Any(n => NOpt(n.Def, "hidden", "") == "true" && n.Body != null)) Unsubscribe(nameof(CanNetworkTo));
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (!Real(p) || D(p).HudOff) continue;
                var t = TrackFor(p);
                if (t == null) { if (Huds(p).Contains("npc_tracker")) Close(p, "npc_tracker"); continue; }
                Open(p, "npc_tracker");
            }
        }
        static string Compass(Vector3 from, Vector3 to)
        {
            var a = (YawTo(from, to) + 360f) % 360f; var w = new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            return w[Mathf.RoundToInt(a / 45f) % 8];
        }
        void FillTracker(BasePlayer p, View v)
        {
            var t = TrackFor(p); if (t == null) { v.Text("5ze0ng", "No active mission").Text("q0c8r4", "/missions").Text("ynd6sw", ""); return; }
            v.Text("tn5cde", t.Title.StartsWith("BOUNTY") ? "HUNT" : "MISSION").Text("5ze0ng", Cut(t.Title, 40)).Text("q0c8r4", Cut(t.Step, 60));
            string dist = "anywhere";
            if (t.Pos.HasValue)
            {
                var m = Dist(p.transform.position, t.Pos.Value); var r = Math.Max(1, t.Round);
                dist = ((int)(m / r) * r) + " m" + (!t.Search || m <= 30 ? " " + Compass(p.transform.position, t.Pos.Value) : "");
            }
            v.Text("ynd6sw", dist + (t.Left > 0 ? "   " + Clock(t.Left) : ""));
        }
