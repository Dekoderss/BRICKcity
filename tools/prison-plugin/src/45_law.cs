        // Law: crimes, witnesses, wanted stars, fines, bounty, permits, guard stops, bribes, jail (crime_alert, npc_wanted, npc_guard_stop, npc_permits).
        partial class Cfg
        {
            public int MaxStars = 5, DecayUnseenSeconds = 180, DecaySlowFromStars = 4, FineGreen = 50, FineYellow = 150, FineRed = 400, BountyPerStar = 100, FineClearsMaxStars = 2;
            public int WarrantAfterHours = 48, JailStars = 4, JailSecondsPerStar = 90, JailMinSeconds = 120, JailChoreSeconds = 20, CrimeCooldownSeconds = 10;
            public int StopCooldownSeconds = 90, StopCountdownSeconds = 5, StopFleeMeters = 8, FinePistolItem = 50, FineRifleItem = 150, BountyPairMinutes = 30, OfficerPayPerStar = 50, CleanSearchRep = 15;
            public int PistolPermitPrice = 800, PistolPermitRenew = 300, PistolPermitDays = 7, PistolPermitLevel = 5;
            public int RiflePermitPrice = 2500, RiflePermitRenew = 600, RiflePermitDays = 7, RiflePermitLevel = 15;
            public int TaxiPermitPrice = 2000, TaxiPermitRenew = 500, TaxiPermitDays = 14, TaxiPermitLevel = 10;
            public int BuildPermitPrice = 1000, BuildPermitRenew = 250, BuildPermitDays = 7;
            public bool WeaponsmithCarriesPistols = true;
        }
        int FineFor(int sev) { return sev >= 3 ? cfg.FineRed : sev == 2 ? cfg.FineYellow : cfg.FineGreen; }

        class LawRt { public float SeenAt; public bool Seen; public Dictionary<string, float> LastCrime = new Dictionary<string, float>(); public Dictionary<string, long> Ignored = new Dictionary<string, long>(); public Dictionary<ulong, long> BountyPair = new Dictionary<ulong, long>(); public HashSet<string> Inside = new HashSet<string>(); }
        readonly Dictionary<ulong, LawRt> lawRt = new Dictionary<ulong, LawRt>();
        LawRt LR(ulong id) { LawRt r; if (!lawRt.TryGetValue(id, out r)) lawRt[id] = r = new LawRt { SeenAt = Time.realtimeSinceStartup }; return r; }
        // a guard stop in progress
        class Stop { public string Guard = "", GuardId = "", Place = ""; public BasePlayer Officer; public Vector3 At; public float Ends; public bool Arrest, Scanned, View, Countdown; public int CheckFine; public List<string[]> Found = new List<string[]>(); public int Confiscated; }
        readonly Dictionary<ulong, Stop> stops = new Dictionary<ulong, Stop>();
        readonly HashSet<ulong> onDuty = new HashSet<ulong>();
        bool OnDuty(BasePlayer p) { return p != null && onDuty.Contains(p.userID); }
        class AlertView { public string Label, Witness, Mode; public int Sev, Added, Rep, Dist; }
        readonly Dictionary<ulong, AlertView> alertsFor = new Dictionary<ulong, AlertView>();

        void LawInit()
        {
            Route("permits", (p, a) => { stops[p.userID] = new Stop { View = true, Guard = "Permit office", Place = "Papers" }; Open(p, "npc_permits"); });
            Route("fines", (p, a) => { if (Arg(a, 0) == "pay") PayFines(p, true); else Msg(p, "Open fines: " + Money(FinesDue(D(p))) + ". /fines pay pays them all."); });
            Route("duty", (p, a) => { if (!permission.UserHasPermission(p.UserIDString, PermGuard)) { Msg(p, "Guards only."); return; } if (!onDuty.Remove(p.userID)) onDuty.Add(p.userID); Msg(p, OnDuty(p) ? "On duty. You count as a guard witness and can /arrest <name>." : "Off duty."); });
            Route("arrest", CmdArrest);
            Route("guardstop", (p, a) => Popup(p, "npc_guard_stop", 5f), true);   // admin preview of the popup
            Route("crimealert", (p, a) => { alertsFor[p.userID] = new AlertView { Label = "Firing a gun in public", Witness = "Seen by Guard Miller, 32m", Mode = "SEEN", Sev = 3, Added = 2, Rep = -10 }; Popup(p, "crime_alert", 6f); }, true);   // admin preview of the popup
            Fill("crime_alert", FillCrimeAlert); Fill("npc_wanted", FillWanted); Fill("npc_guard_stop", FillGuardStop); Fill("npc_permits", FillPermits);
        }

        // ---------- the crime pipeline: off, cooldown, good, unseen, seen, reported
        string ReportCrime(BasePlayer p, string key, BaseEntity victim = null, bool witnessed = false)
        {
            if (!Real(p) || p.IsDead()) return "off";
            if (cfg.AdminsCommitNoCrimes && IsAdmin(p)) return "off";
            RuleDef rd; if (!RuleByKey.TryGetValue(key, out rd)) return "off";
            var set = Zs(p); var rules = RulesOf(set);
            if (set.Count == 0 && !witnessed) return "off";
            var act = ParseAct(Rv(rules, key)); if (!act.On) return "off";
            var lr = LR(p.userID); float last;
            if (lr.LastCrime.TryGetValue(key, out last) && Time.realtimeSinceStartup - last < cfg.CrimeCooldownSeconds) return "cooldown";
            lr.LastCrime[key] = Time.realtimeSinceStartup;
            var d = D(p);
            if (act.Stars == 0 && act.Rep >= 0) { AddRep(p, act.Rep, "good"); PathAdd(p, key == "act.good.pay_fine" ? 2 : 1, rd.Label); return "good"; }
            var top = TopZone(set); var zoneName = top != null ? top.Name : "the city";
            if (top != null) { long ign; if (lr.Ignored.TryGetValue(top.Id, out ign) && ign > Now()) return "unseen"; }
            string witness = null; float wdist = 0; bool guard = false;
            if (witnessed) { witness = "the guards"; guard = true; }
            else
            {
                int sight = Ri(rules, "guards.sight"), fov = Ri(rules, "guards.fov"), hearing = Ri(rules, "guards.hearing");
                var civ = Rv(rules, "witness.civilians") != "false";
                foreach (var n in npcLive.Values)
                {
                    if (n.Body == null || n.Body.IsDead()) continue;
                    var isGuard = n.Def.Role == "guard";
                    if (!isGuard && !civ) continue;
                    var dist = Dist(n.Body.eyes.position, p.eyes.position);
                    bool heard = rd.Noise && isGuard && dist <= hearing;
                    bool sees = dist <= sight && InFov(n.Body, p, fov) && HasLos(n.Body.eyes.position, p.eyes.position);
                    if (!heard && !sees) continue;
                    if (witness == null || (isGuard && !guard) || dist < wdist) { witness = n.Def.Name; wdist = dist; guard = isGuard; }
                    if (guard) break;
                }
                foreach (var o in BasePlayer.activePlayerList)
                    if (o != p && OnDuty(o) && Dist(o.eyes.position, p.eyes.position) <= Math.Max(30, sight) && HasLos(o.eyes.position, p.eyes.position)) { witness = "Officer " + o.displayName; wdist = Dist(o.transform.position, p.transform.position); guard = true; break; }
            }
            if (witness == null) { Interface.CallHook("OnBcCrimeUnseen", p, key, top != null ? top.Id : ""); QuestEvent(p, "CRIME_UNSEEN", key, 1); return "unseen"; }
            int wmax = Ri(rules, "wanted.max"); if (!rules.ContainsKey("wanted.max")) wmax = cfg.MaxStars;
            if (guard) { ApplyCrime(p, rd, act, zoneName, witness, (int)wdist, "SEEN", rules); return "seen"; }
            var delay = Math.Max(0, Ri(rules, "witness.delay"));
            timer.Once(delay, () => { if (p != null && p.IsConnected) { Msg(p, witness + " called the guards."); ApplyCrime(p, rd, act, zoneName, witness, (int)wdist, "REPORTED", rules); } });
            return "reported";
        }
        int Ri(Dictionary<string, string> rules, string key) { int n; return int.TryParse(Rv(rules, key), out n) ? n : 0; }
        static bool InFov(BasePlayer looker, BasePlayer target, int fov)
        {
            if (fov >= 360) return true;
            var dir = target.eyes.position - looker.eyes.position; dir.y = 0;
            var fwd = looker.eyes.BodyForward(); fwd.y = 0;
            return Vector3.Angle(fwd, dir) <= fov / 2f;
        }
        static readonly int LosMask = LayerMask.GetMask("World", "Construction", "Terrain");
        static bool HasLos(Vector3 a, Vector3 b) { return !Physics.Linecast(a, b, LosMask); }

        void ApplyCrime(BasePlayer p, RuleDef rd, Act act, string zone, string witness, int dist, string mode, Dictionary<string, string> rules)
        {
            var d = D(p); var old = d.Stars;
            var max = rules.ContainsKey("wanted.max") ? Ri(rules, "wanted.max") : cfg.MaxStars;
            d.Stars = Math.Max(old, Math.Min(Math.Min(max, cfg.MaxStars), old + act.Stars));
            var added = d.Stars - old;
            var fine = FineFor(act.Sev);
            if (act.Rep != 0) AddRep(p, act.Rep, "crime");
            d.Bounty += added * cfg.BountyPerStar;
            if (added > 0) PathAdd(p, -added, rd.Label);
            d.CrimeCount++;
            d.Crimes.Insert(0, new CrimeRec { T = Now(), Key = rd.Key, Label = rd.Label, Zone = zone, Stars = act.Stars, Fine = fine, Witness = witness });
            if (d.Crimes.Count > 50) d.Crimes.RemoveAt(50);
            LR(p.userID).SeenAt = Time.realtimeSinceStartup;
            Interface.CallHook("OnBcCrime", p, rd.Key, added, d.Stars, zone, witness);
            Log("law", p.displayName + ": " + rd.Label + " (" + zone + ", " + witness + ")");
            alertsFor[p.userID] = new AlertView { Label = rd.Label, Witness = (mode == "SEEN" ? "Seen by " : "Reported by ") + witness + (dist > 0 ? ", " + dist + "m" : ""), Mode = mode, Sev = act.Sev, Added = added, Rep = act.Rep };
            Popup(p, "crime_alert", 6f);
            LawHud(p); HudDirty(p);
            // the guard response
            var resp = Rv(rules, "guards.response." + act.Sev);
            var shootAt = Ri(rules, "guards.shoot.at.stars"); if (shootAt > 0 && d.Stars >= shootAt) resp = "attack";
            switch (resp)
            {
                case "warn": Msg(p, witness + ": \"Knock it off. Next time it's a fine.\""); break;
                case "fine": Msg(p, witness + ": \"That's a " + Money(fine) + " fine. Pay it at a guard or /fines pay.\""); break;
                case "search": case "arrest": { var g = NearestGuard(p.transform.position, 30f); if (g != null) StartStop(p, g.Def.Name, g.Def.Id, resp == "arrest"); break; }
                case "attack": GuardsHostile(p, 120f); Msg(p, "<color=#ef4444>Guards open fire!</color>"); break;
            }
        }
        int FinesDue(PData d) { return d.Crimes.Where(c => !c.Paid).Sum(c => c.Fine) + (int)d.ExtraFine; }

        // ---------- HUDs
        void FillCrimeAlert(BasePlayer p, View v)
        {
            AlertView a; if (!alertsFor.TryGetValue(p.userID, out a)) return;
            v.Text("4dg400", a.Mode == "SEEN" ? "CRIME SEEN BY GUARD" : "CRIME REPORTED").Text("wq8qwn", a.Label).Text("8penfo", a.Witness);
            v.Text("2ymtkm", a.Sev == 1 ? "MINOR" : a.Sev == 2 ? "SERIOUS" : "FELONY").TextColor("2ymtkm", a.Sev == 1 ? CGreen : a.Sev == 2 ? CYellow : CRed);
            v.Text("di039g", "+" + a.Added).Text("e7umb0", a.Rep + " REP");
            StarImages(v, new[] { "6h3f2b", "ldg9hz", "xoleju", "wrcisr", "udh4q7" }, D(p).Stars);
        }
        void LawHud(BasePlayer p)
        {
            if (p == null || !p.IsConnected) return;
            var d = D(p);
            if ((d.Stars > 0 || IsJailed(p.userID)) && !d.HudOff) { Open(p, "npc_wanted"); Refresh(p, "npc_wanted"); } else Close(p, "npc_wanted");
        }
        void FillWanted(BasePlayer p, View v)
        {
            var d = D(p);
            if (IsJailed(p.userID)) { v.Text("8v7omq", "JAIL " + Clock(d.JailUntil - Now())).TextColor("8v7omq", CRed); v.HideAll(new[] { "qfdsbi", "wx35k9", "3ncgnc", "huw71p", "bcyl8e" }); return; }
            var lr = LR(p.userID);
            v.Text("8v7omq", lr.Seen ? "SEEN" : d.Bounty > 0 ? Money(d.Bounty) : "WANTED").TextColor("8v7omq", lr.Seen ? CRed : CYellow);
            StarImages(v, new[] { "qfdsbi", "wx35k9", "3ncgnc", "huw71p", "bcyl8e" }, d.Stars);
        }

        // ---------- ticks
        void LawTick1()
        {
            foreach (var kv in stops.ToList())
            {
                var p = BasePlayer.FindByID(kv.Key); var s = kv.Value;
                if (p == null || !p.IsConnected) { stops.Remove(kv.Key); continue; }
                if (!s.Countdown) continue;
                if (Dist(p.transform.position, s.At) > cfg.StopFleeMeters) { s.Countdown = false; stops.Remove(kv.Key); Close(p, "npc_guard_stop"); D(p).LastStop = Now(); FleeStop(p, s); continue; }
                if (Time.realtimeSinceStartup >= s.Ends) { s.Countdown = false; Close(p, "npc_guard_stop"); Scan(p, s); Open(p, "npc_permits"); continue; }
                Refresh(p, "npc_guard_stop");
            }
            GuardCheckpoints();
        }
        void FleeStop(BasePlayer p, Stop s)
        {
            Msg(p, s.Guard + ": \"Hey! Get back here!\"");
            ReportCrime(p, "act.law.flee_guard", null, true);
            if (D(p).Stars >= cfg.JailStars) GuardsHostile(p, 120f);
        }
        int lawTick2;
        void LawTick2()
        {
            lawTick2++;
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (!Real(p)) continue;
                var d = D(p); if (d.Stars <= 0) continue;
                var lr = LR(p.userID); var rules = RulesOf(Zs(p));
                var seen = SeenByGuard(p, rules);
                if (seen != lr.Seen) { lr.Seen = seen; Refresh(p, "npc_wanted"); }
                if (seen) { lr.SeenAt = Time.realtimeSinceStartup; continue; }
                var decay = rules.ContainsKey("wanted.decay") ? Ri(rules, "wanted.decay") : cfg.DecayUnseenSeconds;
                if (decay <= 0) continue;
                if (d.Stars >= cfg.DecaySlowFromStars) decay *= 2;
                if (Time.realtimeSinceStartup - lr.SeenAt >= decay)
                {
                    d.Stars--; lr.SeenAt = Time.realtimeSinceStartup;
                    if (d.Stars == 0) { d.Bounty = 0; Msg(p, "The heat is off. No more wanted stars."); }
                    else Msg(p, "You lay low: -1 star (" + d.Stars + " left).");
                    LawHud(p); HudDirty(p);
                }
                else if (lawTick2 % 2 == 0) Refresh(p, "npc_wanted");
            }
        }
        bool SeenByGuard(BasePlayer p, Dictionary<string, string> rules)
        {
            int sight = Ri(rules, "guards.sight"), fov = Ri(rules, "guards.fov");
            if (sight <= 0) return false;
            foreach (var n in npcLive.Values)
                if (n.Def.Role == "guard" && n.Body != null && !n.Body.IsDead() && Dist(n.Body.transform.position, p.transform.position) <= sight && InFov(n.Body, p, fov) && HasLos(n.Body.eyes.position, p.eyes.position)) return true;
            return false;
        }
        void LawTick60()
        {
            foreach (var kv in pf.P.Where(x => x.Value.JailUntil > 0).ToList())
            {
                var d = kv.Value; var p = BasePlayer.FindByID(kv.Key);
                if (d.JailUntil <= Now()) { if (p != null && p.IsConnected) Release(p); continue; }
                if (p != null && p.IsConnected) { Msg(p, "Jail: " + Dur(d.JailUntil - Now()) + " left. Cleaning chores cut " + cfg.JailChoreSeconds + " s each."); Refresh(p, "npc_wanted"); }
            }
        }

        // ---------- guard checkpoints: a guard stops players who walk into its radius
        readonly Dictionary<string, HashSet<ulong>> inRadius = new Dictionary<string, HashSet<ulong>>();
        void GuardCheckpoints()
        {
            foreach (var n in npcLive.Values)
            {
                if (n.Def.Role != "guard" || n.Body == null || n.Body.IsDead() || !OnShift(n.Def)) continue;
                var radius = NOpt(n.Def, "radius", 12f);
                HashSet<ulong> was; if (!inRadius.TryGetValue(n.Def.Id, out was)) inRadius[n.Def.Id] = was = new HashSet<ulong>();
                var now = new HashSet<ulong>();
                foreach (var p in BasePlayer.activePlayerList)
                {
                    if (!Real(p) || p.IsDead() || p.IsSleeping() || Dist(p.transform.position, n.Body.transform.position) > radius) continue;
                    now.Add(p.userID);
                    if (stops.ContainsKey(p.userID) || IsJailed(p.userID) || IsAdmin(p) || AnyMenu(p)) continue;
                    var d = D(p); if (Now() - d.LastStop < cfg.StopCooldownSeconds) continue;
                    var rules = RulesOf(Zs(p));
                    var held = p.GetActiveItem();
                    var warrant = d.Crimes.Any(c => !c.Paid && Now() - c.T > cfg.WarrantAfterHours * 3600);
                    bool stop = d.Stars > 0 || (held != null && IsGun(held.info.shortname) && !GunLegal(p, held.info.shortname)) || warrant;
                    if (!stop && !was.Contains(p.userID) && Rv(rules, "guards.search") != "false")
                    {
                        var chance = Ri(rules, "guards.search.chance") * (d.Path > 0 ? 0.5f : d.Path < 0 ? 1.5f : 1f) - Effect(p.userID, "search.evade");
                        stop = UnityEngine.Random.Range(0f, 100f) < chance;
                    }
                    if (stop) { if (warrant) { d.Stars = Math.Min(cfg.MaxStars, d.Stars + 1); LawHud(p); } StartStop(p, n.Def.Name, n.Def.Id, d.Stars >= cfg.JailStars); }
                }
                inRadius[n.Def.Id] = now;
            }
        }
        void StartStop(BasePlayer p, string guard, string guardId, bool arrest, BasePlayer officer = null)
        {
            if (stops.ContainsKey(p.userID) || IsJailed(p.userID)) return;
            var d = D(p); d.LastStop = Now();
            CloseTop(p);
            stops[p.userID] = new Stop { Guard = guard, GuardId = guardId, Officer = officer, At = p.transform.position, Ends = Time.realtimeSinceStartup + cfg.StopCountdownSeconds, Arrest = arrest, Countdown = true, Place = ZoneName(TopZoneOf(p) ?? "") };
            NpcFace(guardId, p.transform.position);
            Msg(p, guard + ": \"Stop right there! Papers check.\"");
            Open(p, "npc_guard_stop");
        }
        void FillGuardStop(BasePlayer p, View v)
        {
            Stop s; if (!stops.TryGetValue(p.userID, out s)) { v.Text("oq5jfn", "5"); return; }
            v.Text("2yhmt4", s.Arrest ? "HALT! YOU'RE UNDER ARREST" : "HALT! SHOW YOUR PAPERS");
            v.Text("vqk3v2", s.Guard + " is checking you. Stand still.");
            v.Text("oq5jfn", Mathf.CeilToInt(Mathf.Max(0, s.Ends - Time.realtimeSinceStartup)).ToString());
        }

        // ---------- the scan
        bool GunLegal(BasePlayer p, string sn)
        {
            if (cfg.Pistols.Contains(sn)) return HasPermit(p.userID, "pistol") || (cfg.WeaponsmithCarriesPistols && D(p).Job == "weaponsmith");
            if (cfg.PermitRifles.Contains(sn)) return HasPermit(p.userID, "rifle");
            return false;
        }
        bool HasPermit(ulong id, string permit) { Permit x; return D(id).Permits.TryGetValue(permit, out x) && x.Expires > Now(); }
        void Scan(BasePlayer p, Stop s)
        {
            if (s.Scanned) return; s.Scanned = true;
            var d = D(p); int fine = 0;
            foreach (var it in AllItems(p).ToList())
            {
                var sn = it.info.shortname; var name = it.info.displayName.english + (it.amount > 1 ? " x" + it.amount : "");
                if (cfg.Lockpicks.Contains(sn)) { s.Found.Add(new[] { name, "Contraband" }); ReportCrime(p, "act.contraband.carry_lockpick", null, true); continue; }
                if (cfg.Contraband.Contains(sn))
                {
                    var expl = sn.StartsWith("explosive.") || sn.StartsWith("grenade.") || sn.StartsWith("ammo.rocket");
                    s.Found.Add(new[] { name, "Confiscated" }); ReportCrime(p, expl ? "act.contraband.carry_explosive" : "act.contraband.blackmarket_gun", null, true);
                    it.RemoveFromContainer(); it.Remove(); s.Confiscated++; Log("confiscate", p.displayName + ": " + name); continue;
                }
                if (cfg.Pistols.Contains(sn) || cfg.PermitRifles.Contains(sn))
                {
                    if (GunLegal(p, sn)) { s.Found.Add(new[] { name, "Allowed" }); continue; }
                    var f = cfg.Pistols.Contains(sn) ? cfg.FinePistolItem : cfg.FineRifleItem; fine += f;
                    s.Found.Add(new[] { name, D(p).Permits.ContainsKey(cfg.Pistols.Contains(sn) ? "pistol" : "rifle") ? "Permit expired" : "No permit" });
                    it.RemoveFromContainer(); it.Remove(); s.Confiscated++; Log("confiscate", p.displayName + ": " + name);
                }
            }
            s.CheckFine = fine; d.ExtraFine += fine;
            if (d.Stars >= cfg.JailStars) s.Arrest = true;
            if (s.Found.Count == 0 || s.Found.All(x => x[1] == "Allowed")) { if (FinesDue(d) == 0 && d.Stars == 0) { AddRep(p, cfg.CleanSearchRep, "search"); Msg(p, s.Guard + ": \"Clean. Move along.\""); } }
            LawHud(p); HudDirty(p);
        }

        // ---------- npc_permits: the stop result and the four permits
        class PermitInfo { public string Id, Name, Code, Allows; public int Price, Renew, Days, Level; }
        List<PermitInfo> Permits()
        {
            return new List<PermitInfo>
            {
                new PermitInfo { Id = "pistol", Name = "PISTOL PERMIT", Code = "PP", Allows = "Carry and draw a pistol in town.", Price = cfg.PistolPermitPrice, Renew = cfg.PistolPermitRenew, Days = cfg.PistolPermitDays, Level = cfg.PistolPermitLevel },
                new PermitInfo { Id = "rifle", Name = "RIFLE PERMIT", Code = "RP", Allows = "Semi rifles, bolt and shotguns.", Price = cfg.RiflePermitPrice, Renew = cfg.RiflePermitRenew, Days = cfg.RiflePermitDays, Level = cfg.RiflePermitLevel },
                new PermitInfo { Id = "build", Name = "BUILDER'S PERMIT", Code = "BP", Allows = "Build outside your apartment.", Price = cfg.BuildPermitPrice, Renew = cfg.BuildPermitRenew, Days = cfg.BuildPermitDays, Level = 0 },
                new PermitInfo { Id = "taxi", Name = "DRIVER LICENCE", Code = "DL", Allows = "Drive city vehicles legally.", Price = cfg.TaxiPermitPrice, Renew = cfg.TaxiPermitRenew, Days = cfg.TaxiPermitDays, Level = cfg.TaxiPermitLevel },
            };
        }
        int PermitPrice(BasePlayer p, PermitInfo pi, bool renew)
        {
            var price = renew ? pi.Renew : pi.Price; var path = D(p).Path;
            if (path > 0) price = price * 80 / 100; else if (path < 0) price = price * 120 / 100;
            if (pi.Id == "pistol" && D(p).Job == "weaponsmith") price /= 2;
            return price;
        }
        string PermitBlock(BasePlayer p, PermitInfo pi)
        {
            var d = D(p);
            if (LevelInfo(p.userID).Level < pi.Level) return "requires level " + pi.Level;
            if (pi.Id == "rifle" && (d.Path < 0 || d.Stars > 0)) return "requires a clean, lawful record";
            if (pi.Id == "build" && AptOf(p.userID) == null) return "requires an apartment";
            if (IsJailed(p.userID)) return "not from jail";
            return null;
        }
        void FillPermits(BasePlayer p, View v)
        {
            Stop s; stops.TryGetValue(p.userID, out s); s = s ?? new Stop { View = true, Guard = "Permit office" };
            var d = D(p); var due = FinesDue(d);
            v.Text("1pz5mp", s.Guard).Text("uflu8p", s.View ? "Permit office  -  no search" : (s.Place != "" ? s.Place + " checkpoint" : "Checkpoint"));
            v.Text("166dlj", d.Stars + " / " + cfg.MaxStars); StarImages(v, new[] { "jmthhm", "ev2xe4", "1w99k6", "nttuvh", "3r36t8" }, d.Stars);
            var rows = new[] { new[] { "3tyobo", "s26tgo", "p8lh1j" }, new[] { "qhz3t4", "5l7df5", "6oh8bd" }, new[] { "t2d79b", "lblu6x", "2ifkei" }, new[] { "fc4n8v", "uygdub", "m8skxv" } };
            for (int i = 0; i < rows.Length; i++)
            {
                if (i >= s.Found.Count) { if (i == 0 && s.Scanned) v.Text(rows[0][1], "Nothing found").Text(rows[0][2], "Clean").TextColor(rows[0][2], CGreen); else if (i == 0 && !s.Scanned) v.Text(rows[0][1], "No search").Text(rows[0][2], "-"); else v.Hidden(rows[i][0]); continue; }
                var f = s.Found[i]; v.Text(rows[i][1], f[0]).Text(rows[i][2], f[1]).TextColor(rows[i][2], f[1] == "Allowed" ? CGreen : CRed);
            }
            v.Text("6uo9d6", Money(due)).TextColor("6uo9d6", due > 0 ? CRed : CGreen);
            v.Text("qxhb5e", s.Confiscated + (s.Confiscated == 1 ? " item" : " items"));
            // the mode: passed, fine due, arrest
            if (s.Arrest && !s.View)
            {
                v.Text("4ayr4f", "            GO QUIETLY  (" + Dur(JailTime(d.Stars) / 2) + ")").Command("4ayr4f", "bcp.c npc guard surrender");
                v.Text("2rkxm0", "ARREST");
            }
            else if (due > 0) { v.Text("4ayr4f", "            PAY FINES  " + Money(due)).Command("4ayr4f", "bcp.c npc guard pay"); v.Text("2rkxm0", "FINE DUE"); }
            else { v.Hidden("4ayr4f"); v.Text("2rkxm0", s.View ? "PERMITS" : "PASSED"); }
            var bribeOk = !s.View && (d.Stars > 0 || due > 0) && RuleOf(p, "guards.bribe") != "false";
            if (bribeOk) v.Button("x3t6mx", "BRIBE  " + Money(BribeCost(p)) + "  (" + BribeChance(p) + "%)", "bcp.c npc guard bribe", "0.75 0.6 0.1 0.95", CTextDark, 12, "10.67 -378", "218.67 -356");
            // permit cards
            var cards = new[] {
                new[] { "tol5yo", "l5ha7x", "961ds7", "3unzdw", "ftkdqc", "prjbp9", "7nkk25", "vpoaw7", "i5m3ce", "" },
                new[] { "zlpo1u", "falt93", "amnfdt", "f87jqi", "avmm5h", "5qc9q3", "w4g0u5", "se3on1", "7biwtl", "kygchl" },
                new[] { "suzhrp", "unrmwo", "cgbdpw", "jnzfbl", "kst5dl", "wcnn4f", "kcvp6m", "e9x3mi", "gjo6bs", "" },
                new[] { "uglc96", "k178iy", "32wy0h", "3bz0vb", "0j4f5s", "j0zug4", "yj8cwh", "lpoaz8", "6wbc1j", "iaff2q" } };
            var list = Permits();
            for (int i = 0; i < 4; i++)
            {
                var c = cards[i]; var pi = list[i]; Permit own; var has = d.Permits.TryGetValue(pi.Id, out own);
                var valid = has && own.Expires > Now(); var block = PermitBlock(p, pi);
                v.Text(c[1], "BRICK'S CITY  -  " + pi.Name).Text(c[2], p.displayName).Text(c[6], pi.Allows);
                v.Text(c[3], has ? pi.Code + "-" + (d.Inmate * 7 + i * 1000).ToString("00000") : "-");
                v.Text(c[4], has ? DateTimeOffset.FromUnixTimeSeconds(own.Bought).ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : "-");
                v.Text(c[5], has ? DateTimeOffset.FromUnixTimeSeconds(own.Expires).ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : "-");
                v.Color(c[7], valid ? CGreen : has ? CRed : CGrey);
                string status, cmd = null, btn = null;
                if (valid) { var left = own.Expires - Now(); status = "Valid  -  " + Dur(left) + " left"; if (left < 3 * 86400) { cmd = "bcp.c npc permit renew " + pi.Id; btn = "RENEW " + Money(PermitPrice(p, pi, true)); } }
                else if (has) { var ago = Now() - own.Expires; status = "Expired " + Dur(ago) + " ago"; if (ago < 7 * 86400) { cmd = "bcp.c npc permit renew " + pi.Id; btn = "RENEW " + Money(PermitPrice(p, pi, true)); } else { cmd = "bcp.c npc permit buy " + pi.Id; btn = "BUY " + Money(PermitPrice(p, pi, false)); } }
                else { status = block != null ? "Not owned  -  " + block : "Not owned"; cmd = "bcp.c npc permit buy " + pi.Id; btn = "BUY " + Money(PermitPrice(p, pi, false)); }
                v.Text(c[8], status).TextColor(c[8], valid ? CGreen : has ? CRed : CGrey);
                if (c[9] != "") { if (cmd == null || block != null && !has) v.Hidden(c[9]); else v.Text(c[9], "           " + btn).Command(c[9], cmd); }
                else if (cmd != null && (block == null || has)) v.Button(c[8], "", cmd).Text(c[8], status + "   >  " + btn);
            }
        }
        void LawPermitsClosed(BasePlayer p)
        {
            Stop s; if (!stops.TryGetValue(p.userID, out s)) return;
            stops.Remove(p.userID);
            if (s.View) return;
            var d = D(p);
            if (s.Arrest) { Msg(p, "You ran from an arrest."); ReportCrime(p, "act.law.flee_guard", null, true); GuardsHostile(p, 120f); return; }
            if (FinesDue(d) > 0 && s.CheckFine > 0) { Msg(p, s.Guard + ": \"Walking away from a fine? That's resisting.\""); ReportCrime(p, "act.law.resist_search", null, true); }
        }

        // npc guard ... / npc permit ... (routed from the npc command)
        void LawNpcCmd(BasePlayer p, string[] a)
        {
            Stop s; stops.TryGetValue(p.userID, out s);
            var d = D(p);
            if (Arg(a, 0) == "guard")
            {
                switch (Arg(a, 1))
                {
                    case "pay": PayFines(p, false); if (s != null) { s.Arrest = d.Stars >= cfg.JailStars; } Refresh(p, "npc_permits"); return;
                    case "surrender":
                        if (s == null) return;
                        stops.Remove(p.userID); CloseTop(p);
                        ReportCrime(p, "act.good.surrender", null, true);
                        Jail(p, JailTime(d.Stars) / 2, s.Guard); return;
                    case "bribe":
                    {
                        if (s == null || s.View) return;
                        var cost = BribeCost(p);
                        if (!TakeCash(p, cost, "bribe")) { Msg(p, "You don't have " + Money(cost) + "."); return; }
                        d.Bribes++;
                        if (UnityEngine.Random.Range(0, 100) < BribeChance(p))
                        {
                            d.Stars = Math.Max(0, d.Stars - 2); if (d.Stars == 0) d.Bounty = 0;
                            var z = TopZoneOf(p); if (z != null) LR(p.userID).Ignored[z] = Now() + 600;
                            PathAdd(p, -3, "bribe"); s.Arrest = false;
                            Interface.CallHook("OnBcBribe", p, s.GuardId, cost, true);
                            Msg(p, s.Guard + " pockets the cash. \"I didn't see you. For ten minutes.\"");
                            stops.Remove(p.userID); CloseTop(p); LawHud(p);
                        }
                        else
                        {
                            Interface.CallHook("OnBcBribe", p, s.GuardId, cost, false);
                            Msg(p, s.Guard + ": \"Trying to bribe an officer? You're coming with me.\"");
                            ReportCrime(p, "act.law.bribe_attempt", null, true); s.Arrest = true; Refresh(p, "npc_permits");
                        }
                        return;
                    }
                }
                return;
            }
            if (Arg(a, 0) == "permit")
            {
                var pi = Permits().FirstOrDefault(x => x.Id == Arg(a, 2)); if (pi == null) return;
                if (s == null && !NearPermitNpc(p)) { Msg(p, "Buy permits from a guard or at the permit office (/permits works near one)."); return; }
                var block = PermitBlock(p, pi); var renew = Arg(a, 1) == "renew";
                Permit own; var has = d.Permits.TryGetValue(pi.Id, out own);
                if (renew && !has) renew = false;
                if (!renew && block != null) { Msg(p, pi.Name + ": " + block + "."); return; }
                if (renew && own.Expires - Now() > 3 * 86400) { Msg(p, "You can renew in the last 3 days."); return; }
                var price = PermitPrice(p, pi, renew && Now() - own.Expires < 7 * 86400);
                if (!TakeCash(p, price, pi.Name.ToLowerInvariant())) { Msg(p, "You need " + Money(price) + "."); return; }
                var start = has ? Math.Max(Now(), own.Expires) : Now();
                d.Permits[pi.Id] = new Permit { Bought = has ? own.Bought : Now(), Expires = start + pi.Days * 86400L };
                Interface.CallHook("OnBcPermitChanged", p, pi.Id, d.Permits[pi.Id].Expires);
                QuestEvent(p, "PERMIT", pi.Id, 1);
                Msg(p, pi.Name + (renew ? " renewed" : " bought") + " for " + Money(price) + ". Valid " + pi.Days + " days.");
                Refresh(p, "npc_permits");
            }
        }
        bool NearPermitNpc(BasePlayer p) { return npcLive.Values.Any(n => n.Body != null && (n.Def.Role == "guard" || NOpt(n.Def, "permits", "") == "true") && Dist(n.Body.transform.position, p.transform.position) < 6f) || IsAdmin(p); }
        int BribeCost(BasePlayer p) { return Math.Max(1, RuleInt(p, "guards.bribe.cost")) * Math.Max(1, D(p).Stars); }
        int BribeChance(BasePlayer p) { var d = D(p); return Mathf.Clamp(RuleInt(p, "guards.bribe.chance") + (d.Path < 0 ? 15 : d.Path > 0 ? -15 : 0) + (int)Effect(p.userID, "search.evade"), 5, 95); }
        void PayFines(BasePlayer p, bool online)
        {
            var d = D(p); var due = FinesDue(d);
            if (due <= 0) { Msg(p, "No open fines."); return; }
            if (!TakeCash(p, due, "fines")) { Msg(p, "Fines are " + Money(due) + ". You have " + Money(d.Cash) + "."); return; }
            foreach (var c in d.Crimes) c.Paid = true;
            d.ExtraFine = 0; d.FinesPaid += due;
            if (d.Stars <= cfg.FineClearsMaxStars) { d.Stars = 0; d.Bounty = 0; }
            ReportCrime(p, "act.good.pay_fine", null, true);
            Msg(p, "Paid " + Money(due) + " in fines." + (d.Stars == 0 ? " Your record is clear of stars." : ""));
            LawHud(p); HudDirty(p); Refresh(p, "rap_sheet");
        }

        // ---------- jail
        long JailTime(int stars) { return Math.Max(cfg.JailMinSeconds, stars * cfg.JailSecondsPerStar); }
        bool IsJailed(ulong id) { PData d; return pf.P.TryGetValue(id, out d) && d.JailUntil > Now(); }
        void Jail(BasePlayer p, long seconds, string by)
        {
            var d = D(p);
            foreach (var it in AllItems(p).ToList()) if (cfg.Contraband.Contains(it.info.shortname) || cfg.Lockpicks.Contains(it.info.shortname)) { Log("confiscate", p.displayName + ": " + it.info.shortname); it.RemoveFromContainer(); it.Remove(); }
            d.JailUntil = Now() + Math.Max(30, seconds); d.Arrests++;
            d.Stars = 0; d.Bounty = 0; d.ExtraFine = 0; foreach (var c in d.Crimes) c.Paid = true;
            Interface.CallHook("OnBcArrested", p, (int)seconds, by);
            Log("law", p.displayName + " jailed for " + Dur(seconds) + " by " + by);
            var spot = JailSpot();
            NextTick(() => { if (p != null && p.IsConnected) { if (spot.HasValue) Teleport(p, spot.Value); else Msg(p, "(No jail cells are marked yet: an admin uses /npc jail add.)"); } });
            Msg(p, "You are in jail for " + Dur(seconds) + ". Clean up (props in the jail) to get out sooner.");
            LawHud(p); HudDirty(p);
        }
        Vector3? JailSpot()
        {
            if (npcData.JailSpots.Count == 0) return null;
            var s = npcData.JailSpots[UnityEngine.Random.Range(0, npcData.JailSpots.Count)]; return new Vector3(s[0], s[1], s[2]);
        }
        void Release(BasePlayer p)
        {
            var d = D(p); d.JailUntil = 0;
            if (npcData.JailRelease != null && npcData.JailRelease.Length == 3) Teleport(p, new Vector3(npcData.JailRelease[0], npcData.JailRelease[1], npcData.JailRelease[2]));
            Interface.CallHook("OnBcReleased", p);
            Msg(p, "Time served. You're free to go."); LawHud(p); HudDirty(p);
        }
        void LawPropDone(BasePlayer p, PropDef def)
        {
            if (!IsJailed(p.userID) || !(def.Actions.Contains("hold") || def.Verb == "CLEAN")) return;
            var d = D(p); d.JailUntil -= cfg.JailChoreSeconds; Msg(p, "Chore done: -" + cfg.JailChoreSeconds + " s. " + Dur(Math.Max(0, d.JailUntil - Now())) + " left.");
            if (d.JailUntil <= Now()) Release(p);
        }
        void LawZoneEntered(BasePlayer p, ZoneDef z) { LR(p.userID).Inside.Add(z.Id); }
        void LawZoneLeft(BasePlayer p, ZoneDef z)
        {
            LR(p.userID).Inside.Remove(z.Id);
            if (z.Preset == "jail" && IsJailed(p.userID))
            {
                var spot = JailSpot();
                if (spot.HasValue && Dist(p.transform.position, spot.Value) > 2f) { D(p).JailUntil = 0; ReportCrime(p, "act.law.jail_escape", null, true); Msg(p, "<color=#ef4444>Jail break!</color> Every guard is looking for you."); }
            }
        }
        int ClearAllWanted()
        {
            int n = 0; foreach (var kv in pf.P) { var d = kv.Value; if (d.Stars > 0 || d.Bounty > 0 || FinesDue(d) > 0) n++; d.Stars = 0; d.Bounty = 0; d.ExtraFine = 0; foreach (var c in d.Crimes) c.Paid = true; }
            foreach (var p in BasePlayer.activePlayerList) { LawHud(p); HudDirty(p); }
            return n;
        }

        // ---------- player officers
        void CmdArrest(BasePlayer p, string[] a)
        {
            if (!permission.UserHasPermission(p.UserIDString, PermGuard) || !OnDuty(p)) { Msg(p, "On-duty guards only (/duty)."); return; }
            var t = FindOnline(Rest(a, 0)); if (t == null) { Msg(p, "Type /arrest <name>."); return; }
            if (Dist(t.transform.position, p.transform.position) > 5f) { Msg(p, "Get within 5 m."); return; }
            if (D(t).Stars < 1) { Msg(p, t.displayName + " isn't wanted."); return; }
            var stars = D(t).Stars;
            StartStop(t, "Officer " + p.displayName, "", true, p);
            GiveCash(p, cfg.OfficerPayPerStar * stars, "arrest"); Msg(p, "You stopped " + t.displayName + ". +" + Money(cfg.OfficerPayPerStar * stars) + ".");
        }

        void LawReady(BasePlayer p)
        {
            var d = D(p);
            if (d.FledStop && !IsJailed(p.userID)) { d.FledStop = false; d.Stars = Math.Min(cfg.MaxStars, d.Stars + 1); Msg(p, "You left during a guard stop: +1 wanted star."); }
            foreach (var kv in d.Permits) if (kv.Value.Expires > Now() && kv.Value.Expires - Now() < 86400) Msg(p, "Your " + kv.Key + " permit expires in " + Dur(kv.Value.Expires - Now()) + ". Renew it at a guard.");
            LR(p.userID).SeenAt = Time.realtimeSinceStartup;
            if (IsJailed(p.userID)) { var spot = JailSpot(); if (spot.HasValue && Dist(p.transform.position, spot.Value) > 30f) Teleport(p, spot.Value); }
            LawHud(p);
        }
        void LawRespawned(BasePlayer p)
        {
            if (IsJailed(p.userID)) { var spot = JailSpot(); if (spot.HasValue) timer.Once(0.5f, () => { if (p != null && p.IsConnected) Teleport(p, spot.Value); }); }
            else if (D(p).JailPending > 0) { var s = D(p).JailPending; D(p).JailPending = 0; Jail(p, s, "the guards"); }
        }
        void LawLeft(BasePlayer p)
        {
            Stop s; if (stops.TryGetValue(p.userID, out s) && !s.View) D(p).FledStop = true;
            stops.Remove(p.userID); onDuty.Remove(p.userID); alertsFor.Remove(p.userID);
        }

        // ---------- hooks (called from the shared handlers)
        void LawDamage(BaseCombatEntity ent, HitInfo info)
        {
            var att = info?.InitiatorPlayer; if (att == null || !Real(att)) return;
            var victim = ent as BasePlayer;
            if (victim != null)
            {
                if (victim == att) return;
                if (Real(victim))
                {
                    combatAt[victim.userID] = Time.realtimeSinceStartup; combatAt[att.userID] = Time.realtimeSinceStartup;
                    ZoneState vs; var min = RuleInt(att, "criminals.unprotected.min"); if (min > 0 && zstate.TryGetValue(att.userID, out vs)) vs.UnprotectedUntil = Now() + min * 60;
                    if (D(victim).Stars > 0 && (OnDuty(att) || D(att).Stars == 0)) return;   // hitting a wanted player is not a crime
                    var w = info.Weapon; var key = w is BaseProjectile ? "act.violence.shoot_player" : w is BaseMelee ? "act.violence.melee_hit" : "act.violence.punch";
                    ReportCrime(att, key, victim); return;
                }
                NpcRt n; if (npcByNet.TryGetValue(victim.net.ID.Value, out n)) { if (n.Def.Role == "guard") { ReportCrime(att, "act.law.assault_guard", victim, true); GuardsHostile(att, 120f); } else NpcHurtBy(n, att); }
                return;
            }
            if (ent.OwnerID == 0 || ent.OwnerID == att.userID || SameTeam(ent.OwnerID, att.userID)) return;
            if (ent is global::Door) ReportCrime(att, "act.property.damage_door", ent);
            else if (ent is BuildingBlock) ReportCrime(att, "act.property.damage_wall", ent);
        }
        static bool SameTeam(ulong a, ulong b) { var t = RelationshipManager.ServerInstance?.FindPlayersTeam(a); return t != null && t.members.Contains(b); }
        void LawPlayerDeath(BasePlayer victim, HitInfo info)
        {
            if (!Real(victim)) return;
            var killer = info?.InitiatorPlayer; var vd = D(victim);
            if (IsJailed(victim.userID)) return;
            if (killer != null && Real(killer) && killer != victim)
            {
                QuestEvent(killer, "KILL", "player", 1);
                if (vd.Stars > 0 && !SameTeam(killer.userID, victim.userID))
                {
                    var lr = LR(killer.userID); long last;
                    if (vd.Bounty > 0 && !(lr.BountyPair.TryGetValue(victim.userID, out last) && Now() - last < cfg.BountyPairMinutes * 60))
                    { lr.BountyPair[victim.userID] = Now(); GiveCash(killer, vd.Bounty, "bounty"); Msg(killer, "Bounty collected on " + victim.displayName + ": " + Money(vd.Bounty) + "."); }
                    ReportCrime(killer, "act.good.kill_wanted", victim, true);
                    vd.Stars = Math.Max(0, vd.Stars - 2); vd.Bounty = 0; LawHud(victim);
                    return;
                }
                var held = victim.GetActiveItem();
                if (victim.IsWounded()) ReportCrime(killer, "act.violence.kill_downed", victim);
                else if (held == null || !(IsGun(held.info.shortname) || IsMelee(held))) ReportCrime(killer, "act.violence.kill_unarmed", victim);
                else ReportCrime(killer, "act.violence.murder", victim);
                return;
            }
            // killed by a guard while badly wanted: wake up in jail
            if (info?.Initiator is BasePlayer && npcByNet.ContainsKey(((BasePlayer)info.Initiator).net.ID.Value) && vd.Stars >= cfg.JailStars) vd.JailPending = (int)JailTime(vd.Stars);
        }
        void LawEntityDeath(BaseCombatEntity ent, HitInfo info)
        {
            var att = info?.InitiatorPlayer; if (att == null || !Real(att)) return;
            var bp = ent as BasePlayer; NpcRt n;
            if (bp != null && bp.net != null && npcByNet.TryGetValue(bp.net.ID.Value, out n)) { ReportCrime(att, n.Def.Role == "guard" ? "act.law.kill_guard" : "act.violence.kill_civilian_npc", ent, n.Def.Role == "guard"); QuestEvent(att, "KILL", n.Def.Id, 1); return; }
            if (!(ent is BasePlayer) && ent.OwnerID != 0 && ent.OwnerID != att.userID && !SameTeam(ent.OwnerID, att.userID) && !(ent is BuildingBlock)) ReportCrime(att, "act.property.destroy_deployable", ent);
            if (ent is BaseNpc || ent is BaseAnimalNPC || (bp != null && bp.IsNpc)) QuestEvent(att, "KILL", ent.ShortPrefabName, 1);
        }
        void LawActiveItem(BasePlayer p, Item item)
        {
            if (item == null || !Real(p) || OnDuty(p)) return;
            var sn = item.info.shortname;
            if (IsGun(sn))
            {
                if (cfg.Pistols.Contains(sn)) { if (!GunLegal(p, sn)) ReportCrime(p, "act.weapons.draw_firearm"); }
                else if (!GunLegal(p, sn)) ReportCrime(p, "act.weapons.hold_rifle");
                else ReportCrime(p, "act.weapons.draw_firearm");
            }
            else if (IsMelee(item)) ReportCrime(p, "act.weapons.draw_melee");
        }
        object LawLoot(BasePlayer p, BaseEntity box)
        {
            if (p == null || box == null || !Real(p)) return null;
            if (ZoneLootBlocked(p, box)) { Msg(p, "Locked."); return false; }
            NpcRt n;
            if (box is LootableCorpse)
            {
                var c = (LootableCorpse)box;
                if (npcCorpses.Contains(box.net.ID.Value)) return null;
                if (c.playerSteamID != 0 && c.playerSteamID != p.userID && c.playerSteamID > 76561197960265728UL && !SameTeam(c.playerSteamID, p.userID)) ReportCrime(p, "act.property.loot_body", box);
                return null;
            }
            if (box is DroppedItemContainer) { var c = (DroppedItemContainer)box; if (c.playerSteamID != 0 && c.playerSteamID != p.userID && !SameTeam(c.playerSteamID, p.userID)) ReportCrime(p, "act.property.loot_body", box); return null; }
            if (box is StorageContainer && box.OwnerID != 0 && box.OwnerID != p.userID && !SameTeam(box.OwnerID, p.userID))
            {
                var z = ZonesAt(box.transform.position).FirstOrDefault(x => x.AptId != 0); Apt a = null;
                if (z == null || !apsData.Apts.TryGetValue(z.AptId, out a) || !CanEnter(a, p.userID)) ReportCrime(p, "act.property.steal_box", box);
            }
            return null;
        }
        object CanLootPlayer(BasePlayer target, BasePlayer looter)
        {
            if (looter == null || target == null || !Real(looter) || target == looter) return null;
            if (target.IsSleeping() && !SameTeam(target.userID, looter.userID)) ReportCrime(looter, "act.property.rob_sleeper", target);
            return null;
        }
        void OnWeaponFired(BaseProjectile proj, BasePlayer p, ItemModProjectile mod, ProtoBuf.ProjectileShoot shot)
        {
            if (!Real(p) || OnDuty(p)) return;
            var it = proj?.GetItem(); if (it == null) return;
            if (!GunLegal(p, it.info.shortname)) ReportCrime(p, "act.weapons.fire_unlicensed"); else ReportCrime(p, "act.weapons.fire");
        }
        void OnExplosiveThrown(BasePlayer p, BaseEntity e, ThrownWeapon w)
        {
            if (!Real(p)) return;
            if (!IsAdmin(p) && RuleOf(p, "explosives.in.hand") == "false") { NextTick(() => { if (e != null && !e.IsDestroyed) e.Kill(); }); Msg(p, "No explosives here."); return; }
            ReportCrime(p, "act.weapons.throw_explosive");
        }
        void OnRocketLaunched(BasePlayer p, BaseEntity e) { if (Real(p)) ReportCrime(p, "act.weapons.launch_rocket"); }
        void OnPlayerWound(BasePlayer p, HitInfo info) { var k = info?.InitiatorPlayer; if (k != null && Real(k) && k != p && Real(p) && D(p).Stars == 0) ReportCrime(k, "act.violence.down_player", p); }
        void OnPlayerRevive(BasePlayer reviver, BasePlayer target) { if (Real(reviver) && reviver != target) ReportCrime(reviver, "act.good.revive_player", target, true); }
        void OnItemCraftFinished(ItemCraftTask task, Item item, ItemCrafter crafter)
        {
            var p = crafter?.owner; if (p == null || item == null || !Real(p)) return;
            QuestEvent(p, "CRAFT", item.info.shortname, item.amount); ProfCraft(p, item);
            var sn = item.info.shortname; if (sn.StartsWith("explosive.") || sn.StartsWith("grenade.") || sn.StartsWith("ammo.rocket")) ReportCrime(p, "act.contraband.craft_explosive");
        }
