        // Professions: REP and inmate level, jobs and wages, 9 skill trees, parole, rap sheet, Most Wanted, Warden's Office.
        public class RapRank { public double Value; public int Cost = 1, MinLevel; }
        public class RapSkill
        {
            public string Id, Name, Description = "", Icon = "", Profession = "", Effect = "none";
            public int Tier = 1, Col; public double JobBonus = 1.5;
            public List<RapRank> Ranks = new List<RapRank>(); public List<string> Requires = new List<string>();
            public bool Enabled = true, Visible = true, Vip;
        }
        public class RapTree { public string Id, Name, Kind = "", Crew = "", Note = "", Icon = ""; public int MaxPoints = 40, OpenLevel = 1; public bool Enabled = true; public List<RapSkill> Skills = new List<RapSkill>(); public List<RapSkill> Parole = new List<RapSkill>(); }
        class JobDef { public string Id = "", Name = "", Kind = "", Desc = "", PathReq = "any", MainEffect = ""; public bool Enabled = true; public int MinLevel = 1, PayBase = 40, PayPerLevel = 5; public List<string> Perks = new List<string>(); }
        class ProfCfg
        {
            public Dictionary<string, double> Num = new Dictionary<string, double>();
            public Dictionary<string, bool> Toggles = new Dictionary<string, bool>();
            public Dictionary<string, int> Rep = new Dictionary<string, int>();
        }
        class ProfFile { public ProfCfg Cfg = new ProfCfg(); public List<RapTree> Trees = new List<RapTree>(); public List<JobDef> Jobs = new List<JobDef>(); }
        ProfCfg profCfg; List<RapTree> trees = new List<RapTree>(); List<JobDef> jobs = new List<JobDef>();
        readonly Dictionary<string, RapSkill> skillById = new Dictionary<string, RapSkill>();
        readonly Dictionary<string, RapTree> treeOfSkill = new Dictionary<string, RapTree>();
        static readonly Dictionary<string, double[]> NumRange = new Dictionary<string, double[]>
        {
            ["rep_base"] = new double[] { 120, 1, 100000 }, ["rep_exp"] = new double[] { 1.34, 1, 3 }, ["max_level"] = new double[] { 60, 1, 200 }, ["points_per_level"] = new double[] { 1, 0, 10 }, ["bonus_every"] = new double[] { 10, 0, 100 },
            ["job_max"] = new double[] { 40, 1, 200 }, ["job_base"] = new double[] { 120, 1, 100000 }, ["job_exp"] = new double[] { 1.34, 1, 3 }, ["pay_every"] = new double[] { 30, 5, 240 }, ["switch_cd"] = new double[] { 120, 0, 20160 },
            ["max_paroles"] = new double[] { 5, 0, 20 }, ["parole_bonus"] = new double[] { 0.10, 0, 1 }, ["parole_chance"] = new double[] { 80, 1, 100 }, ["clean_scrap"] = new double[] { 250, 0, 100000 }, ["plan_slots"] = new double[] { 3, 0, 6 },
        };
        static readonly string[] ToggleKeys = { "levelup_popup", "rep_kills", "hud_stars", "open_by_cmd", "job_bench", "pay_offline", "favours", "stars_block", "board" };
        static readonly Dictionary<string, string> SourceTree = new Dictionary<string, string> { ["gather"] = "quarry", ["craft"] = "shop", ["kill.player"] = "yard", ["kill.npc"] = "yard", ["search"] = "contraband" };
        double PN(string k) { double v; return profCfg.Num.TryGetValue(k, out v) ? v : NumRange[k][0]; }
        bool PT(string k) { bool v; return profCfg.Toggles.TryGetValue(k, out v) && v; }

        void ProfInit()
        {
            Route("rap", CmdRap); Route("skills", (p, a) => { var d = D(p); if (d.LastTree == "") d.LastTree = TreeForJob(d.Job); Open(p, "prof_skills"); });
            Route("parole", (p, a) => { var d = D(p); var ready = trees.FirstOrDefault(t => TreeSpent(d, t) >= t.MaxPoints); if (ready != null) d.LastTree = ready.Id; Open(p, "prof_parole"); });
            Route("jobs", (p, a) => Open(p, "prof_jobs")); Route("prof", CmdProf);
            Route("wanted", CmdWanted); Route("profadmin", CmdProfAdmin, true);
            Route("rankup", (p, a) => Popup(p, "prof_levelup", 4f), true);   // admin preview of the popup
            Fill("rap_sheet", FillRap); Fill("prof_jobs", FillJobs); Fill("prof_skills", FillSkills); Fill("prof_parole", FillParole);
            Fill("most_wanted", FillMostWanted); Fill("prof_admin", FillProfAdmin); Fill("prof_levelup", FillLevelUp);
            ProfLoad();
        }
        void ProfLoad()
        {
            var f = DataExists("professions") ? Load<ProfFile>("professions") : new ProfFile();
            if (f.Trees.Count == 0) f.Trees = RapDefaults();
            if (f.Jobs.Count == 0) f.Jobs = JobPresets();
            foreach (var kv in NumRange) if (!f.Cfg.Num.ContainsKey(kv.Key)) f.Cfg.Num[kv.Key] = kv.Value[0];
            foreach (var k in ToggleKeys) if (!f.Cfg.Toggles.ContainsKey(k)) f.Cfg.Toggles[k] = !(k == "open_by_cmd" || k == "job_bench" || k == "pay_offline");
            var rep = new Dictionary<string, int> { ["gather"] = 2, ["gather.bonus"] = 10, ["pickup"] = 1, ["craft"] = 1, ["search"] = 15, ["kill.player"] = 40, ["kill.npc"] = 20 };
            foreach (var kv in rep) if (!f.Cfg.Rep.ContainsKey(kv.Key)) f.Cfg.Rep[kv.Key] = kv.Value;
            profCfg = f.Cfg; trees = f.Trees; jobs = f.Jobs;
            skillById.Clear(); treeOfSkill.Clear();
            foreach (var t in trees) foreach (var s in t.Skills.Concat(t.Parole)) { skillById[s.Id] = s; treeOfSkill[s.Id] = t; }
            ProfSave(true);
        }
        void ProfSave(bool force) { Save("professions", new ProfFile { Cfg = profCfg, Trees = trees, Jobs = jobs }); }
        List<JobDef> JobPresets()
        {
            Func<string, string, string, string, int, string, string, JobDef> J = (id, name, kind, desc, pay, path, fx) => new JobDef { Id = id, Name = name, Kind = kind, Desc = desc, PayBase = pay, PathReq = path, MainEffect = fx };
            var l = new List<JobDef>
            {
                J("miner", "Miner", "GATHERING", "Breaks rock for stone, metal and sulfur.", 45, "any", "gather.ore"),
                J("logger", "Logger", "GATHERING", "Fells trees and keeps the city in wood.", 40, "any", "gather.wood"),
                J("skinner", "Skinner", "HUNTING", "Hunts animals for meat, leather and bone.", 40, "any", "gather.hide"),
                J("weaponsmith", "Weaponsmith", "CRAFTING", "Forges blades and builds guns.", 60, "notcrooked", "craft.refund"),
                J("tailor", "Tailor", "CRAFTING", "Sews clothing and armour.", 50, "any", "craft.refund"),
                J("electrician", "Electrician", "POWER", "Wires power, parts and batteries.", 55, "any", "craft.refund"),
                J("mechanic", "Mechanic", "VEHICLES", "Builds engine parts and fixes vehicles.", 55, "any", "vehicle.repair"),
            };
            return l;
        }

        // ---------- REP curve
        long RepFor(int level) { if (level <= 1) return 0; var b = PN("rep_base"); var e = PN("rep_exp"); return (long)Math.Round(b * (Math.Pow(level + 1, e) - Math.Pow(2, e))); }
        long JobXpFor(int level) { if (level <= 1) return 0; var b = PN("job_base"); var e = PN("job_exp"); return (long)Math.Round(b * (Math.Pow(level + 1, e) - Math.Pow(2, e))); }
        int LevelOfRep(long rep) { int max = (int)PN("max_level"), l = 1; while (l < max && rep >= RepFor(l + 1)) l++; return l; }
        class LvInfo { public int Level; public long Into, Need; public bool Max; }
        LvInfo LevelInfo(ulong id)
        {
            var d = D(id); var l = Math.Max(d.Level, LevelOfRep(d.Rep)); var max = (int)PN("max_level"); if (l > max) l = max;
            if (l >= max) return new LvInfo { Level = l, Max = true };
            return new LvInfo { Level = l, Into = Math.Max(0, d.Rep - RepFor(l)), Need = RepFor(l + 1) - RepFor(l) };
        }
        int JobLevelOf(PData d, string job) { long xp; d.JobXp.TryGetValue(job ?? "", out xp); int max = (int)PN("job_max"), l = 1; while (l < max && xp >= JobXpFor(l + 1)) l++; return l; }
        int JobLevel(ulong id) { var d = D(id); return d.Job == "" ? 0 : JobLevelOf(d, d.Job); }
        string JobName(string id) { var j = jobs.FirstOrDefault(x => x.Id == id); return j != null ? j.Name : id; }
        int PointsTotal(PData d) { var l = Math.Max(d.Level, 1); var every = (int)PN("bonus_every"); return (l - 1) * (int)PN("points_per_level") + (every > 0 ? l / every : 0) + d.BonusPoints; }
        int PointsSpent(PData d) { int s = 0; foreach (var kv in d.Ranks) { RapSkill sk; if (skillById.TryGetValue(kv.Key, out sk)) for (int i = 0; i < kv.Value && i < sk.Ranks.Count; i++) s += RankCost(d, sk, i); } return s; }
        int FreePoints(ulong id) { var d = D(id); return Math.Max(0, PointsTotal(d) - PointsSpent(d)); }
        int RankCost(PData d, RapSkill s, int i) { var c = s.Ranks[i].Cost; if (c >= 2 && s.Profession != "" && string.Equals(s.Profession, d.Job, StringComparison.OrdinalIgnoreCase)) c--; return Math.Max(1, c); }
        int SkillRank(ulong id, string skill) { int r; return D(id).Ranks.TryGetValue(skill, out r) ? r : 0; }
        int TreeSpent(PData d, RapTree t) { int s = 0; foreach (var sk in t.Skills) { int r; if (d.Ranks.TryGetValue(sk.Id, out r)) for (int i = 0; i < r && i < sk.Ranks.Count; i++) s += RankCost(d, sk, i); } return s; }

        void AddRep(BasePlayer p, long n, string source)
        {
            if (p == null || n == 0) return;
            var d = D(p);
            if (n > 0 && (source == "gather" || source == "craft" || source.StartsWith("kill") || source == "search"))
            {
                string tree; int marks = 0; if (SourceTree.TryGetValue(source, out tree)) d.Parole.TryGetValue(tree, out marks);
                n = (long)Math.Round(n * (1 + Effect(p.userID, "rep.bonus") / 100.0 + marks * PN("parole_bonus")));
            }
            var floor = RepFor(d.Level);
            d.Rep = Math.Max(floor, d.Rep + n);
            var nl = LevelOfRep(d.Rep);
            if (nl > d.Level)
            {
                var gained = nl - d.Level; d.Level = nl;
                Interface.CallHook("OnBcLevelUp", p, nl, FreePoints(p.userID));
                if (PT("levelup_popup")) Popup(p, "prof_levelup", 4f);
                Msg(p, "<color=#f5c518>LEVEL " + nl + "!</color> " + FreePoints(p.userID) + " skill point(s) free: /skills");
                QuestEvent(p, "LEVEL", nl.ToString(), 1);
            }
            HudDirty(p);
        }
        void FillLevelUp(BasePlayer p, View v)
        {
            var d = D(p); v.Text("g0za0l", d.Level).Text("j791q5", "LEVEL " + d.Level);
            var f = FreePoints(p.userID); v.Text("2630bx", "+" + f + " skill point" + (f == 1 ? "" : "s") + " free   -   /skills to spend");
        }

        // ---------- effects: skill ranks + parole ranks + job perks
        double Effect(ulong id, string key)
        {
            PData d; if (!pf.P.TryGetValue(id, out d)) return 0;
            double v = 0;
            foreach (var kv in d.Ranks) { RapSkill s; if (kv.Value > 0 && skillById.TryGetValue(kv.Key, out s) && s.Effect == key) { var val = s.Ranks[Math.Min(kv.Value, s.Ranks.Count) - 1].Value; if (s.Profession != "" && string.Equals(s.Profession, d.Job, StringComparison.OrdinalIgnoreCase)) val *= s.JobBonus; v += val; } }
            foreach (var kv in d.ParoleRanks) { RapSkill s; if (kv.Value > 0 && skillById.TryGetValue(kv.Key, out s) && s.Effect == key) v += s.Ranks[Math.Min(kv.Value, s.Ranks.Count) - 1].Value; }
            if (d.Job != "") { var j = jobs.FirstOrDefault(x => x.Id == d.Job); if (j != null && j.MainEffect == key) v += 5 * (JobLevelOf(d, d.Job) / 5); }
            return v;
        }

        // ---------- job XP and wages
        void JobXp(BasePlayer p, string job, long xp)
        {
            var d = D(p); if (d.Job != job || xp <= 0) return;
            xp = (long)Math.Round(xp * (1 + Effect(p.userID, "job.bonus") / 100.0));
            var before = JobLevelOf(d, job); long cur; d.JobXp.TryGetValue(job, out cur); d.JobXp[job] = cur + xp; d.LastJobXpAt = Now();
            var after = JobLevelOf(d, job);
            if (after > before) { Msg(p, JobName(job) + " level " + after + "!" + (after % 5 == 0 ? " New perk: +5% " + (jobs.First(x => x.Id == job).MainEffect) + "." : "")); HudDirty(p); }
        }
        void ProfTick60()
        {
            var every = (int)PN("pay_every");
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (!Real(p)) continue; var d = D(p); if (d.Job == "") continue;
                if (PT("stars_block") && (d.Stars >= 3 || IsJailed(p.userID))) continue;
                if (Now() - d.LastJobXpAt > 600) continue;   // no work, no clock
                d.PayBank++;
                if (d.PayBank >= every)
                {
                    d.PayBank = 0; var j = jobs.FirstOrDefault(x => x.Id == d.Job); if (j == null) continue;
                    var pay = j.PayBase + j.PayPerLevel * JobLevelOf(d, d.Job);
                    GiveCash(p, pay, "wage"); Interface.CallHook("OnBcJobPaid", p, d.Job, pay);
                    Msg(p, "Wage: " + Money(pay) + " for " + j.Name + " work.");
                }
            }
        }
        static readonly HashSet<string> OreItems = new HashSet<string> { "stones", "metal.ore", "sulfur.ore", "hq.metal.ore" }, HideItems = new HashSet<string> { "leather", "bone.fragments", "fat.animal", "cloth" };
        static readonly HashSet<string> MechParts = new HashSet<string> { "carburetor1", "carburetor2", "carburetor3", "piston1", "piston2", "piston3", "crankshaft1", "crankshaft2", "crankshaft3", "sparkplug1", "sparkplug2", "sparkplug3", "valve1", "valve2", "valve3" };
        object OnDispenserGather(ResourceDispenser disp, BaseEntity ent, Item item)
        {
            var p = ent as BasePlayer; if (p == null || item == null || !Real(p)) return null;
            if (!IsAdmin(p) && RuleOf(p, "gathering") == "false") { Msg(p, "No gathering here."); return true; }
            var sn = item.info.shortname; var d = D(p);
            string kind = sn == "wood" ? "wood" : OreItems.Contains(sn) ? "ore" : (HideItems.Contains(sn) || sn.EndsWith(".raw")) ? "hide" : "";
            var bonus = Effect(p.userID, "gather.all") + (kind != "" ? Effect(p.userID, "gather." + kind) : 0);
            if (bonus > 0) item.amount = Mathf.Max(1, Mathf.RoundToInt(item.amount * (1f + (float)bonus / 100f)));
            if (kind == "ore" && sn != "stones" && UnityEngine.Random.Range(0f, 100f) < Effect(p.userID, "smelt.ore"))
            { var smelted = sn == "metal.ore" ? "metal.fragments" : sn == "sulfur.ore" ? "sulfur" : "metal.refined"; Give(p, smelted, Mathf.Max(1, item.amount / (sn == "hq.metal.ore" ? 2 : 1))); item.amount = Mathf.Max(1, item.amount / 3); }
            if (UnityEngine.Random.Range(0f, 100f) < Effect(p.userID, "scrap.chance")) Give(p, "scrap", 1);
            if (item.amount > 0) AddRep(p, profCfg.Rep["gather"], "gather");
            if (kind == "wood") JobXp(p, "logger", 2); else if (kind == "ore") JobXp(p, "miner", 2); else if (kind == "hide") JobXp(p, "skinner", 2);
            QuestEvent(p, "GATHER", sn, item.amount);
            return null;
        }
        void OnDispenserBonus(ResourceDispenser disp, BasePlayer p, Item item)
        {
            if (p == null || item == null || !Real(p)) return;
            var b = Effect(p.userID, "gather.finish"); if (b > 0) item.amount = Mathf.RoundToInt(item.amount * (1f + (float)b / 100f));
            AddRep(p, profCfg.Rep["gather.bonus"], "gather");
            var sn = item.info.shortname; if (sn == "wood") JobXp(p, "logger", 10); else if (OreItems.Contains(sn)) JobXp(p, "miner", 10); else JobXp(p, "skinner", 10);
            QuestEvent(p, "GATHER", sn, item.amount);
        }
        object OnCollectiblePickup(CollectibleEntity c, BasePlayer p)
        {
            if (p == null || !Real(p)) return null;
            if (!IsAdmin(p) && RuleOf(p, "gathering") == "false") { Msg(p, "No gathering here."); return true; }
            AddRep(p, profCfg.Rep["pickup"], "pickup");
            if (c != null && c.itemList != null) foreach (var it in c.itemList) if (it?.itemDef != null) QuestEvent(p, "GATHER", it.itemDef.shortname, (int)it.amount);
            return null;
        }
        void ProfCraft(BasePlayer p, Item item)
        {
            var cat = item.info.category; var sn = item.info.shortname;
            AddRep(p, profCfg.Rep["craft"] * Math.Max(1, item.amount), "craft");
            if (cat == ItemCategory.Weapon || cat == ItemCategory.Ammunition) JobXp(p, "weaponsmith", 5);
            else if (cat == ItemCategory.Attire) JobXp(p, "tailor", 4);
            else if (cat == ItemCategory.Electrical) JobXp(p, "electrician", 5);
            if (MechParts.Contains(sn)) JobXp(p, "mechanic", 6);
            if (UnityEngine.Random.Range(0f, 100f) < Effect(p.userID, "craft.refund") / 2) { Give(p, sn, 1); Msg(p, "Skilled hands: you made one extra " + item.info.displayName.english + "."); }
        }
        object OnHammerHit(BasePlayer p, HitInfo info)
        {
            var ent = info?.HitEntity; if (p == null || ent == null) return null;
            if (ent is BaseVehicle || ent.GetParentEntity() is BaseVehicle || ent is BaseVehicleModule) JobXp(p, "mechanic", 2);
            return BuildHammer(p, info);
        }
        // damage effects, after zones allowed the hit
        void ProfDamage(BaseCombatEntity ent, HitInfo info)
        {
            var att = info?.InitiatorPlayer; float mul = 1f;
            if (att != null && Real(att))
            {
                var w = info.Weapon; var key = w is BaseProjectile ? "damage.gun" : w is BaseMelee ? "damage.melee" : info.damageTypes.Has(Rust.DamageType.Explosion) ? "damage.explosive" : null;
                if (key != null) mul *= 1f + (float)Effect(att.userID, key) / 100f;
            }
            var vic = ent as BasePlayer; if (vic != null && Real(vic)) mul *= Mathf.Max(0.2f, 1f - (float)Effect(vic.userID, "damage.taken") / 100f);
            if (Mathf.Abs(mul - 1f) > 0.001f) info.damageTypes.ScaleAll(mul);
        }

        // ---------- /jobs
        string JobBlock(BasePlayer p, JobDef j)
        {
            var d = D(p);
            if (!j.Enabled) return "Closed";
            if (LevelInfo(p.userID).Level < j.MinLevel) return "Level " + j.MinLevel + " needed";
            if (j.PathReq == "lawful" && d.Path < 0 || j.PathReq == "notcrooked" && d.Path < 0) return "Not for crooked inmates";
            if (j.PathReq == "crooked" && d.Path >= 0 || j.PathReq == "notlawful" && d.Path > 0) return "Crooked inmates only";
            if (PT("stars_block") && (d.Stars >= 3 || IsJailed(p.userID))) return "Lose your stars first";
            var cd = SwitchLeft(d); if (cd > 0) return "Switch in " + Dur(cd);
            return null;
        }
        long SwitchLeft(PData d) { return d.HadJob ? d.JobSince + (long)PN("switch_cd") * 60 - Now() : 0; }
        void CmdProf(BasePlayer p, string[] a)
        {
            var d = D(p);
            switch (Arg(a, 0))
            {
                case "take":
                {
                    var j = jobs.FirstOrDefault(x => x.Id == Arg(a, 1)); if (j == null) return;
                    if (d.Job == j.Id) { Msg(p, "That's already your job."); return; }
                    var block = JobBlock(p, j); if (block != null) { Msg(p, j.Name + ": " + block + "."); return; }
                    if (!PT("open_by_cmd") && !IsAdmin(p) && !npcLive.Values.Any(n => n.Body != null && n.Def.Role == "profession" && (NOpt(n.Def, "job", "") == "" || NOpt(n.Def, "job", "") == j.Id) && Dist(n.Body.transform.position, p.transform.position) < 5f))
                    { Msg(p, "Sign up at the job board (Foreman Rusty) or a " + j.Name + " NPC."); MarkNearestNpc(p, "profession"); return; }
                    d.Job = j.Id; d.JobSince = Now(); d.HadJob = true; d.PayBank = 0; d.LastJobXpAt = Now();
                    Msg(p, "You are now a " + j.Name + ". Work earns job XP and a wage every " + (int)PN("pay_every") + " min.");
                    QuestEvent(p, "JOB", j.Id, 1); HudDirty(p); break;
                }
                case "quit": if (d.Job == "") break; Msg(p, "You quit " + JobName(d.Job) + ". Job XP is kept."); d.Job = ""; d.JobSince = Now(); HudDirty(p); break;
                case "info":
                {
                    if (d.Job == "") { Msg(p, "No job yet. Pick one."); Open(p, "prof_jobs"); return; }
                    var l = JobLevelOf(d, d.Job); long xp; d.JobXp.TryGetValue(d.Job, out xp);
                    Msg(p, JobName(d.Job) + " level " + l + ": " + (xp - JobXpFor(l)) + " / " + (JobXpFor(l + 1) - JobXpFor(l)) + " XP. Pay in " + ((int)PN("pay_every") - d.PayBank) + " min of work. Perks: " + l / 5 + ".");
                    return;
                }
            }
            Open(p, "prof_jobs"); Refresh(p, "prof_jobs");
        }
        void FillJobs(BasePlayer p, View v)
        {
            var d = D(p);
            var cards = new[] {
                new[] { "s7xv76", "zzdial", "qmz53t", "oewacg", "gcjmon", "pvo3eg", "dmrfs4", "rdsrfd", "06yntw" }, new[] { "0jk4l0", "tq9hms", "9bvw4c", "zchgb6", "zpnn9j", "ft3ozh", "bb8ejf", "p032r4", "" },
                new[] { "1rp6p3", "hrsk8e", "tcy4n7", "7do11y", "meayrp", "kfox33", "itj3tk", "vpgwn8", "" }, new[] { "hc00y0", "ji7vpk", "fbexyc", "cmoodj", "st7z4z", "0nc8xq", "v0wlvg", "lhcpr3", "" },
                new[] { "5butbf", "ifnxja", "tz7cik", "ntyehw", "lkpwcm", "sv08e9", "ferw7v", "l1pw4i", "" }, new[] { "hlwria", "kdvnsl", "4krsln", "omz95a", "r8zoiv", "h1yrvu", "xfma3i", "51iqxf", "" },
                new[] { "owqzi4", "gf81lt", "1wf8a4", "7ff5cu", "iwgjs2", "b5dij7", "mwhvjz", "z7la0j", "" } };
            var bars = N("prof_jobs", "Job level fill"); var tracks = N("prof_jobs", "Job level track");
            // the current job always takes the first (big) card
            var list = jobs.Where(j => j.Enabled).OrderByDescending(j => j.Id == d.Job).ToList();
            var cur = d.Job != "" ? list.FirstOrDefault(j => j.Id == d.Job) : null;
            if (cur == null) list.Insert(0, null);
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i]; var j = i < list.Count ? list[i] : null;
                if (j == null) { if (i == 0) { v.Text(c[1], "NO JOB").Text(c[2], "UNEMPLOYED").Text(c[3], "Take a job: work pays a wage and levels unlock perks.").Text(c[4], "-").Text(c[5], "-").Text(c[6], "Pick a card on the right").Hidden(c[7]).Hidden(c[8]); } else v.Hidden(c[0]); continue; }
                var lvl = JobLevelOf(d, j.Id); long xp; d.JobXp.TryGetValue(j.Id, out xp); var mine = j.Id == d.Job;
                v.Text(c[1], Up(j.Name)).Text(c[2], j.Kind).Text(c[3], j.Desc).Text(c[4], Money(j.PayBase + j.PayPerLevel * lvl) + " / " + (int)PN("pay_every") + " min");
                v.Text(c[5], (xp > 0 || mine ? lvl : 0) + " / " + (int)PN("job_max"));
                v.Text(c[6], lvl >= PN("job_max") ? "All perks unlocked" : "Lvl " + ((lvl / 5 + 1) * 5) + ": +5% " + j.MainEffect.Replace("gather.", "").Replace("craft.refund", "free crafts").Replace("vehicle.repair", "cheaper repairs"));
                if (i < bars.Length) v.Bar(bars[i], lvl >= PN("job_max") ? 1 : (double)(xp - JobXpFor(lvl)) / Math.Max(1, JobXpFor(lvl + 1) - JobXpFor(lvl)));
                if (c[7] == "rdsrfd") { v.Command(c[7], "bcp.c quests job"); continue; }
                var block = mine ? null : JobBlock(p, j);
                if (mine) v.Text(c[7], "YOUR JOB").Command(c[7], "bcp.c prof info").Color(c[7], CGreen);
                else if (block != null) v.Text(c[7], Up(block)).Command(c[7], "bcp.c prof take " + j.Id).Color(c[7], "0.3 0.3 0.32 1");
                else v.Text(c[7], "TAKE JOB").Command(c[7], "bcp.c prof take " + j.Id);
            }
            v.Text("26f7np", "- Switch cooldown: " + Dur((long)PN("switch_cd") * 60) + ".");
            v.Text("73wm2p", d.Job == "" ? "No job, no pay" : "Pay day in " + ((int)PN("pay_every") - d.PayBank) + " min of work");
            var cd = SwitchLeft(d); v.Text("98k8cv", cd > 0 ? "Job switch cooldown  " + Dur(cd) : "You can switch jobs now");
            v.Hidden("83bh4p", d.Job == "");
        }

        // ---------- /skills
        string TreeForJob(string job)
        {
            foreach (var t in trees) if (t.Skills.Any(s => string.Equals(s.Profession, job, StringComparison.OrdinalIgnoreCase))) return t.Id;
            return trees.Count > 0 ? trees[0].Id : "";
        }
        string LearnBlock(BasePlayer p, RapSkill s, out int cost)
        {
            var d = D(p); var t = treeOfSkill[s.Id]; int r; d.Ranks.TryGetValue(s.Id, out r); cost = 0;
            if (!t.Enabled || !s.Enabled) return "Closed";
            if (r >= s.Ranks.Count) return "Maxed";
            cost = RankCost(d, s, r);
            var lvl = LevelInfo(p.userID).Level;
            if (lvl < t.OpenLevel) return "Tree opens at level " + t.OpenLevel;
            if (lvl < s.Ranks[r].MinLevel) return "Needs level " + s.Ranks[r].MinLevel;
            foreach (var req in s.Requires) { var x = req.Split(':'); int have; d.Ranks.TryGetValue(x[0], out have); if (have < int.Parse(x[1])) { RapSkill rs; return "Needs " + (skillById.TryGetValue(x[0], out rs) ? rs.Name : x[0]) + " " + x[1]; } }
            if (TreeSpent(d, t) + cost > t.MaxPoints) return "Tree is full";
            if (s.Vip && !IsVip(p)) return "VIP only";
            if (FreePoints(p.userID) < cost) return "Needs " + cost + " point" + (cost == 1 ? "" : "s");
            return null;
        }
        static string FxText(RapSkill s, double v)
        {
            var k = s.Effect; var n = v.ToString("0.#", CultureInfo.InvariantCulture);
            switch (k)
            {
                case "gather.wood": return "+" + n + "% wood"; case "gather.ore": return "+" + n + "% ore"; case "gather.hide": return "+" + n + "% hide"; case "gather.all": return "+" + n + "% all";
                case "gather.finish": return "+" + n + "% node"; case "scrap.chance": return "+" + n + "% scrap"; case "smelt.ore": return "+" + n + "% smelted"; case "rep.bonus": return "+" + n + "% REP";
                case "job.bonus": return "+" + n + "% job XP"; case "damage.melee": return "+" + n + "% melee"; case "damage.gun": return "+" + n + "% gun dmg"; case "damage.explosive": return "+" + n + "% boom";
                case "damage.taken": return "-" + n + "% damage taken"; case "rent.discount": return "-" + n + "% rent"; case "storage.extra": return "+" + n + "% storage"; case "search.evade": return "-" + n + "% searched";
                case "ore.sense": return "Ore sense " + n + "m";
                case "build.tier": return "LVL " + (int)(v + 1) + " " + (v >= 3 ? "HQM" : v >= 2 ? "metal" : v >= 1 ? "stone" : "wood");
                case "build.pieces": return "+" + n + " building pieces";
                case "apt.squares": return "+" + n + " room squares";
            }
            return "+" + n + " " + k.Replace('.', ' ');
        }
        void CmdRap(BasePlayer p, string[] a)
        {
            var d = D(p);
            switch (Arg(a, 0))
            {
                case "": Open(p, "rap_sheet"); return;
                case "tree": if (trees.Any(t => t.Id == Arg(a, 1))) d.LastTree = Arg(a, 1); Open(p, "prof_skills"); Refresh(p, "prof_skills"); return;
                case "learn":
                {
                    RapSkill s; if (!skillById.TryGetValue(Arg(a, 1), out s) || treeOfSkill[s.Id].Parole.Contains(s)) return;
                    int cost; var block = LearnBlock(p, s, out cost);
                    if (block != null) { Msg(p, s.Name + ": " + block + "."); return; }
                    int r; d.Ranks.TryGetValue(s.Id, out r); d.Ranks[s.Id] = r + 1;
                    Msg(p, s.Name + " rank " + (r + 1) + ": " + FxText(s, s.Ranks[r].Value) + ".");
                    if (s.Effect == "storage.extra") LimitsRecount();
                    skillSel[p.userID] = s.Id; Refresh(p, "prof_skills"); return;
                }
                case "pick": skillSel[p.userID] = Arg(a, 1); Refresh(p, "prof_skills"); return;
                case "plans": Msg(p, "Skill plans: coming with the next update. Use CLEAN SLATE to respec a tree."); return;
                case "record":
                {
                    var page = Math.Max(1, ArgInt(a, 1, 1)); var list = d.Crimes.Skip((page - 1) * 10).Take(10).ToList();
                    if (list.Count == 0) { Msg(p, "No more records."); return; }
                    foreach (var c in list) Msg(p, DateTimeOffset.FromUnixTimeSeconds(c.T).ToString("MM/dd", CultureInfo.InvariantCulture) + "  " + c.Label + "  -  " + c.Zone + "  +" + c.Stars + "*  " + Money(c.Fine) + (c.Paid ? " paid" : " OPEN"));
                    Msg(p, "Arrests: " + d.Arrests + ". More: /rap record " + (page + 1)); return;
                }
                case "fines": PayFines(p, true); return;
                case "parole":
                    if (Arg(a, 1) == "next") { var i = trees.FindIndex(t => t.Id == d.LastTree); d.LastTree = trees[(i + 1) % trees.Count].Id; paroleSel.Remove(p.userID); Refresh(p, "prof_parole"); return; }
                    GoParole(p, Arg(a, 1), Arg(a, 2)); return;
                case "paroleask": paroleSel[p.userID] = Arg(a, 1) + ".p." + Arg(a, 2); d.LastTree = Arg(a, 1); Refresh(p, "prof_parole"); return;
                case "clean": CleanSlate(p, Arg(a, 1), Arg(a, 2) == "fav"); return;
            }
            Open(p, "rap_sheet");
        }
        // Skills tab: the exported body was replaced (patches.py drops it); everything under the tabs is drawn here.
        // Left: the trees. Right: the picked tree as rows of item-icon cards, the capstone, and a detail card for the picked skill.
        readonly Dictionary<ulong, string> skillSel = new Dictionary<ulong, string>();
        const string SkAcc = "1 0.478 0.102", SkGood = "0.443 0.678 0.373", SkText = "0.925 0.914 0.886 1", SkDim = "0.627 0.62 0.588 1",
                     SkWarn = "0.86 0.47 0.38 1", SkDark = "0.078 0.047 0.016 1", SkCardPng = "__PNG_shape-11s0prr1f5fw6j.png__", SkPanelPng = "__PNG_shape-1kri9lzaxnkad.png__";
        static string SkIcon(string shortname, string color)
        {
            var def = ItemManager.FindItemDefinition(shortname ?? ""); if (def == null) return null;
            return "{\"type\":\"UnityEngine.UI.Image\",\"itemid\":" + def.itemid + ",\"color\":\"" + color + "\"}";
        }
        static string SkPng(string png, string color) { return "{\"type\":\"UnityEngine.UI.RawImage\",\"png\":\"" + png + "\",\"color\":\"" + color + "\"}"; }
        static string SkTx(string text, int size, string color, string align = "MiddleLeft", bool bold = true) { return Tx(text, size, color, align, bold ? "robotocondensed-bold.ttf" : "robotocondensed-regular.ttf"); }

        void FillSkills(BasePlayer p, View v)
        {
            var d = D(p); if (d.LastTree == "") d.LastTree = TreeForJob(d.Job);
            var t = trees.FirstOrDefault(x => x.Id == d.LastTree) ?? trees[0];
            var lvl = LevelInfo(p.userID).Level; var free = FreePoints(p.userID); var o = v.Raw;
            const string S = "bcp.prof_skills.sk", R = S + ".r";
            o.Add(E(S, "bcp.prof_skills.frame", Img("0 0 0 0") + "," + Rt(16, 108, 917, 548)));

            // ---- tree list
            var list = trees.Where(x => x.Enabled).ToList();
            float rh = Math.Min(42f, 382f / Math.Max(1, list.Count));
            for (int i = 0; i < list.Count; i++)
            {
                var tr = list[i]; bool on = tr == t, locked = lvl < tr.OpenLevel; var spent = TreeSpent(d, tr); float y = i * rh, h = rh - 4; var n = S + ".t" + i;
                int marks; d.Parole.TryGetValue(tr.Id, out marks);
                o.Add(E(n, S, Bt("bcp.c rap tree " + tr.Id, on ? "0.2 0.149 0.11 1" : "1 1 1 0.035") + "," + Rt(0, y, 220, y + h)));
                if (on) o.Add(E(n + ".a", n, Img(SkAcc + " 1") + "," + Rt(0, 0, 3, h)));
                var ic = SkIcon(tr.Icon, locked ? "1 1 1 0.25" : "1 1 1 0.95"); if (ic != null) o.Add(E(n + ".i", n, ic + "," + Rt(10, h / 2 - 12, 34, h / 2 + 12)));
                o.Add(E(n + ".n", n, SkTx(Up(tr.Name), 11, locked ? SkDim : on ? SkAcc + " 1" : SkText) + "," + Rt(42, h / 2 - 15, 150, h / 2)));
                o.Add(E(n + ".k", n, SkTx(tr.Kind + (marks > 0 ? "  -  " + marks + " parole" : ""), 9, SkDim, "MiddleLeft", false) + "," + Rt(42, h / 2, 150, h / 2 + 13)));
                o.Add(E(n + ".p", n, SkTx(locked ? "LVL " + tr.OpenLevel : spent + "/" + tr.MaxPoints, 10, locked ? SkDim : SkText, "MiddleRight") + "," + Rt(150, h / 2 - 15, 210, h / 2 - 1)));
                if (!locked)
                {
                    o.Add(E(n + ".bt", n, Img("1 1 1 0.08") + "," + Rt(160, h / 2 + 4, 210, h / 2 + 7)));
                    var fr = Mathf.Clamp01((float)spent / Math.Max(1, tr.MaxPoints));
                    if (fr > 0) o.Add(E(n + ".bf", n, Img((fr >= 1 ? SkGood : SkAcc) + " 1") + "," + Rt(160, h / 2 + 4, 160 + 50 * fr, h / 2 + 7)));
                }
            }
            // ---- points box
            o.Add(E(S + ".pt", S, Img("0.11 0.113 0.117 1") + "," + Rt(0, 388, 220, 440)));
            o.Add(E(S + ".pt.a", S + ".pt", Img((free > 0 ? SkAcc : "1 1 1") + (free > 0 ? " 1" : " 0.1")) + "," + Rt(0, 0, 3, 52)));
            o.Add(E(S + ".pt.n", S + ".pt", SkTx(free.ToString(), 28, free > 0 ? SkAcc + " 1" : SkDim, "MiddleCenter") + "," + Rt(6, 4, 66, 48)));
            o.Add(E(S + ".pt.l", S + ".pt", SkTx(free == 1 ? "POINT TO SPEND" : "POINTS TO SPEND", 11, SkText) + "," + Rt(70, 9, 216, 26)));
            o.Add(E(S + ".pt.s", S + ".pt", SkTx(free > 0 ? "Level " + lvl + "  -  " + PointsSpent(d) + " of " + PointsTotal(d) + " spent" : "Level up to earn more", 9, SkDim, "MiddleLeft", false) + "," + Rt(70, 26, 216, 42)));

            // ---- tree panel
            o.Add(E(R, S, SkPng(SkPanelPng, "0.122 0.125 0.129 1") + "," + Rt(232, 0, 901, 440)));
            var tSpent = TreeSpent(d, t);
            o.Add(E(R + ".ib", R, Img(SkAcc + " 0.16") + "," + Rt(14, 10, 50, 46)));
            var tic = SkIcon(t.Icon, "1 1 1 1"); if (tic != null) o.Add(E(R + ".ic", R + ".ib", tic + "," + Rt(4, 4, 32, 32)));
            o.Add(E(R + ".tt", R, SkTx(Up(t.Name), 18, SkText) + "," + Rt(60, 8, 360, 30)));
            o.Add(E(R + ".ts", R, SkTx(t.Kind + "  -  " + t.Crew.ToLowerInvariant() + (lvl < t.OpenLevel ? "  -  opens at level " + t.OpenLevel : ""), 10, SkDim, "MiddleLeft", false) + "," + Rt(60, 29, 360, 46)));
            o.Add(E(R + ".tp", R, SkTx(tSpent + " / " + t.MaxPoints + "  IN TREE", 10, SkText, "MiddleRight") + "," + Rt(370, 12, 520, 28)));
            o.Add(E(R + ".tb", R, Img("1 1 1 0.08") + "," + Rt(390, 33, 520, 37)));
            var tf = Mathf.Clamp01((float)tSpent / Math.Max(1, t.MaxPoints)); if (tf > 0) o.Add(E(R + ".tf", R, Img((tf >= 1 ? SkGood : SkAcc) + " 1") + "," + Rt(390, 33, 390 + 130 * tf, 37)));
            Button(o, R + ".cs", R, 534, 13, 655, 43, "bcp.c rap paroleask " + t.Id + " " + (t.Parole.Count > 0 ? t.Parole[0].Id.Split('.').Last() : ""), "1 1 1 0.06", "RESET / PAROLE", 10, SkText);
            o.Add(E(R + ".dv", R, Img("1 1 1 0.06") + "," + Rt(14, 56, 655, 57)));

            var tag = t.Skills.Select(s => s.Profession).FirstOrDefault(x => x != "");
            bool myJob = tag != null && string.Equals(tag, d.Job, StringComparison.OrdinalIgnoreCase);
            o.Add(E(R + ".l1", R, SkTx("TIER I", 10, SkDim) + "," + Rt(14, 62, 200, 76)));
            if (tag != null) o.Add(E(R + ".jb", R, SkTx((myJob ? "YOUR JOB: " : "") + Up(tag) + " skills cost 1 less and work 50% better", 9, myJob ? SkAcc + " 1" : SkDim, "MiddleRight", myJob) + "," + Rt(200, 62, 655, 76)));
            o.Add(E(R + ".l2", R, SkTx("TIER II  -  needs a tier I skill", 10, SkDim) + "," + Rt(14, 172, 400, 186)));
            var cap = t.Skills.FirstOrDefault(s => s.Tier >= 3);
            if (cap != null) o.Add(E(R + ".l3", R, SkTx("CAPSTONE  -  level " + cap.Ranks[0].MinLevel, 10, SkDim) + "," + Rt(14, 284, 221, 298)));

            // selected skill: kept while it belongs to this tree, else the first one you can learn
            string sel; skillSel.TryGetValue(p.userID, out sel);
            RapSkill selS; if (sel == null || !skillById.TryGetValue(sel, out selS) || treeOfSkill[selS.Id] != t)
            { int c0; selS = t.Skills.FirstOrDefault(s => LearnBlock(p, s, out c0) == null) ?? t.Skills.FirstOrDefault(); }

            Action<string, RapSkill, float, float, float, float> card = (n, s, x0, y0, w, h) =>
            {
                int r; d.Ranks.TryGetValue(s.Id, out r); int cost; var block = LearnBlock(p, s, out cost);
                bool maxed = r >= s.Ranks.Count, can = block == null, isSel = s == selS;
                bool locked = !maxed && !can && !NeedPts(block) && block != "Tree is full" && r == 0;
                if (isSel) o.Add(E(n + ".ring", R, SkPng(SkCardPng, SkAcc + " 0.95") + "," + Rt(x0 - 2, y0 - 2, x0 + w + 2, y0 + h + 2)));
                o.Add(E(n, R, SkPng(SkCardPng, isSel ? "0.2 0.165 0.137 1" : locked ? "0.106 0.11 0.114 1" : "0.165 0.169 0.173 1") + "," + Rt(x0, y0, x0 + w, y0 + h)));
                if (maxed || r > 0) o.Add(E(n + ".top", n, Img((maxed ? SkGood : SkAcc) + " 0.9") + "," + Rt(8, 0, w - 8, 2)));
                var ic = SkIcon(s.Icon, locked ? "1 1 1 0.22" : "1 1 1 1"); if (ic != null) o.Add(E(n + ".i", n, ic + "," + Rt(8, 8, 40, 40)));
                o.Add(E(n + ".r", n, SkTx(r + "/" + s.Ranks.Count, 10, maxed ? SkGood + " 1" : r > 0 ? SkAcc + " 1" : SkDim, "MiddleRight") + "," + Rt(44, 8, can ? w - 34 : w - 8, 26)));
                o.Add(E(n + ".n", n, SkTx(Up(s.Name), 10, locked ? SkDim : SkText) + "," + Rt(8, h - 46, w - 4, h - 32)));
                var line = locked ? block : maxed ? FxText(s, s.Ranks[r - 1].Value) + "  MAX" : r > 0 ? FxText(s, s.Ranks[r - 1].Value) : FxText(s, s.Ranks[0].Value);
                o.Add(E(n + ".e", n, SkTx(line, 9, locked ? SkWarn : r > 0 ? SkGood + " 1" : SkDim, "MiddleLeft", false) + "," + Rt(8, h - 32, w - 4, h - 18)));
                int k = s.Ranks.Count; float pw = (w - 16 - (k - 1) * 3f) / Math.Max(1, k);
                for (int j = 0; j < k; j++) o.Add(E(n + ".p" + j, n, Img(j < r ? (maxed ? SkGood : SkAcc) + " 1" : "1 1 1 0.1") + "," + Rt(8 + j * (pw + 3), h - 11, 8 + j * (pw + 3) + pw, h - 7)));
                o.Add(E(n + ".b", n, Bt("bcp.c rap pick " + s.Id, "0 0 0 0") + "," + Rt(0, 0, w, h)));
                if (can) Button(o, n + ".q", n, w - 28, 7, w - 8, 27, "bcp.c rap learn " + s.Id, SkAcc + " 1", "+", 14, SkDark);
            };
            const float CW = 100, GAP = 9, X0 = 14;
            foreach (var s in t.Skills.Where(s => s.Tier == 1 && s.Col >= 0 && s.Col < 6)) card(R + ".a" + s.Col, s, X0 + s.Col * (CW + GAP), 80, CW, 86);
            foreach (var s in t.Skills.Where(s => s.Tier == 2 && s.Col >= 0 && s.Col < 6)) card(R + ".b" + s.Col, s, X0 + s.Col * (CW + GAP), 190, CW, 86);
            if (cap != null) card(R + ".c", cap, X0, 302, 2 * CW + GAP, 124);

            // ---- detail card for the picked skill
            const float DX = X0 + 2 * (CW + GAP), DY = 284; const string DN = R + ".d";
            o.Add(E(DN, R, Img("0.098 0.1 0.106 1") + "," + Rt(DX, DY, 655, 428)));
            if (selS == null) { o.Add(E(DN + ".e", DN, SkTx("No skills in this tree yet.", 11, SkDim, "MiddleCenter") + "," + Full())); return; }
            {
                var s = selS; int r; d.Ranks.TryGetValue(s.Id, out r); int cost; var block = LearnBlock(p, s, out cost); bool maxed = r >= s.Ranks.Count;
                float W = 655 - DX;
                var ic = SkIcon(s.Icon, "1 1 1 1"); if (ic != null) o.Add(E(DN + ".i", DN, ic + "," + Rt(12, 12, 56, 56)));
                o.Add(E(DN + ".n", DN, SkTx(Up(s.Name), 15, SkText) + "," + Rt(66, 10, W - 130, 32)));
                o.Add(E(DN + ".r", DN, SkTx(maxed ? "MAXED  -  " + r + " / " + s.Ranks.Count : "RANK " + r + " / " + s.Ranks.Count, 10, maxed ? SkGood + " 1" : SkAcc + " 1") + "," + Rt(66, 32, W - 130, 46)));
                if (s.Profession != "") o.Add(E(DN + ".j", DN, SkTx(Up(s.Profession) + " SKILL", 9, string.Equals(s.Profession, d.Job, StringComparison.OrdinalIgnoreCase) ? SkAcc + " 1" : SkDim, "MiddleRight") + "," + Rt(W - 130, 12, W - 12, 26)));
                o.Add(E(DN + ".ds", DN, SkTx(s.Description, 10, SkText, "UpperLeft", false) + "," + Rt(12, 62, W - 12, 92)));
                o.Add(E(DN + ".nw", DN, SkTx(r > 0 ? "NOW   " + FxText(s, s.Ranks[r - 1].Value) : "NOW   nothing yet", 10, r > 0 ? SkGood + " 1" : SkDim) + "," + Rt(12, 92, W / 2, 108)));
                if (!maxed) o.Add(E(DN + ".nx", DN, SkTx("NEXT   " + FxText(s, s.Ranks[r].Value), 10, SkAcc + " 1") + "," + Rt(W / 2, 92, W - 12, 108)));
                string status = maxed ? "All ranks learned." : block == null ? "Costs " + cost + " point" + (cost == 1 ? "" : "s") + "  -  you have " + free : block + ".";
                o.Add(E(DN + ".st", DN, SkTx(status, 10, block == null || maxed ? SkDim : SkWarn, "MiddleLeft", false) + "," + Rt(12, 114, W - 150, 136)));
                if (block == null) Button(o, DN + ".go", DN, W - 140, 112, W - 12, 138, "bcp.c rap learn " + s.Id, SkAcc + " 1", "LEARN RANK " + (r + 1), 11, SkDark);
                else o.Add(E(DN + ".no", DN, Img("1 1 1 0.05") + "," + Rt(W - 140, 112, W - 12, 138)));
                if (block != null) o.Add(E(DN + ".no.t", DN + ".no", SkTx(maxed ? "MAXED" : NeedPts(block) ? "NO POINTS" : "LOCKED", 11, SkDim, "MiddleCenter") + "," + Full()));
            }
        }
        static bool NeedPts(string block) { return block != null && block.StartsWith("Needs ") && block.Contains(" point"); }

        // ---------- parole and clean slate
        readonly Dictionary<ulong, string> paroleSel = new Dictionary<ulong, string>();
        int ParoleChance(BasePlayer p) { var d = D(p); return Mathf.Clamp((int)PN("parole_chance") - 6 * d.Stars + Math.Max(0, Math.Min(10, d.Path / 10)), 5, 100); }
        string ParoleBlock(BasePlayer p, RapTree t)
        {
            var d = D(p); int marks; d.Parole.TryGetValue(t.Id, out marks);
            if (TreeSpent(d, t) < t.MaxPoints) return "Fill the tree: " + TreeSpent(d, t) + "/" + t.MaxPoints;
            if (marks >= PN("max_paroles")) return "No hearings left";
            if (PT("stars_block") && d.Stars > 0) return "No wanted stars allowed";
            if (FinesDue(d) > 0) return "Pay your fines first";
            if (d.ParoleRetryAt > Now()) return "Next hearing in " + Dur(d.ParoleRetryAt - Now());
            return null;
        }
        void GoParole(BasePlayer p, string treeId, string skillKey)
        {
            var d = D(p); var t = trees.FirstOrDefault(x => x.Id == treeId); if (t == null) return;
            var block = ParoleBlock(p, t); if (block != null) { Msg(p, "Parole: " + block + "."); return; }
            RapSkill ps; if (!skillById.TryGetValue(treeId + ".p." + skillKey, out ps)) { Msg(p, "Pick a parole skill first."); return; }
            int pr; d.ParoleRanks.TryGetValue(ps.Id, out pr); if (pr >= ps.Ranks.Count) { Msg(p, ps.Name + " is already maxed: pick another."); return; }
            var chance = ParoleChance(p);
            if (UnityEngine.Random.Range(0, 100) >= chance) { d.ParoleRetryAt = Now() + 3600; Msg(p, "The board said no (" + chance + "%). Try again in an hour. Nothing was lost."); Refresh(p, "prof_parole"); return; }
            foreach (var s in t.Skills) d.Ranks.Remove(s.Id);
            int marks; d.Parole.TryGetValue(t.Id, out marks); d.Parole[t.Id] = marks + 1; d.ParoleRanks[ps.Id] = pr + 1;
            Interface.CallHook("OnBcParole", p, t.Id, marks + 1);
            d.PathLog.Insert(0, DateTime.Now.ToString("dd MMM", CultureInfo.InvariantCulture) + "|Parole " + (marks + 1) + " - " + t.Name + "|" + chance);
            Msg(p, "<color=#3ddc84>Parole granted!</color> " + t.Name + " reset, points back, " + ps.Name + " rank " + (pr + 1) + " kept forever.");
            Refresh(p, "prof_parole");
        }
        void CleanSlate(BasePlayer p, string treeId, bool fav)
        {
            var d = D(p); var t = trees.FirstOrDefault(x => x.Id == treeId); if (t == null) return;
            var back = TreeSpent(d, t); if (back == 0) { Msg(p, t.Name + " has no points in it."); return; }
            if (fav) { if (!PT("favours") || d.Favours < 1) { Msg(p, "You have no warden favours."); return; } d.Favours--; }
            else { var cost = (int)PN("clean_scrap"); if (!TakeItem(p, "scrap", cost)) { Msg(p, "Clean slate costs " + cost + " scrap."); return; } }
            foreach (var s in t.Skills) d.Ranks.Remove(s.Id);
            Msg(p, "Clean slate: " + t.Name + " wiped, " + back + " points back."); Refresh(p, "prof_parole"); LimitsRecount();
        }
        void FillParole(BasePlayer p, View v)
        {
            var d = D(p); var t = trees.FirstOrDefault(x => x.Id == d.LastTree) ?? trees[0]; int marks; d.Parole.TryGetValue(t.Id, out marks);
            string sel; paroleSel.TryGetValue(p.userID, out sel); if (sel == null || !sel.StartsWith(t.Id + ".p.")) sel = t.Parole.Count > 0 ? t.Parole[0].Id : "";
            v.Text("8ptaav", "PAROLE HEARING " + Math.Min(marks + 1, (int)PN("max_paroles")) + " OF " + (int)PN("max_paroles")).Text("tbhwbm", Up(t.Name));
            var spent = TreeSpent(d, t); var lvl = LevelInfo(p.userID).Level; var due = FinesDue(d);
            Action<string, string, bool> req = (val, txt, ok) => v.Text(val, txt).TextColor(val, ok ? CGreen : CRed);
            req("s453f1", spent + " / " + t.MaxPoints, spent >= t.MaxPoints);
            v.Text("wvnp75", "Inmate level " + t.OpenLevel + " or higher"); req("7xztas", "Lvl " + lvl, lvl >= t.OpenLevel);
            req("hcd7wk", d.Stars + " stars", d.Stars == 0 || !PT("stars_block"));
            req("h23fa2", Money(due), due == 0);
            v.Text("xorcah", "Fewer than " + (int)PN("max_paroles") + " parole marks"); req("4spyec", marks + " / " + (int)PN("max_paroles"), marks < PN("max_paroles"));
            var chance = ParoleChance(p); v.Text("10r4zt", chance + "%").Text("5fysij", "Base " + (int)PN("parole_chance") + "%   -  wanted stars -" + 6 * d.Stars + "%   -  behaviour +" + Math.Max(0, Math.Min(10, d.Path / 10)) + "%");
            v.Text("k0fg16", "+" + spent).Text("afyu2m", "+1").Text("34qnlg", "x" + (1 + (marks + 1) * PN("parole_bonus")).ToString("0.00", CultureInfo.InvariantCulture));
            var block = ParoleBlock(p, t);
            v.Command("jfu1sn", "bcp.c rap parole " + t.Id + " " + sel.Split('.').Last()).Color("jfu1sn", block == null ? COrange : "0.3 0.3 0.32 1");
            if (block != null) v.Text("jfu1sn", "            " + Up(block));
            var cards = new[] { new[] { "ebae4w", "coiao5", "47e7tl", "vyev4b" }, new[] { "3hn7u6", "2ritpu", "ctfosa", "yuul75" }, new[] { "s7w8n3", "vsqqg6", "e6kqr2", "rlb67a" },
                                new[] { "54qaq9", "aeue61", "kggqma", "14xz7p" }, new[] { "387zzw", "elmxou", "iuws1o", "6944m7" }, new[] { "uwnzay", "rov94a", "4l4mlw", "h8v8v4" } };
            for (int i = 0; i < 6; i++)
            {
                var c = cards[i]; if (i >= t.Parole.Count) { v.Hidden(c[0]); continue; }
                var s = t.Parole[i]; int r; d.ParoleRanks.TryGetValue(s.Id, out r);
                v.Command(c[0], "bcp.c rap paroleask " + t.Id + " " + s.Id.Split('.').Last()).Color(c[0], s.Id == sel ? "1 0.478 0.102 0.3" : "1 1 1 0.04");
                v.Text(c[1], Up(s.Name)).Text(c[2], FxText(s, s.Ranks[0].Value) + " per rank").Text(c[3], "Rank " + r + " / " + s.Ranks.Count);
            }
            v.Text("2ab1xp", "POINTS BACK FROM " + Up(t.Name)).Text("62zwkq", "+" + spent).Text("jkd04u", d.Favours);
            v.Command("rtvyiv", "bcp.c rap clean " + t.Id + " fav").Hidden("rtvyiv", !PT("favours"));
            v.Command("a5czuk", "bcp.c rap clean " + t.Id).Text("a5czuk", "            PAY " + (int)PN("clean_scrap") + " SCRAP");
            var hist = d.PathLog.Where(x => x.Contains("|Parole")).Take(2).ToList();
            var hrows = new[] { new[] { "u8c3bl", "vhb7sf", "bxg60e" }, new[] { "gc89vd", "h0rtby", "3f5xg7" } };
            for (int i = 0; i < 2; i++) { if (i >= hist.Count) { v.Hidden(hrows[i][0]); continue; } var x = hist[i].Split('|'); v.Text(hrows[i][1], x[1]).Text(hrows[i][2], x[0] + "  -  chance " + x[2] + "%"); }
        }

        // ---------- rap sheet
        static readonly string[] RankNames = { "Fish", "Regular", "Trusty", "Shot Caller", "Kingpin" };
        void FillRap(BasePlayer p, View v)
        {
            var d = D(p); var li = LevelInfo(p.userID); var apt = AptOf(p.userID);
            v.Text("u46e3u", InmateNo(d)).Text("9lrvpr", DateTimeOffset.FromUnixTimeSeconds(d.Joined).ToString("MM dd yy", CultureInfo.InvariantCulture));
            v.Hidden("khirnp", d.Stars == 0).Text("h3p549", Up(p.displayName));
            v.Text("oc1x7f", InmateNo(d) + "  -  " + (apt != null ? Up(DoorOf(apt).Label) : "BLOCK " + d.Block) + "  -  BOOKED " + DateTimeOffset.FromUnixTimeSeconds(d.Joined).ToString("dd MMM", CultureInfo.InvariantCulture).ToUpperInvariant());
            v.Text("at5lwb", li.Level).Text("r3ahfm", "LEVEL " + li.Level).Text("kzw9xn", "Rank: " + RankNames[Mathf.Clamp(li.Level / 12, 0, 4)] + "   -   " + PathLabel(d));
            v.Text("iw9gge", li.Max ? d.Rep.ToString("N0") + " REP  -  MAX" : (d.Rep).ToString("N0") + " / " + RepFor(li.Level + 1).ToString("N0") + " REP");
            var pct = li.Max ? 1 : (double)li.Into / Math.Max(1, li.Need); v.Text("91ui4c", (int)(pct * 100) + "%").Bar("uyocmx", pct);
            var free = FreePoints(p.userID); v.Text("3ho1b2", free + " POINTS FREE").Text("0lkbas", d.Job == "" ? "NO JOB" : "JOB LVL " + JobLevel(p.userID)).Text("49jgs9", d.Parole.Values.Sum() + " PAROLES");
            v.Text("2q3dnp", d.CrimeCount + " OFFENCES");
            var rows = new[] { new[] { "s9mmzu", "kzrmzl", "7j4cl5", "9m9qj5", "pqpd8o", "funats" }, new[] { "cv3v8g", "ughilu", "bofjpx", "gtk7rh", "6afc3c", "s86vw4" }, new[] { "qo3mh5", "dbojbr", "krdqyg", "mfy62e", "toyimw", "0r1my2" },
                new[] { "xklsao", "mu54vh", "qyjwoa", "ui4pq1", "6voqnq", "724wrf" }, new[] { "bzc7da", "0jmsdl", "im1tso", "kly04y", "lm9o1i", "1x3w41" }, new[] { "he6u3u", "k11an5", "p5hl17", "nfe6bz", "cdyl2w", "y9znxu" },
                new[] { "ly4167", "96pkig", "6ttp45", "4xcsid", "jhp6qt", "6z9o3b" }, new[] { "uo5jg5", "mauupx", "p6qy7o", "g2su4h", "zwgph6", "qz3th4" } };
            var starsOf = new Dictionary<string, string[]> { ["s9mmzu"] = new[] { "e539da", "gpvc1d", "7m9wqs", "sq70tl", "s2astz" }, ["cv3v8g"] = new[] { "oo9pin", "1p3c9m", "l4yeya", "t0ss2u", "hl3e1g" }, ["qo3mh5"] = new[] { "wbq7mx", "87w2yn", "t3j2tf", "ac1os2", "d0z6ad" }, ["xklsao"] = new[] { "ejxhud", "lgdu8v", "y6dq3c", "bry5qp", "1k3jqg" },
                ["bzc7da"] = new[] { "4bveul", "5dxg05", "uqhb5f", "zwjud0", "jlbvc4" }, ["he6u3u"] = new[] { "npfu8t", "uzchhy", "t6b1ly", "psu9ua", "mxhilw" }, ["ly4167"] = new[] { "hatoa4", "3y81y1", "b9yu22", "a7vyye", "z6v5ql" }, ["uo5jg5"] = new[] { "aic850", "f82t7g", "7mvklw", "67togn", "h7a83l" } };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; if (i >= d.Crimes.Count) { if (i == 0) { v.Text(r[2], "Clean record").Text(r[1], "").Text(r[3], "No crimes on file").Hidden(r[5]); v.HideAll(starsOf[r[0]]); } else v.Hidden(r[0]); continue; }
                var c = d.Crimes[i];
                v.Text(r[1], DateTimeOffset.FromUnixTimeSeconds(c.T).ToString("MM/dd", CultureInfo.InvariantCulture)).Text(r[2], c.Label).Text(r[3], c.Zone + "  -  " + c.Witness);
                v.Text(r[4], c.Paid ? "PAID" : "PENDING").TextColor(r[4], c.Paid ? CGreen : CYellow);
                StarImages(v, starsOf[r[0]], c.Stars);
            }
            var due = FinesDue(d);
            if (due > 0) v.Text("boxzpr", "             PAY FINES  " + Money(due)); else v.Hidden("boxzpr");
            StarImages(v, new[] { "nka8f2", "7f97j6", "69d3db", "q5293r", "72ddjw" }, d.Stars);
            v.Text("yjsnyg", d.Bounty > 0 ? Money(d.Bounty) : "CLEAN");
            var lr = LR(p.userID); var decay = (long)(cfg.DecayUnseenSeconds * (d.Stars >= cfg.DecaySlowFromStars ? 2 : 1) - (Time.realtimeSinceStartup - lr.SeenAt));
            v.Text("7lyait", d.Stars == 0 ? "-" : IsJailed(p.userID) ? "JAIL " + Clock(d.JailUntil - Now()) : Dur(Math.Max(0, decay)));
            v.Text("4mvcer", d.Crimes.Count > 0 ? d.Crimes[0].Zone : "-");
            if (d.Job != "")
            {
                var jl = JobLevel(p.userID); long xp; d.JobXp.TryGetValue(d.Job, out xp);
                v.Text("r8xudb", Up(JobName(d.Job))).Text("xh608l", "Job level " + jl + " of " + (int)PN("job_max")).Text("ricrh4", (xp - JobXpFor(jl)).ToString("N0") + " / " + (JobXpFor(jl + 1) - JobXpFor(jl)).ToString("N0") + " job XP");
                v.Bar("g0gfua", (double)(xp - JobXpFor(jl)) / Math.Max(1, JobXpFor(jl + 1) - JobXpFor(jl)));
            }
            else v.Text("r8xudb", "UNEMPLOYED").Text("xh608l", "No job yet").Text("ricrh4", "Pick one on the JOBS tab").Bar("g0gfua", 0);
            v.Text("rl5y4m", free).Text("7jhkcf", PointsSpent(d) + " of " + PointsTotal(d) + " spent").Text("gb10mb", trees.Count(t => TreeSpent(d, t) > 0) + " of " + trees.Count).Text("fut7oc", d.Favours);
        }
        static string PathLabel(PData d) { return Up(PathKey(d.Path)) + " " + (d.Path > 0 ? "+" : "") + d.Path; }

        // ---------- Most Wanted
        readonly Dictionary<ulong, string> wantedBoard = new Dictionary<ulong, string>();
        List<KeyValuePair<ulong, PData>> rankCache; long rankAt; string rankKind = "";
        List<KeyValuePair<ulong, PData>> Ranking(string kind, string job)
        {
            if (rankCache != null && rankKind == kind + job && Now() - rankAt < 60) return rankCache;
            IEnumerable<KeyValuePair<ulong, PData>> q = pf.P.Where(x => x.Value.Name != "");
            if (kind == "parole") q = q.OrderByDescending(x => x.Value.Parole.Values.Sum()).ThenByDescending(x => x.Value.Rep);
            else if (kind == "job") q = q.Where(x => x.Value.Job == job).OrderByDescending(x => { long xp; x.Value.JobXp.TryGetValue(job, out xp); return xp; });
            else if (kind == "stars") q = q.Where(x => x.Value.Stars > 0).OrderByDescending(x => x.Value.Stars).ThenByDescending(x => x.Value.Bounty);
            else q = q.OrderByDescending(x => x.Value.Rep);
            rankCache = q.ToList(); rankAt = Now(); rankKind = kind + job; return rankCache;
        }
        KeyValuePair<ulong, int> WantedTop() { var top = pf.P.Where(x => x.Value.Stars > 0).OrderByDescending(x => x.Value.Stars).ThenByDescending(x => x.Value.Bounty).FirstOrDefault(); return top.Value == null ? default(KeyValuePair<ulong, int>) : new KeyValuePair<ulong, int>(top.Key, top.Value.Stars); }
        void CmdWanted(BasePlayer p, string[] a)
        {
            if (!PT("board")) { Msg(p, "The board is closed."); return; }
            switch (Arg(a, 0))
            {
                case "level": case "parole": case "job": case "stars": wantedBoard[p.userID] = Arg(a, 0); break;
                case "track":
                {
                    string kind; wantedBoard.TryGetValue(p.userID, out kind);
                    var list = Ranking(kind ?? "level", D(p).Job); var i = ArgInt(a, 1) - 1; if (i < 0 || i >= list.Count) return;
                    var t = BasePlayer.FindByID(list[i].Key);
                    if (t == null || list[i].Value.Stars == 0 || t == p || SameTeam(t.userID, p.userID)) { Msg(p, "Nobody to track there (offline, clean or on your team)."); return; }
                    if (!TakeCash(p, 100, "track")) { Msg(p, "Tracking costs $100."); return; }
                    TrackPlayer(p, t, 300f); Msg(p, "Tracking " + t.displayName + " for 5 minutes."); return;
                }
            }
            Open(p, "most_wanted"); Refresh(p, "most_wanted");
        }
        void FillMostWanted(BasePlayer p, View v)
        {
            string kind; if (!wantedBoard.TryGetValue(p.userID, out kind)) kind = "level";
            var me = D(p); var list = Ranking(kind, me.Job);
            v.Color("xwo8tw", Tab(kind == "level")).Color("6ym0zp", Tab(kind == "parole")).Color("kchbr1", Tab(kind == "job"));
            v.Text("5evv9t", kind == "job" ? (me.Job == "" ? "Take a job to see this board" : "Best " + JobName(me.Job) + "s in the city") : kind == "parole" ? "Most paroles served" : "The city's worst. Bring them in.");
            Func<PData, string> lj = d => "Level " + Math.Max(1, d.Level) + "  -  " + (d.Job == "" ? "No job" : JobName(d.Job));
            var posters = new[] { new[] { "r58n7p", "3s1ej4", "6omekz", "lpcbms", "8abppr", "syf3ja", "api8yy", "9edzy5" }, new[] { "0mk474", "59ol3i", "203ev9", "7og25b", "ykwo41", "r8m2p0", "2fmbqf", "u7om23" }, new[] { "atatyd", "8p07vp", "nnzvhj", "ofx5om", "f09i9i", "zmgip8", "a9r7nr", "q37xhq" } };
            var pstars = new[] { new[] { "1ols4x", "rz7scf", "t09eff", "3zyn1s", "ypqv7v" }, new[] { "12y66k", "rkmjxw", "4awp7f", "2hh7r1", "qo3g4z" }, new[] { "fhqrcp", "onbiwm", "38dcgy", "ge6xnt", "8juagc" } };
            for (int i = 0; i < 3; i++)
            {
                var c = posters[i]; if (i >= list.Count) { v.Hidden(c[0]); continue; }
                var d = list[i].Value;
                v.Text(c[1], "#" + (i + 1)).Text(c[2], Up(Cut(d.Name, 18))).Text(c[3], lj(d)).Text(c[4], d.Bounty > 0 ? Money(d.Bounty) : "CLEAN").Text(c[6], InmateNo(d)).Text(c[7], d.Stars > 0 ? "WANTED" : "INMATE");
                StarImages(v, pstars[i], d.Stars);
                if (d.Stars > 0 && BasePlayer.FindByID(list[i].Key) != null && list[i].Key != p.userID) v.Command(c[5], "bcp.c wanted track " + (i + 1)); else v.Text(c[5], "            " + (d.Stars > 0 ? "OFFLINE" : "CLEAN")).Color(c[5], "0.3 0.3 0.32 1").Command(c[5], "");
            }
            var rows = new[] { new[] { "8j82v2", "zbjm8l", "e7tbv0", "i85p5e", "g0m40p" }, new[] { "u62wtl", "9rge3x", "gkdsxh", "f05vin", "fye4u0" }, new[] { "fh5tub", "dbuy9x", "72a63e", "6bejni", "wnq7q3" }, new[] { "jquxe7", "tskxys", "7nxeew", "u5gvwf", "anf0ak" },
                               new[] { "x6gayn", "j2dmxh", "a65ong", "k8qva2", "c724d0" }, new[] { "zvbcez", "z3dzsk", "pij2dq", "hfcwo5", "crt5sw" }, new[] { "l9f6ux", "he0c74", "xjpuk2", "znujx4", "vhcmbu" } };
            var rstars = new[] { new[] { "7y35yd", "opy7ol", "ta2zu7", "c5ggh4", "y3pr2s" }, new[] { "7dyvew", "462jey", "skrqcx", "bfryet", "0iyu1n" }, new[] { "z772vj", "r94o5v", "8v5dpo", "nivcd4", "x0q9ae" }, new[] { "hgwjt5", "70sa84", "45e38d", "4u964g", "czq05s" },
                                 new[] { "nuxyml", "xta9ph", "w852rb", "ap0rv7", "zb1xlk" }, new[] { "gczja9", "2vpc0a", "7ki7lh", "vz10uc", "tupyr3" }, new[] { "01991v", "9ofd1s", "zbxjkg", "t85z2g", "gdvqao" } };
            for (int i = 0; i < rows.Length; i++)
            {
                var k = i + 3; var r = rows[i]; if (k >= list.Count) { v.Hidden(r[0]); continue; }
                var d = list[k].Value; v.Text(r[1], "#" + (k + 1)).Text(r[2], Up(Cut(d.Name, 16))).Text(r[3], "Lvl " + Math.Max(1, d.Level) + "  -  " + (d.Job == "" ? "No job" : JobName(d.Job))).Text(r[4], d.Bounty > 0 ? Money(d.Bounty) : "-");
                StarImages(v, rstars[i], d.Stars);
            }
            var mine = list.FindIndex(x => x.Key == p.userID);
            v.Text("ktgcjf", mine >= 0 ? "Your rank  #" + (mine + 1) + " of " + list.Count : "You're not on this board");
            v.Text("1tktzh", mine >= 0 ? "#" + (mine + 1) : "-").Text("7wq70f", Up(p.displayName)).Text("kkbfh1", lj(me)).Text("sib5h2", me.Bounty > 0 ? Money(me.Bounty) : "-");
            StarImages(v, new[] { "qkk9gb", "8tikqg", "c98gra", "uqwzou", "diq21k" }, me.Stars);
        }

        // ---------- Warden's Office
        readonly Dictionary<ulong, string[]> profAdminIn = new Dictionary<ulong, string[]>();
        long profResetArm;
        void CmdProfAdmin(BasePlayer p, string[] a)
        {
            string[] input; if (!profAdminIn.TryGetValue(p.userID, out input)) profAdminIn[p.userID] = input = new[] { "", "100" };
            switch (Arg(a, 0))
            {
                case "set":
                {
                    var key = Arg(a, 1); double val; double[] rng;
                    if (!NumRange.TryGetValue(key, out rng)) break;
                    if (!double.TryParse(Arg(a, 2).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out val) || val < rng[1] || val > rng[2]) { Msg(p, key + " must be " + rng[1] + "-" + rng[2] + "."); break; }
                    profCfg.Num[key] = val; ProfSave(true); Msg(p, key + " = " + val.ToString(CultureInfo.InvariantCulture)); Log("prof", p.displayName + " set " + key + " = " + val); break;
                }
                case "toggle": { var k = Arg(a, 1); if (!ToggleKeys.Contains(k)) break; profCfg.Toggles[k] = !PT(k); ProfSave(true); Log("prof", p.displayName + " toggled " + k); break; }
                case "player": input[0] = Rest(a, 1); break;
                case "amount": input[1] = Rest(a, 1); break;
                case "giverep": case "setlevel": case "givepoints": case "favour": case "reset":
                {
                    var t = FindOnline(input[0]); ulong id = t != null ? t.userID : 0;
                    if (t == null) { ulong x; if (ulong.TryParse(input[0], out x) && pf.P.ContainsKey(x)) id = x; else { Msg(p, "Type a player name or SteamID in the PLAYER box first."); break; } }
                    long n; long.TryParse(input[1], out n); var d = D(id);
                    switch (Arg(a, 0))
                    {
                        case "giverep": if (t != null) AddRep(t, n, "admin"); else d.Rep = Math.Max(RepFor(d.Level), d.Rep + n); break;
                        case "setlevel": { var l = (int)Mathf.Clamp(n, 1, (int)PN("max_level")); d.Rep = RepFor(l); d.Level = l; if (PointsSpent(d) > PointsTotal(d)) d.Ranks.Clear(); break; }
                        case "givepoints": d.BonusPoints = (int)Math.Max(0, d.BonusPoints + n); break;
                        case "favour": d.Favours = (int)Mathf.Clamp(d.Favours + n, 0, 99); break;
                        case "reset":
                            if (Now() - profResetArm > 5) { profResetArm = Now(); Msg(p, "Click RESET PLAYER again within 5 s to wipe " + NameOf(id) + "'s progress."); return; }
                            profResetArm = 0; d.Rep = 0; d.Level = 1; d.Job = ""; d.JobXp.Clear(); d.Ranks.Clear(); d.Parole.Clear(); d.ParoleRanks.Clear(); d.Favours = 0; d.BonusPoints = 0; d.HadJob = false; break;
                    }
                    Msg(p, Arg(a, 0) + " done for " + NameOf(id) + ": level " + d.Level + ", " + d.Rep + " REP, " + d.Favours + " favours.");
                    Log("prof", p.displayName + " " + Arg(a, 0) + " " + n + " -> " + NameOf(id)); if (t != null) HudDirty(t); break;
                }
                case "reload": ProfLoad(); Msg(p, "Professions reloaded."); break;
                case "save": ProfSave(true); SaveAll(); Msg(p, "Saved."); break;
            }
            Open(p, "prof_admin"); Refresh(p, "prof_admin");
        }
        void FillProfAdmin(BasePlayer p, View v)
        {
            var inputs = new Dictionary<string, string> { ["yaemwq"] = "rep_base", ["d7wf1c"] = "rep_exp", ["67kfjo"] = "max_level", ["cw0asj"] = "points_per_level", ["i83616"] = "bonus_every", ["diqhd6"] = "job_max", ["klx3pc"] = "job_base", ["8voevz"] = "job_exp",
                ["dmjbwp"] = "pay_every", ["x31zzy"] = "switch_cd", ["4mhmor"] = "max_paroles", ["sdnwn4"] = "parole_bonus", ["r807dt"] = "parole_chance", ["mlmavv"] = "clean_scrap", ["2x2ega"] = "plan_slots" };
            foreach (var kv in inputs) v.Input(kv.Key, PN(kv.Value).ToString("0.##", CultureInfo.InvariantCulture)).Command(kv.Key, "bcp.c profadmin set " + kv.Value);
            var toggles = new Dictionary<string, string> { ["e1yyfe"] = "levelup_popup", ["34gsjj"] = "rep_kills", ["w86ept"] = "hud_stars", ["88zei1"] = "open_by_cmd", ["v3fmrg"] = "job_bench", ["7rth48"] = "pay_offline", ["it8evt"] = "favours", ["pl7kgb"] = "stars_block", ["ep61dh"] = "board" };
            foreach (var kv in toggles) v.Color(kv.Key, PT(kv.Value) ? CGreen : "0.3 0.3 0.32 1").Label(kv.Key, PT(kv.Value) ? "ON" : "OFF", CWhite, 11);
            v.Text("ghgr47", "Job switch cooldown (min)");
            string[] input; if (!profAdminIn.TryGetValue(p.userID, out input)) input = new[] { "", "100" };
            v.Input("1zhduk", input[0]).Command("1zhduk", "bcp.c profadmin player").Input("4pyy6m", input[1]).Command("4pyy6m", "bcp.c profadmin amount");
            v.Text("g4s9c3", "Saved to data/BrickCityPrison/professions.json. Max level " + (int)PN("max_level") + " = " + RepFor((int)PN("max_level")).ToString("N0") + " REP.");
        }

        static RapSkill RS(string tree, string key, string name, int tier, int col, string prof, string effect, string icon, string desc, int ranks, double step, int lvl, params string[] req)
        {
            var s = new RapSkill { Id = tree + "." + key, Name = name, Tier = tier, Col = col, Profession = prof, Effect = effect, Icon = icon, Description = desc };
            int baseLvl = lvl > 0 ? lvl : (tier <= 1 ? 1 : tier == 2 ? 15 : tier == 3 ? 30 : 40);
            for (int i = 0; i < ranks; i++) s.Ranks.Add(new RapRank { Value = Math.Round(step * (i + 1), 2), Cost = tier >= 4 ? 3 : i < 2 ? 1 : 2, MinLevel = baseLvl + Math.Max(0, i - 1) * 5 });
            foreach (var r in req) s.Requires.Add(tree + "." + r);
            return s;
        }
        static RapSkill RP(string tree, string key, string name, string effect, string icon, string desc, double step)
        {
            var s = new RapSkill { Id = tree + ".p." + key, Name = name, Effect = effect, Icon = icon, Description = desc, Tier = 1 };
            for (int i = 0; i < 3; i++) s.Ranks.Add(new RapRank { Value = Math.Round(step * (i + 1), 2), Cost = 0 });
            return s;
        }
        static RapTree RT(string id, string name, string kind, string icon, string crew, string note, int open, RapSkill[] skills, params RapSkill[] parole)
        { return new RapTree { Id = id, Name = name, Kind = kind, Icon = icon, Crew = crew, Note = note, OpenLevel = open, Skills = skills.ToList(), Parole = parole.ToList() }; }
        static List<RapTree> RapDefaults()
        {
const string q = "quarry", l = "lifer", y = "yard", w = "wheelman", m = "shop", c = "crew", b = "breakout", h = "cellblock", x = "contraband";
            return new List<RapTree>
            {
                RT(q, "Quarry Detail", "Gathering", "pickaxe", "Mining, logging, skinning", "Break rocks. Get paid.", 1, new[] {
                    RS(q, "pick_hand", "Pick Hand", 1, 0, "Miner", "gather.ore", "pickaxe", "More ore and stone from every swing.", 3, 5, 0),
                    RS(q, "timber_crew", "Timber Crew", 1, 1, "Logger", "gather.wood", "hatchet", "More wood from every tree.", 3, 5, 0),
                    RS(q, "quick_hands", "Quick Hands", 1, 2, "", "gather.all", "burlap.gloves", "A little more from everything you gather.", 5, 2, 0),
                    RS(q, "hide_work", "Hide Work", 1, 3, "Skinner", "gather.hide", "knife.bone", "More meat, leather and bone from animals.", 4, 5, 0),
                    RS(q, "stone_breaker", "Stone Breaker", 1, 4, "Miner", "gather.finish", "stones", "A bigger bonus when a node breaks.", 3, 10, 0),
                    RS(q, "scrap_sorter", "Scrap Sorter", 1, 5, "", "scrap.chance", "scrap", "A chance to find scrap while gathering.", 3, 2, 0),
                    RS(q, "chain_gang", "Chain Gang", 2, 1, "", "rep.bonus", "metal.fragments", "The crew pays: more REP for all work.", 3, 3, 0, "pick_hand:3"),
                    RS(q, "stacked_logs", "Stacked Logs", 2, 2, "Logger", "gather.wood", "wood", "Even more wood per tree.", 3, 5, 0, "timber_crew:3"),
                    RS(q, "field_smelt", "Field Smelt", 2, 3, "Miner", "smelt.ore", "furnace", "Every rank adds a chance that ore drops already smelted. The furnace crew taught you a trick.", 4, 5, 0, "quick_hands:5"),
                    RS(q, "heavy_swing", "Heavy Swing", 2, 4, "", "gather.finish", "stone.pickaxe", "Break nodes with a bigger payout.", 3, 10, 0, "hide_work:2"),
                    RS(q, "vein_sense", "Vein Sense", 2, 5, "Miner", "ore.sense", "metal.ore", "Feel where the rich ore is.", 3, 1, 25, "stone_breaker:3"),
                    RS(q, "motherlode", "Motherlode", 4, 3, "", "gather.all", "hq.metal.ore", "Every node pays out a quarter more.", 1, 25, 0, "field_smelt:2") },
                    RP(q, "iron_lung", "Iron Lung", "gather.all", "pickaxe", "Gather a bit more, forever.", 2),
                    RP(q, "clean_cut", "Clean Cut", "gather.wood", "hatchet", "More wood, forever.", 5),
                    RP(q, "deep_core", "Deep Core", "gather.ore", "stones", "More ore, forever.", 5),
                    RP(q, "dry_timber", "Dry Timber", "rep.bonus", "wood", "More REP, forever.", 2),
                    RP(q, "foundry", "Foundry", "smelt.ore", "furnace", "Smelted ore chance, forever.", 3),
                    RP(q, "kingpin", "Kingpin", "gather.finish", "hq.metal.ore", "Bigger node bonus, forever.", 10)),

                RT(l, "Lifer", "Survival", "largemedkit", "Health, food, cold", "You live here now.", 1, new[] {
                    RS(l, "thick_skin", "Thick Skin", 1, 0, "", "damage.taken", "jacket", "Shrug off a little damage.", 3, 2, 0),
                    RS(l, "iron_gut", "Iron Gut", 1, 1, "", "food.bonus", "can.beans", "More from every meal.", 3, 10, 0),
                    RS(l, "cold_blood", "Cold Blood", 1, 2, "", "cold.resist", "jacket.snow", "The cold bothers you less.", 3, 10, 0),
                    RS(l, "stitches", "Stitches", 1, 3, "", "heal.bonus", "bandage", "Medical items heal more.", 3, 10, 0),
                    RS(l, "bunk_rest", "Bunk Rest", 1, 4, "", "bag.cooldown", "sleepingbag", "Shorter sleeping bag cooldown.", 3, 10, 0),
                    RS(l, "scavenger", "Scavenger", 1, 5, "", "loot.extra", "box.wooden", "A chance at extra loot.", 3, 3, 0),
                    RS(l, "hardened", "Hardened", 2, 1, "", "damage.taken", "roadsign.jacket", "Take less damage.", 3, 3, 0, "thick_skin:3"),
                    RS(l, "canteen", "Canteen", 2, 2, "", "food.bonus", "can.tuna", "Food goes further.", 3, 10, 0, "iron_gut:2"),
                    RS(l, "field_medic", "Field Medic", 2, 3, "", "heal.bonus", "syringe.medical", "Heal much more.", 4, 8, 0, "stitches:3"),
                    RS(l, "old_timer", "Old Timer", 2, 4, "", "rep.bonus", "note", "Time served pays.", 3, 3, 0, "bunk_rest:2"),
                    RS(l, "lookout", "Lookout", 2, 5, "", "loot.extra", "tool.binoculars", "You spot the good crates.", 3, 3, 0, "scavenger:2"),
                    RS(l, "doing_life", "Doing Life", 4, 3, "", "damage.taken", "largemedkit", "Nothing in here can kill you easily.", 1, 10, 0, "hardened:3") },
                    RP(l, "tough_hide", "Tough Hide", "damage.taken", "jacket", "Less damage, forever.", 2),
                    RP(l, "big_appetite", "Big Appetite", "food.bonus", "can.beans", "Food value, forever.", 5),
                    RP(l, "warm_blood", "Warm Blood", "cold.resist", "jacket.snow", "Cold resistance, forever.", 5),
                    RP(l, "patch_up", "Patch Up", "heal.bonus", "bandage", "Healing, forever.", 5),
                    RP(l, "long_nap", "Long Nap", "bag.cooldown", "sleepingbag", "Bag cooldown, forever.", 5),
                    RP(l, "old_hand", "Old Hand", "rep.bonus", "note", "More REP, forever.", 2)),

                RT(y, "The Yard", "Combat", "salvaged.sword", "Melee, guns, armour", "Keep your back to the wall.", 1, new[] {
                    RS(y, "shank", "Shank", 1, 0, "", "damage.melee", "knife.combat", "Melee hits harder.", 3, 4, 0),
                    RS(y, "trigger", "Trigger Finger", 1, 1, "Weaponsmith", "damage.gun", "pistol.revolver", "Guns hit harder.", 3, 3, 0),
                    RS(y, "brace", "Brace", 1, 2, "", "damage.taken", "wood.armor.jacket", "Take less damage in a fight.", 3, 2, 0),
                    RS(y, "scrapper", "Scrapper", 1, 3, "", "damage.melee", "bone.club", "Dirty fighting.", 3, 3, 0),
                    RS(y, "steady", "Steady Hands", 1, 4, "Weaponsmith", "damage.gun", "pistol.semiauto", "Calm aim, cleaner hits.", 3, 2, 0),
                    RS(y, "body_search", "Body Search", 1, 5, "", "loot.extra", "box.wooden", "Better pickings from the fallen.", 3, 3, 0),
                    RS(y, "enforcer", "Enforcer", 2, 1, "", "damage.melee", "salvaged.cleaver", "Heavy melee.", 3, 4, 0, "shank:3"),
                    RS(y, "marksman", "Marksman", 2, 2, "Weaponsmith", "damage.gun", "rifle.semiauto", "Long-range damage.", 4, 3, 0, "trigger:3"),
                    RS(y, "kevlar", "Kevlar", 2, 3, "", "damage.taken", "roadsign.kilt", "Armour that works.", 3, 3, 0, "brace:3"),
                    RS(y, "quickdraw", "Quickdraw", 2, 4, "", "damage.gun", "pistol.python", "First shot counts.", 3, 3, 0, "steady:2"),
                    RS(y, "headhunter", "Headhunter", 2, 5, "", "rep.bonus", "skull.human", "Fights pay more REP.", 3, 3, 0, "body_search:2"),
                    RS(y, "top_dog", "Top Dog", 4, 2, "", "damage.gun", "rifle.ak", "The yard is yours.", 1, 10, 0, "marksman:4") },
                    RP(y, "hard_hands", "Hard Hands", "damage.melee", "knife.combat", "Melee damage, forever.", 2),
                    RP(y, "dead_eye", "Dead Eye", "damage.gun", "rifle.semiauto", "Gun damage, forever.", 2),
                    RP(y, "scar_tissue", "Scar Tissue", "damage.taken", "roadsign.kilt", "Less damage, forever.", 2),
                    RP(y, "yard_rep", "Yard Rep", "rep.bonus", "skull.human", "More REP, forever.", 2),
                    RP(y, "fast_hands", "Fast Hands", "damage.gun", "pistol.python", "Gun damage, forever.", 1),
                    RP(y, "last_word", "Last Word", "loot.extra", "box.wooden", "Loot, forever.", 3)),

                RT(w, "Wheelman", "Vehicles", "carburetor1", "Cars, boats, fuel", "Engine running, doors open.", 1, new[] {
                    RS(w, "grease_monkey", "Grease Monkey", 1, 0, "Mechanic", "vehicle.repair", "carburetor1", "Cheaper vehicle repairs.", 3, 10, 0),
                    RS(w, "lead_foot", "Lead Foot", 1, 1, "", "vehicle.speed", "sparkplug1", "A little more speed.", 3, 3, 0),
                    RS(w, "sipper", "Sipper", 1, 2, "", "vehicle.fuel", "lowgradefuel", "Less fuel per trip.", 3, 5, 0),
                    RS(w, "tough_frame", "Tough Frame", 1, 3, "Mechanic", "vehicle.armor", "sheetmetal", "Your ride takes less damage.", 3, 5, 0),
                    RS(w, "hotwire", "Hotwire", 1, 4, "", "lockpick", "electric.switch", "Quicker with locks and wires.", 3, 5, 0),
                    RS(w, "boatman", "Boatman", 1, 5, "", "vehicle.fuel", "paddle", "Boats sip fuel too.", 3, 3, 0),
                    RS(w, "tuner", "Tuner", 2, 1, "Mechanic", "vehicle.speed", "piston2", "Tuned engines.", 3, 4, 0, "lead_foot:2"),
                    RS(w, "long_haul", "Long Haul", 2, 2, "", "vehicle.fuel", "lowgradefuel", "Go further on a tank.", 3, 5, 0, "sipper:3"),
                    RS(w, "armor_plate", "Armor Plate", 2, 3, "Mechanic", "vehicle.armor", "metal.plate.torso", "Bolted-on plates.", 4, 5, 0, "tough_frame:3"),
                    RS(w, "chop_shop", "Chop Shop", 2, 4, "Mechanic", "job.bonus", "crankshaft2", "Faster job progress.", 3, 5, 0, "grease_monkey:3"),
                    RS(w, "getaway", "Getaway", 2, 5, "", "rep.bonus", "carburetor2", "Clean escapes pay.", 3, 3, 0, "hotwire:2"),
                    RS(w, "wheelman", "Getaway Driver", 4, 2, "", "vehicle.speed", "carburetor3", "Nobody catches you.", 1, 15, 0, "tuner:3") },
                    RP(w, "pit_crew", "Pit Crew", "vehicle.repair", "carburetor1", "Cheaper repairs, forever.", 5),
                    RP(w, "nitro", "Nitro", "vehicle.speed", "sparkplug1", "Speed, forever.", 2),
                    RP(w, "dry_tank", "Dry Tank", "vehicle.fuel", "lowgradefuel", "Fuel, forever.", 3),
                    RP(w, "roll_cage", "Roll Cage", "vehicle.armor", "sheetmetal", "Vehicle armour, forever.", 3),
                    RP(w, "spare_keys", "Spare Keys", "lockpick", "electric.switch", "Locks, forever.", 3),
                    RP(w, "road_rep", "Road Rep", "rep.bonus", "carburetor2", "More REP, forever.", 2)),

                RT(m, "Machine Shop", "Crafting", "hammer", "Weapons, clothes, power", "Measure twice, cut once.", 1, new[] {
                    RS(m, "bench_hand", "Bench Hand", 1, 0, "", "craft.speed", "hammer", "Craft a little faster.", 3, 5, 0),
                    RS(m, "gunsmith", "Gunsmith", 1, 1, "Weaponsmith", "craft.refund", "pistol.revolver", "Chance to save materials on guns.", 3, 3, 0),
                    RS(m, "needlework", "Needlework", 1, 2, "Tailor", "craft.refund", "sewingkit", "Chance to save cloth.", 3, 3, 0),
                    RS(m, "wiring", "Wiring", 1, 3, "Electrician", "craft.refund", "electric.switch", "Chance to save parts.", 3, 3, 0),
                    RS(m, "tinker", "Tinker", 1, 4, "", "repair.cost", "gears", "Cheaper repairs.", 3, 10, 0),
                    RS(m, "apprentice", "Apprentice", 1, 5, "", "job.bonus", "note", "Faster job progress.", 3, 5, 0),
                    RS(m, "assembly_line", "Assembly Line", 2, 1, "", "craft.speed", "workbench1", "Craft faster.", 3, 5, 0, "bench_hand:3"),
                    RS(m, "armorer", "Armorer", 2, 2, "Weaponsmith", "job.bonus", "rifle.semiauto", "Weaponsmith job XP.", 3, 5, 0, "gunsmith:2"),
                    RS(m, "tailor_shop", "Tailor Shop", 2, 3, "Tailor", "job.bonus", "tarp", "Tailor job XP.", 3, 5, 0, "needlework:2"),
                    RS(m, "sparky", "Sparky", 2, 4, "Electrician", "job.bonus", "electric.battery.rechargable.small", "Electrician job XP.", 3, 5, 0, "wiring:2"),
                    RS(m, "foreman", "Foreman", 2, 5, "", "rep.bonus", "workbench2", "Crafting pays more REP.", 3, 3, 0, "apprentice:3"),
                    RS(m, "master_craft", "Master Craftsman", 4, 2, "", "craft.refund", "workbench3", "Often craft for free.", 1, 10, 0, "assembly_line:3") },
                    RP(m, "quick_build", "Quick Build", "craft.speed", "hammer", "Craft speed, forever.", 3),
                    RP(m, "scrap_saver", "Scrap Saver", "craft.refund", "scrap", "Refund chance, forever.", 2),
                    RP(m, "journeyman", "Journeyman", "job.bonus", "note", "Job XP, forever.", 3),
                    RP(m, "fix_it", "Fix It", "repair.cost", "gears", "Repairs, forever.", 5),
                    RP(m, "shop_rep", "Shop Rep", "rep.bonus", "workbench2", "More REP, forever.", 2),
                    RP(m, "masterwork", "Masterwork", "craft.refund", "workbench3", "Refund chance, forever.", 2)),

                RT(c, "Crew", "Team", "tool.binoculars", "Team, gang, trade", "Nobody survives alone.", 1, new[] {
                    RS(c, "work_crew", "Work Crew", 1, 0, "", "rep.bonus", "paper", "More REP for all work.", 3, 2, 0),
                    RS(c, "trusty", "Trusty", 1, 1, "", "team.rep", "note", "Share REP with your team.", 3, 5, 0),
                    RS(c, "trader", "Trader", 1, 2, "", "trade.fee", "scrap", "Lower gang market fees.", 3, 5, 0),
                    RS(c, "buddy", "Buddy System", 1, 3, "", "heal.bonus", "bandage", "Heal teammates more.", 3, 10, 0),
                    RS(c, "gang_ties", "Gang Ties", 1, 4, "", "gang.rep", "paper", "Gang contributions count more.", 3, 10, 0),
                    RS(c, "smooth_talk", "Smooth Talk", 1, 5, "", "search.evade", "note", "Talk your way past guards.", 3, 5, 0),
                    RS(c, "shot_caller", "Shot Caller", 2, 1, "", "team.rep", "note", "Bigger REP share.", 3, 5, 0, "trusty:3"),
                    RS(c, "fence", "Fence", 2, 2, "", "trade.fee", "scrap", "Even lower market fees.", 3, 5, 0, "trader:3"),
                    RS(c, "field_kit", "Field Kit", 2, 3, "", "heal.bonus", "largemedkit", "Big team heals.", 3, 10, 0, "buddy:2"),
                    RS(c, "made_man", "Made Man", 2, 4, "", "gang.rep", "paper", "The gang notices you.", 3, 10, 0, "gang_ties:3"),
                    RS(c, "alibi", "Alibi", 2, 5, "", "search.evade", "note", "Guards believe you.", 3, 5, 0, "smooth_talk:2"),
                    RS(c, "kingmaker", "Kingmaker", 4, 2, "", "rep.bonus", "paper", "Everyone wants you on their crew.", 1, 10, 0, "shot_caller:3") },
                    RP(c, "loyal", "Loyal", "team.rep", "note", "REP share, forever.", 3),
                    RP(c, "middleman", "Middleman", "trade.fee", "scrap", "Fees, forever.", 3),
                    RP(c, "patch_kit", "Patch Kit", "heal.bonus", "bandage", "Healing, forever.", 5),
                    RP(c, "respect", "Respect", "gang.rep", "paper", "Gang weight, forever.", 5),
                    RP(c, "good_word", "Good Word", "search.evade", "note", "Guard searches, forever.", 3),
                    RP(c, "big_name", "Big Name", "rep.bonus", "paper", "More REP, forever.", 2)),

                RT(b, "Breakout", "Demolition", "explosive.satchel", "Raids, locks, explosives", "Every wall has a weak spot.", 1, new[] {
                    RS(b, "breacher", "Breacher", 1, 0, "", "damage.explosive", "explosive.satchel", "Explosives hit buildings harder.", 3, 5, 0),
                    RS(b, "picklock", "Picklock", 1, 1, "", "lockpick", "keycard_green", "More time in the lockpick game.", 3, 5, 0),
                    RS(b, "quiet_feet", "Quiet Feet", 1, 2, "", "raid.quiet", "shoes.boots", "Raid alerts go out later.", 3, 10, 0),
                    RS(b, "satchel_man", "Satchel Man", 1, 3, "", "damage.explosive", "explosive.satchel", "Satchels and charges hit harder.", 3, 4, 0),
                    RS(b, "demo_crafter", "Demo Crafter", 1, 4, "", "craft.refund", "explosives", "Save materials on explosives.", 3, 3, 0),
                    RS(b, "ladder_rat", "Ladder Rat", 1, 5, "", "loot.extra", "ladder.wooden.wall", "Find more in raided rooms.", 3, 3, 0),
                    RS(b, "wall_breaker", "Wall Breaker", 2, 1, "", "damage.explosive", "explosive.timed", "Walls come down faster.", 3, 5, 0, "breacher:3"),
                    RS(b, "master_key", "Master Key", 2, 2, "", "lockpick", "keycard_blue", "Locks barely slow you down.", 4, 5, 0, "picklock:3"),
                    RS(b, "ghost", "Ghost", 2, 3, "", "raid.quiet", "hazmatsuit", "Nobody hears you coming.", 3, 10, 0, "quiet_feet:2"),
                    RS(b, "blaster", "Blaster", 2, 4, "", "damage.explosive", "ammo.rocket.basic", "Big booms.", 3, 5, 0, "satchel_man:3"),
                    RS(b, "loot_runner", "Loot Runner", 2, 5, "", "loot.extra", "box.wooden.large", "Grab more on the way out.", 3, 5, 0, "ladder_rat:2"),
                    RS(b, "houdini", "Houdini", 4, 2, "", "lockpick", "keycard_red", "No lock holds you.", 1, 15, 0, "master_key:4") },
                    RP(b, "shaped_charge", "Shaped Charge", "damage.explosive", "explosive.timed", "Explosive damage, forever.", 3),
                    RP(b, "light_touch", "Light Touch", "lockpick", "keycard_green", "Lockpicking, forever.", 3),
                    RP(b, "silent", "Silent", "raid.quiet", "shoes.boots", "Quiet raids, forever.", 5),
                    RP(b, "bomb_maker", "Bomb Maker", "craft.refund", "explosives", "Explosive refunds, forever.", 3),
                    RP(b, "climber", "Climber", "loot.extra", "ladder.wooden.wall", "Loot, forever.", 3),
                    RP(b, "big_haul", "Big Haul", "rep.bonus", "box.wooden.large", "More REP, forever.", 2)),

                RT(h, "APS", "Homestead", "lock.code", "Apartment size, storage, building", "Home is a cell with a view.", 30, new[] {
                    RS(h, "cheap_rent", "Cheap Rent", 1, 0, "", "rent.discount", "lock.code", "Pay a little less rent.", 3, 3, 30),
                    RS(h, "footlocker", "Footlocker", 1, 1, "", "storage.extra", "box.wooden", "More apartment storage.", 3, 10, 30),
                    RS(h, "bars", "Reinforced Bars", 1, 2, "", "damage.taken", "door.hinged.metal", "Safer at home.", 3, 2, 30),
                    RS(h, "floor_plan", "Floor Plan", 1, 3, "", "apt.squares", "building.planner", "A bigger room: more floor squares to draw.", 3, 4, 5),
                    RS(h, "early_riser", "Early Riser", 1, 4, "", "bag.cooldown", "sleepingbag", "Back on your feet sooner.", 3, 10, 30),
                    RS(h, "alarm", "Alarm Wire", 1, 5, "", "raid.quiet", "tincan.alarm", "Raids on you are spotted sooner.", 3, 10, 30),
                    RS(h, "landlord_friend", "Landlord's Friend", 2, 1, "", "rent.discount", "paper", "Even less rent.", 3, 3, 0, "cheap_rent:3"),
                    RS(h, "stash", "Stash", 2, 2, "", "storage.extra", "box.wooden.large", "Much more storage.", 3, 10, 0, "footlocker:2"),
                    RS(h, "fortress", "Fortress", 2, 3, "", "damage.taken", "door.double.hinged.metal", "Home is safe.", 3, 3, 0, "bars:3"),
                    RS(h, "homebody", "Homebody", 2, 4, "", "heal.bonus", "bed", "Heal better at home.", 3, 10, 0, "early_riser:2"),
                    RS(h, "watchdog", "Watchdog", 2, 5, "", "raid.quiet", "electric.hbhfsensor", "Nobody sneaks in.", 3, 10, 0, "alarm:2"),
                    RS(h, "mason", "Mason", 2, 0, "", "build.tier", "hammer", "Build and upgrade your room in stone, then metal, then HQM.", 3, 1, 5),
                    RS(h, "penthouse", "Penthouse", 4, 2, "", "rent.discount", "lock.code", "Live like the warden.", 1, 15, 0, "landlord_friend:3") },
                    RP(h, "rent_control", "Rent Control", "rent.discount", "lock.code", "Rent, forever.", 3),
                    RP(h, "hoarder", "Hoarder", "storage.extra", "box.wooden.large", "Storage, forever.", 5),
                    RP(h, "deadbolt", "Deadbolt", "damage.taken", "door.hinged.metal", "Less damage, forever.", 2),
                    RP(h, "nest", "Nest", "heal.bonus", "bed", "Healing, forever.", 5),
                    RP(h, "light_sleeper", "Light Sleeper", "bag.cooldown", "sleepingbag", "Bag cooldown, forever.", 5),
                    RP(h, "house_rep", "House Rep", "rep.bonus", "table", "More REP, forever.", 2)),

                RT(x, "Contraband", "Explorer", "map", "Black market, loot, smuggling", "What guards don't see can't hurt them.", 1, new[] {
                    RS(x, "pockets", "Deep Pockets", 1, 0, "", "search.evade", "burlap.trousers", "Guards find less on you.", 3, 5, 0),
                    RS(x, "dumpster", "Dumpster Diver", 1, 1, "", "loot.extra", "box.wooden", "More from trash and bins.", 3, 3, 0),
                    RS(x, "runner", "Runner", 1, 2, "", "rep.bonus", "shoes.boots", "Exploring pays REP.", 3, 2, 0),
                    RS(x, "fixer", "Fixer", 1, 3, "", "trade.fee", "scrap", "Black market deals cost less.", 3, 5, 0),
                    RS(x, "map_reader", "Map Reader", 1, 4, "", "loot.extra", "map", "You know where the loot is.", 3, 3, 0),
                    RS(x, "lookout_x", "Lookout", 1, 5, "", "search.evade", "tool.binoculars", "See guards first.", 3, 5, 0),
                    RS(x, "smuggler", "Smuggler", 2, 1, "", "search.evade", "burlap.trousers", "Contraband slips past.", 3, 5, 0, "pockets:3"),
                    RS(x, "treasure", "Treasure Hunter", 2, 2, "", "loot.extra", "box.wooden.large", "Rare finds.", 3, 5, 0, "dumpster:2"),
                    RS(x, "backroom", "Backroom Guide", 2, 3, "", "rep.bonus", "map", "The backrooms pay you back.", 3, 3, 0, "runner:2"),
                    RS(x, "connect", "The Connect", 2, 4, "", "trade.fee", "scrap", "Best prices in the city.", 3, 5, 0, "fixer:3"),
                    RS(x, "cartographer", "Cartographer", 2, 5, "", "loot.extra", "map", "Every crate counts.", 3, 3, 0, "map_reader:2"),
                    RS(x, "untouchable", "Untouchable", 4, 2, "", "search.evade", "burlap.trousers", "Guards wave you through.", 1, 20, 0, "smuggler:3") },
                    RP(x, "false_bottom", "False Bottom", "search.evade", "burlap.trousers", "Guard searches, forever.", 3),
                    RP(x, "trash_king", "Trash King", "loot.extra", "box.wooden", "Loot, forever.", 3),
                    RP(x, "street_rep", "Street Rep", "rep.bonus", "shoes.boots", "More REP, forever.", 2),
                    RP(x, "plug", "The Plug", "trade.fee", "scrap", "Fees, forever.", 3),
                    RP(x, "pathfinder", "Pathfinder", "loot.extra", "map", "Loot, forever.", 2),
                    RP(x, "ghost_x", "Ghost", "search.evade", "tool.binoculars", "Guard searches, forever.", 2)),
            };
        }

