        // Quests: one engine for story missions, NPC favours, job quests and the missions board. A quest is objectives grouped in
        // steps; a CHOICE step splits it into branch a (lawful) and b (crooked). Progress comes from QuestEvent (other modules),
        // talking to NPCs and a 2 s tick (VISIT spots, HOLD, markers, HUD). It also owns the player's path, -100 crooked .. +100 lawful.
        class QOpt { public string Id = "", Label = "", Branch = ""; }
        class QObj
        {
            public int Step, Amount = 1, AmountMax; public string Type = "TALK", Target = "", Label = "", Branch = "", Give = "";
            public float X, Y, Z, Radius; public List<QOpt> Options = new List<QOpt>(); public bool Hidden;
        }
        class QReward { public string Type = "MONEY", Item = "", Branch = ""; public int Amount, Days; }
        class QuestDef
        {
            public string Id = "", Title = "", Description = "", Intro = "", Thanks = "", TurnIn = "giver", Category = "delivery", Job = "", PathReq = "any", Next = "";
            public List<string> Givers = new List<string>(), Requires = new List<string>(), RequiresFlags = new List<string>(), AutoBranch = new List<string>();
            public bool Board, Enabled = true, Repeatable, Abortable = true; public int Difficulty = 1, TimeLimitMin, MinLevel; public float CooldownHours = 24f;
            public List<QObj> Objectives = new List<QObj>(); public List<QReward> Rewards = new List<QReward>();
            [JsonExtensionData] public Dictionary<string, JToken> Extra = new Dictionary<string, JToken>();   // "Intro:<flag>" variants
        }
        class QuestFile { public List<QuestDef> Quests = new List<QuestDef>(); }
        class StoryFile
        {
            public string KeyName = "Moe's key ring (C-14 spare)"; public int RobSeconds = 300, EscapeMeters = 50, StashCash = 300, BreakInStars = 2, BreakInFine = 150, CaughtJailSeconds = 120;
            public List<string> StashItems = new List<string> { "scrap:40", "cloth:30", "bandage:2" };
            public int BribeSeenChance = 30, CuffRadius = 5;
            public List<float[]> RizzoSpots = new List<float[]>();
        }
        QuestFile questData; StoryFile storyData;
        List<QuestDef> quests { get { return questData.Quests; } }
        static readonly string[] ObjTypes = { "GATHER", "TALK", "DELIVER", "KILL", "VISIT", "USE_PROP", "CRAFT", "LOOT", "LEVEL", "RENT", "CHOICE", "HOLD", "WAGE", "JOB", "PERMIT", "PLACE" };
        static readonly string[] RewTypes = { "ITEM", "MONEY", "REP", "XP", "FAVOUR", "PERMIT", "PATH", "FLAG", "TITLE", "CLEARSTARS" };
        const int Ready = 999;   // step value: everything done, go back to the turn-in NPC

        void QuestsInit()
        {
            QuestsLoad();
            Route("quests", (p, a) => { var v = QV(p); if (Arg(a, 0) == "job") { v.AvailFilter = "job"; Open(p, "quest_log_avail"); return; } v.AvailFilter = ""; var t = TrackedQuest(p); v.Sel = t != null ? t.Id : ""; Open(p, "quest_log"); });
            Route("quest", CmdQuest); Route("missions", CmdMissions);
            Route("questdone", (p, a) => { lastDone[p.userID] = new DoneView { Id = quests.Count > 0 ? quests[0].Id : "", Branch = "a", Rep = 120, Path = 40 }; Open(p, "quest_done"); }, true);   // admin preview of the popup
            Route("questadmin", (p, a) => { var v = QA(p); if (v.Draft == null && quests.Count > 0) QaLoad(v, quests[0]); Open(p, "quest_admin"); }, true);
            Route("qa", CmdQa, true); Route("story", CmdStory, true); Route("path", CmdPath, true);
            Fill("quest_log", FillQuestLog); Fill("quest_log_avail", FillQuestAvail); Fill("quest_log_done", FillQuestDone); Fill("quest_offer", FillOffer);
            Fill("quest_done", FillDoneCard); Fill("quest_hud", FillQuestHud); Fill("npc_missions", FillMissions); Fill("quest_admin", FillQa);
        }
        void QuestsLoad()
        {
            questData = Load<QuestFile>("quests");
            if (questData.Quests.Count == 0) { questData.Quests = QuestPresets(); Save("quests", questData); }
            storyData = Load<StoryFile>("story"); Save("story", storyData);
            foreach (var n in npcData.Npcs) n.Quests = quests.Where(q => q.Givers.Contains(n.Id)).Select(q => q.Id).ToList();
        }
        void QuestsSave(bool force) { if (force) Save("quests", questData); Save("story", storyData); }
        void QuestsStart() { }
        QuestDef QDef(string id) { return quests.FirstOrDefault(x => x.Id == id); }
        int questsToday { get { var since = Now() - 86400; return pf.P.Values.Sum(d => d.Completed.Values.Count(t => t > since)); } }

        // ---------- path
        static string PathKey(int path) { return path >= 30 ? "lawful" : path <= -30 ? "crooked" : "grey"; }
        string PathLabel(ulong id) { return PathKey(D(id).Path); }
        bool PathOk(ulong id, string req)
        {
            var k = PathLabel(id);
            switch (req) { case "lawful": return k == "lawful"; case "crooked": return k == "crooked"; case "notlawful": return k != "lawful"; case "notcrooked": return k != "crooked"; default: return true; }
        }
        void PathAdd(BasePlayer p, int n, string why)
        {
            if (p == null || n == 0) return;
            var d = D(p); var old = d.Path; d.Path = Mathf.Clamp(d.Path + n, -100, 100); if (d.Path == old) return;
            d.PathLog.Insert(0, Now() + "|" + (n > 0 ? "+" : "") + n + "|" + why); if (d.PathLog.Count > 20) d.PathLog.RemoveAt(20);
            Interface.CallHook("OnBcPathChanged", p, old, d.Path, why);
            if (PathKey(old) != PathKey(d.Path)) { Msg(p, "Your path is now <color=" + (d.Path >= 30 ? "#3ddc84" : d.Path <= -30 ? "#ef4444" : "#8b929c") + ">" + Up(PathKey(d.Path)) + "</color>. People will notice."); HudDirty(p); }
        }

        // ---------- the engine
        int Need(QActive q, QuestDef def, int i) { return i < q.Rolled.Count && q.Rolled[i] > 0 ? q.Rolled[i] : Math.Max(1, def.Objectives[i].Amount); }
        int Prog(QActive q, int i) { return i < q.Progress.Count ? q.Progress[i] : 0; }
        bool ObjOn(QActive q, QObj o) { return o.Branch == "" || o.Branch == q.Branch; }
        IEnumerable<int> StepObjs(QActive q, QuestDef def) { for (int i = 0; i < def.Objectives.Count; i++) if (def.Objectives[i].Step == q.Step && ObjOn(q, def.Objectives[i])) yield return i; }
        bool ObjDone(QActive q, QuestDef def, int i) { return Prog(q, i) >= Need(q, def, i); }
        string TurnInNpc(QActive q, QuestDef def) { return def.TurnIn == "auto" ? "" : def.TurnIn == "giver" || def.TurnIn == "" ? (q.Giver != "" ? q.Giver : def.Givers.FirstOrDefault() ?? "") : def.TurnIn; }
        string QuestBlock(BasePlayer p, QuestDef def, bool ignoreSlot = false)
        {
            var d = D(p);
            if (!def.Enabled) return "Not open";
            if (d.Level < def.MinLevel) return "Needs LV " + def.MinLevel;
            if (def.Job != "" && d.Job != def.Job) return "Needs the " + JobName(def.Job) + " job";
            if (!PathOk(p.userID, def.PathReq)) return def.PathReq == "lawful" || def.PathReq == "notcrooked" ? "Lawful players only" : "Not for straight arrows";
            var miss = def.Requires.FirstOrDefault(r => !d.Completed.ContainsKey(r)); if (miss != null) { var m = QDef(miss); return "Finish " + (m != null ? m.Title : miss) + " first"; }
            if (def.RequiresFlags.Any(f => !d.Flags.Contains(f))) return "Not yet";
            if (d.Active.Any(x => x.Id == def.Id)) return "Already active";
            long done; if (d.Completed.TryGetValue(def.Id, out done)) { if (!def.Repeatable) return "Done"; var left = done + (long)(def.CooldownHours * 3600) - Now(); if (left > 0) return "Again in " + Dur(left); }
            long failed; if (d.Failed.TryGetValue(def.Id, out failed) && Now() - failed < 600) return "Try again in " + Dur(failed + 600 - Now());
            if (!ignoreSlot)
            {
                if (def.Board && d.Active.Any(x => x.Board)) return "One mission at a time";
                if (!def.Board && d.Active.Count(x => !x.Board) >= cfg.MaxActiveQuests) return "Quest log full (" + cfg.MaxActiveQuests + ")";
            }
            return null;
        }
        QActive StartQuest(BasePlayer p, QuestDef def, string giver, bool force = false)
        {
            if (!force) { var block = QuestBlock(p, def); if (block != null) { Msg(p, def.Title + ": " + block + "."); return null; } }
            var d = D(p); var q = new QActive { Id = def.Id, Giver = giver ?? "", Started = Now(), Board = def.Board, StepStarted = Now() };
            foreach (var o in def.Objectives) { q.Progress.Add(0); q.Rolled.Add(o.AmountMax > o.Amount ? UnityEngine.Random.Range(o.Amount, o.AmountMax + 1) : o.Amount); }
            q.Step = def.Objectives.Count > 0 ? def.Objectives.Min(o => o.Step) : Ready;
            if (def.TimeLimitMin > 0) q.Deadline = Now() + def.TimeLimitMin * 60L;
            d.Active.Add(q);
            if (!def.Board && (d.Tracked == "" || !d.Active.Any(x => x.Id == d.Tracked))) d.Tracked = def.Id;
            // taken face to face: the opening "talk to" is already done
            if (!string.IsNullOrEmpty(giver) && Dist(p.transform.position, NpcPos(giver)) < 6f)
                for (int i = 0; i < def.Objectives.Count; i++) { var o = def.Objectives[i]; if (o.Step == q.Step && o.Type == "TALK" && o.Target == giver) { q.Progress[i] = 1; p.ChatMessage("<color=#f5c518>" + NpcName(giver) + "</color>: " + IntroFor(p, def)); } }
            Interface.CallHook("OnBcQuestStarted", p, def.Id);
            Msg(p, "<color=#f5c518>" + (def.Board ? "Mission" : "Quest") + " started: " + def.Title + "</color>  " + StepText(p, q, def));
            StepBegan(p, q, def);
            Advance(p, q, def);
            return q;
        }
        // a step just started: hand out its items, open a choice, place Rizzo
        void StepBegan(BasePlayer p, QActive q, QuestDef def)
        {
            q.StepStarted = Now(); q.HoldFor = 0;
            foreach (var i in StepObjs(q, def).ToList())
            {
                var o = def.Objectives[i];
                if (o.Give != "" && Prog(q, i) == 0) { var g = o.Give.Split('|'); var sn = g[0]; if (CountItem(p, sn) < Need(q, def, i)) Give(p, sn, Need(q, def, i) - CountItem(p, sn), 0, g.Length > 1 ? g[1] : null); }
                if (o.Type == "CHOICE" && Prog(q, i) == 0) timer.Once(0.5f, () => { if (p != null && p.IsConnected) OpenChoice(p, def.Id); });
                if ((o.Type == "TALK" || o.Type == "HOLD") && o.Target == "npc_rizzo") RizzoPlace(p);
                if (o.Type == "LEVEL") q.Progress[i] = D(p).Level;
            }
            QuestMarkers(p);
        }
        void Advance(BasePlayer p, QActive q, QuestDef def)
        {
            for (int guard = 0; guard < 20 && q.Step != Ready; guard++)
            {
                var objs = StepObjs(q, def).ToList();
                if (objs.Count > 0 && !objs.All(i => ObjDone(q, def, i))) break;
                var old = q.Step;
                var next = def.Objectives.Where(o => o.Step > q.Step && ObjOn(q, o)).Select(o => o.Step).DefaultIfEmpty(Ready).Min();
                if (objs.Count > 0) StoryStepDone(p, q, def, old);
                if (!p.IsConnected || !D(p).Active.Contains(q)) return;   // the story handler finished it
                q.Step = next;
                if (next == Ready)
                {
                    var turnin = TurnInNpc(q, def);
                    var lastTalk = objs.Any(i => (def.Objectives[i].Type == "TALK" || def.Objectives[i].Type == "DELIVER") && (def.Objectives[i].Type == "DELIVER" || def.Objectives[i].Target == turnin));
                    if (turnin == "" || lastTalk || def.AutoBranch.Contains(q.Branch)) { CompleteQuest(p, q, def); return; }
                    Msg(p, def.Title + ": all done. Go back to " + NpcName(turnin) + ".");
                }
                else { Msg(p, "<color=#3ddc84>Step done.</color> " + StepText(p, q, def)); Interface.CallHook("OnBcQuestProgress", p, def.Id, q.Step); StepBegan(p, q, def); }
            }
            QuestHudUpdate(p); RefreshQuestMenus(p);
        }
        void RefreshQuestMenus(BasePlayer p) { foreach (var m in new[] { "quest_log", "npc_missions", "hub" }) Refresh(p, m); }
        string NpcName(string id) { var n = NpcById(id); return n != null ? n.Name : id; }
        void CompleteQuest(BasePlayer p, QActive q, QuestDef def)
        {
            var d = D(p); d.Active.Remove(q);
            if (d.Tracked == def.Id) d.Tracked = d.Active.FirstOrDefault(x => !x.Board)?.Id ?? "";
            var before = d.Path; var repBefore = d.Rep;
            GiveRewards(p, def, q.Branch);
            if (def.Id == "m2_catch" && q.Branch == "a" && d.Flags.Contains("m1.stole")) { d.Crimes.RemoveAll(c => c.Key == "story.m1"); Msg(p, "Sgt. Okafor: \"That C-14 file? Lost it.\""); }
            foreach (var o in def.Objectives.Where(o => o.Give.StartsWith("door.key"))) TakeItem(p, "door.key", Math.Min(CountItem(p, "door.key"), 1));
            d.Completed[def.Id] = Now(); int t; d.Times.TryGetValue(def.Id, out t); d.Times[def.Id] = t + 1;
            lastDone[p.userID] = new DoneView { Id = def.Id, Branch = q.Branch, Rep = d.Rep - repBefore, Path = d.Path - before };
            Interface.CallHook("OnBcQuestDone", p, def.Id, q.Branch);
            QuestMarkers(p); QuestHudUpdate(p);
            CloseTop(p); Open(p, "quest_done");
            if (def.Id == "m1_key") { var m2 = QDef("m2_catch"); if (m2 != null) { Msg(p, "Sgt. Okafor wants a word."); MarkerShow(p, NpcPos("npc_sgt_okafor"), "quest", 600f); } }
            else if (def.Next != "") { var nx = QDef(def.Next); if (nx != null && QuestBlock(p, nx) == null) timer.Once(2f, () => { if (p == null || !p.IsConnected) return; if (nx.Givers.Count == 0) StartQuest(p, nx, ""); else { offers[p.userID] = new OfferView { Id = nx.Id, Mode = "offer" }; Open(p, "quest_offer"); } }); }
        }
        void GiveRewards(BasePlayer p, QuestDef def, string branch)
        {
            var d = D(p);
            foreach (var r in def.Rewards.Where(r => r.Branch == "" || r.Branch == branch))
            {
                switch (r.Type)
                {
                    case "MONEY": GiveCash(p, r.Amount, "quest"); break;
                    case "REP": AddRep(p, r.Amount, "quest"); break;
                    case "XP": if (d.Job != "") JobXp(p, d.Job, r.Amount); break;
                    case "ITEM": Give(p, r.Item, Math.Max(1, r.Amount)); break;
                    case "FAVOUR": d.Favours = Math.Min(99, d.Favours + Math.Max(1, r.Amount)); break;
                    case "PERMIT": { Permit own; var start = d.Permits.TryGetValue(r.Item, out own) ? Math.Max(Now(), own.Expires) : Now(); d.Permits[r.Item] = new Permit { Bought = Now(), Expires = start + Math.Max(1, r.Days) * 86400L }; break; }
                    case "PATH": PathAdd(p, r.Amount, def.Title); break;
                    case "FLAG": d.Flags.Add(r.Item); break;
                    case "TITLE": if (!d.Titles.Contains(r.Item)) d.Titles.Add(r.Item); d.Title = r.Item; break;
                    case "CLEARSTARS": d.Stars = 0; d.Bounty = 0; LawHud(p); break;
                }
            }
        }
        void FailQuest(BasePlayer p, QActive q, QuestDef def, string why)
        {
            var d = D(p); d.Active.Remove(q); d.Failed[def.Id] = Now(); if (d.Tracked == def.Id) d.Tracked = "";
            Interface.CallHook("OnBcQuestFailed", p, def.Id);
            Msg(p, "<color=#ef4444>" + def.Title + " failed:</color> " + why);
            QuestMarkers(p); QuestHudUpdate(p); RefreshQuestMenus(p);
        }

        // ---------- events from the other modules
        static bool TargetMatch(string want, string got, string type)
        {
            if (want == "" || want == got) return true;
            foreach (var w in want.Split('|'))
            {
                if (w == got || (w.EndsWith("*") && got.StartsWith(w.Substring(0, w.Length - 1)))) return true;
                if (type == "KILL" && w.Length >= 4 && got.Contains(w)) return true;   // "scientist" matches scientistnpc_roam
            }
            return false;
        }
        void QuestEvent(BasePlayer p, string type, string target, int n)
        {
            if (p == null || !Real(p)) return;
            var d = D(p); if (d.Active.Count == 0) return;
            var t = type == "PROP" ? "USE_PROP" : type;
            foreach (var q in d.Active.ToList())
            {
                var def = QDef(q.Id); if (def == null) continue; bool hit = false;
                foreach (var i in StepObjs(q, def))
                {
                    var o = def.Objectives[i]; if (o.Type != t) continue;
                    if (t == "KILL" && o.Target.StartsWith("npc:")) { var nd = NpcById(target); if (nd == null || nd.Role != o.Target.Substring(4)) continue; }
                    else if (t == "LEVEL") { int lv; if (int.TryParse(target, out lv)) { q.Progress[i] = lv; hit = true; } continue; }
                    else if (!TargetMatch(o.Target, target ?? "", t)) continue;
                    if (q.Progress[i] >= Need(q, def, i)) continue;
                    q.Progress[i] = Math.Min(Need(q, def, i), q.Progress[i] + Math.Max(1, n)); hit = true;
                }
                if (hit) { if (type == "USE_PROP" || type == "PROP") StoryProp(p, q, def); Advance(p, q, def); }
            }
        }
        bool QuestWants(BasePlayer p, string type, string id, string tag)
        {
            var t = type == "PROP" ? "USE_PROP" : type;
            foreach (var q in D(p).Active) { var def = QDef(q.Id); if (def == null) continue; foreach (var i in StepObjs(q, def)) { var o = def.Objectives[i]; if (o.Type == t && !ObjDone(q, def, i) && (TargetMatch(o.Target, id ?? "", t) || (!string.IsNullOrEmpty(tag) && TargetMatch(o.Target, tag, t)))) return true; } }
            return false;
        }
        bool QuestSeesNpc(BasePlayer p, string npcId)
        {
            var d = D(p); if (npcId == "npc_rizzo" && d.Flags.Contains("rizzo_contact")) return true;
            foreach (var q in d.Active) { var def = QDef(q.Id); if (def == null) continue; if (StepObjs(q, def).Any(i => def.Objectives[i].Target == npcId) || (q.Step == Ready && TurnInNpc(q, def) == npcId)) return true; }
            return false;
        }
        void OnLootEntity(BasePlayer p, BaseEntity e)
        {
            if (!Real(p) || e == null || e.net == null) return;
            var d = D(p); if (d.Active.Count == 0) return;
            var name = e.ShortPrefabName ?? ""; var id = e.net.ID.Value;
            if (d.Trash.Contains(id)) return;
            foreach (var q in d.Active.ToList())
            {
                var def = QDef(q.Id); if (def == null) continue;
                foreach (var i in StepObjs(q, def).ToList())
                {
                    var o = def.Objectives[i];
                    if (o.Type != "LOOT" || !o.Target.StartsWith("container:") || ObjDone(q, def, i) || !name.Contains(o.Target.Substring(10))) continue;
                    d.Trash.Add(id); if (d.Trash.Count > 60) d.Trash.RemoveAt(0);
                    q.Progress[i]++; Msg(p, (o.Label != "" ? o.Label : "Searched") + " (" + q.Progress[i] + "/" + Need(q, def, i) + ")");
                    if (ObjDone(q, def, i)) NextTick(() => { if (p != null) p.EndLooting(); });
                    Advance(p, q, def); return;
                }
            }
        }
        void OnBcJobPaid(BasePlayer p, string job, int pay) { QuestEvent(p, "WAGE", job, 1); }

        // talking to an NPC: TALK and DELIVER objectives, turn-ins, open choices and story offers. True = the talk was used.
        bool QuestsTalk(BasePlayer p, NpcDef n)
        {
            var d = D(p); bool used = false;
            foreach (var q in d.Active.ToList())
            {
                var def = QDef(q.Id); if (def == null) continue;
                if (q.Step == Ready && TurnInNpc(q, def) == n.Id) { CompleteQuest(p, q, def); return true; }
                bool hit = false;
                foreach (var i in StepObjs(q, def).ToList())
                {
                    var o = def.Objectives[i]; if (ObjDone(q, def, i)) continue;
                    if (o.Type == "CHOICE" && (q.Giver == n.Id || def.Givers.Contains(n.Id))) { OpenChoice(p, def.Id); return true; }
                    if (o.Type == "TALK" && o.Target == n.Id)
                    {
                        if (def.Id == "first_paycheck" && d.Job == "") { NpcSay(p, n, "Take a job first. Then we talk pay."); Open(p, "prof_jobs"); return true; }
                        q.Progress[i] = 1; hit = true;
                        NpcSay(p, n, o.Step == def.Objectives.Min(x => x.Step) && def.Givers.Contains(n.Id) ? IntroFor(p, def) : o.Label != "" ? o.Label + "." : "Good.");
                    }
                    else if (o.Type == "DELIVER" && TurnInNpc(q, def) == n.Id)
                    {
                        var have = CountMatching(p, o.Target); var need = Need(q, def, i) - q.Progress[i];
                        if (have <= 0) { NpcSay(p, n, "Bring me " + need + " " + ItemName(o.Target) + "."); used = true; continue; }
                        var give = Math.Min(have, need); TakeMatching(p, o.Target, give); q.Progress[i] += give; hit = true;
                        NpcSay(p, n, q.Progress[i] >= Need(q, def, i) ? "That's all of it." : "That's " + q.Progress[i] + " of " + Need(q, def, i) + ".");
                    }
                }
                if (hit) { used = true; Advance(p, q, def); if (Top(p) != null) return true; }
            }
            if (used) return true;
            // story givers push their quest straight away
            var offer = QuestOfferFor(p, n.Id);
            if (offer != null && QDef(offer).Category == "story") { offers[p.userID] = new OfferView { Id = offer, Mode = "offer", Giver = n.Id }; Open(p, "quest_offer"); return true; }
            return false;
        }
        void NpcSay(BasePlayer p, NpcDef n, string line) { p.ChatMessage("<color=#f5c518>" + n.Name + "</color>: " + line); }
        string IntroFor(BasePlayer p, QuestDef def)
        {
            foreach (var f in D(p).Flags) { JToken t; if (def.Extra != null && def.Extra.TryGetValue("Intro:" + f, out t)) return (string)t; }
            return def.Intro != "" ? def.Intro : def.Description;
        }
        // a quest this NPC can offer now (not board missions), or null
        string QuestOfferFor(BasePlayer p, string npcId)
        {
            var declined = DeclinedAt(p, npcId);
            var q = quests.FirstOrDefault(x => !x.Board && x.Givers.Contains(npcId) && QuestBlock(p, x) == null && !declined.Contains(x.Id));
            return q != null ? q.Id : null;
        }
        readonly Dictionary<string, long> declinedAt = new Dictionary<string, long>();
        HashSet<string> DeclinedAt(BasePlayer p, string npc) { var pre = p.userID + "|" + npc + "|"; return new HashSet<string>(declinedAt.Where(kv => kv.Key.StartsWith(pre) && Now() - kv.Value < 300).Select(kv => kv.Key.Substring(pre.Length))); }
        static string ItemName(string sn) { if (sn.EndsWith("*")) return sn.TrimEnd('*', '.'); var d = ItemManager.FindItemDefinition(sn); return d != null ? d.displayName.english : sn; }
        int CountMatching(BasePlayer p, string target) { return AllItems(p).Where(it => TargetMatch(target, it.info.shortname, "DELIVER")).Sum(it => it.amount); }
        void TakeMatching(BasePlayer p, string target, int n)
        {
            foreach (var it in AllItems(p).Where(x => TargetMatch(target, x.info.shortname, "DELIVER")).ToList())
            {
                if (n <= 0) break; var k = Math.Min(n, it.amount); n -= k;
                if (k >= it.amount) { it.RemoveFromContainer(); it.Remove(); } else { it.amount -= k; it.MarkDirty(); }
            }
        }

        // ---------- text helpers shared with the hub and HUDs
        string ObjText(BasePlayer p, QActive q, QuestDef def, int i)
        {
            var o = def.Objectives[i]; var need = Need(q, def, i);
            if (o.Label != "") return o.Label;
            switch (o.Type)
            {
                case "TALK": return "Talk to " + NpcName(o.Target);
                case "DELIVER": return "Bring " + need + " " + ItemName(o.Target) + " to " + NpcName(TurnInNpc(q, def));
                case "GATHER": return "Gather " + need + " " + (o.Target == "" ? "resources" : ItemName(o.Target));
                case "CRAFT": return "Craft " + need + " " + ItemName(o.Target);
                case "KILL": return "Take down " + need + " " + o.Target.Replace("npc:", "");
                case "VISIT": return o.Target.StartsWith("away:") ? "Get " + (int)o.Radius + " m away from " + ZoneName(o.Target.Substring(5)) : "Go to " + (o.Target != "" ? ZoneName(o.Target) : "the marked spot");
                case "USE_PROP": return "Use " + need + " " + o.Target;
                case "LEVEL": return "Reach level " + need;
                case "RENT": return "Rent a cell or flat";
                case "HOLD": return "Stay close to " + NpcName(o.Target);
                case "WAGE": return "Earn a wage";
                default: return o.Type.ToLowerInvariant();
            }
        }
        string StepText(BasePlayer p, QActive q, QuestDef def)
        {
            if (q.Step == Ready) return "Return to " + NpcName(TurnInNpc(q, def));
            var objs = StepObjs(q, def).Where(i => !ObjDone(q, def, i)).ToList(); if (objs.Count == 0) return "";
            var i0 = objs[0]; var need = Need(q, def, i0);
            return ObjText(p, q, def, i0) + (need > 1 ? " (" + Prog(q, i0) + "/" + need + ")" : "");
        }
        KeyValuePair<int, int> StepProgress(QActive q, QuestDef def)
        {
            if (q.Step == Ready) return new KeyValuePair<int, int>(1, 1);
            int have = 0, need = 0; foreach (var i in StepObjs(q, def)) { need += Need(q, def, i); have += Math.Min(Prog(q, i), Need(q, def, i)); }
            return new KeyValuePair<int, int>(have, Math.Max(1, need));
        }
        int QuestPct(QActive q, QuestDef def)
        {
            var steps = def.Objectives.Where(o => ObjOn(q, o)).Select(o => o.Step).Distinct().OrderBy(x => x).ToList(); if (steps.Count == 0) return 100;
            if (q.Step == Ready) return 100;
            var at = steps.IndexOf(q.Step); var sp = StepProgress(q, def);
            return (int)(100.0 * (Math.Max(0, at) + (double)sp.Key / sp.Value) / steps.Count);
        }
        static string RewardText(QReward r)
        {
            switch (r.Type)
            {
                case "MONEY": return Money(r.Amount); case "REP": return r.Amount + " REP"; case "XP": return r.Amount + " job XP";
                case "ITEM": return r.Amount + " " + ItemName(r.Item); case "FAVOUR": return r.Amount + " favour" + (r.Amount == 1 ? "" : "s");
                case "PERMIT": return r.Item + " permit " + r.Days + "d"; case "PATH": return (r.Amount > 0 ? "+" + r.Amount + " lawful" : -r.Amount + " crooked");
                case "TITLE": return "title \"" + r.Item + "\""; case "CLEARSTARS": return "clean record"; default: return "";
            }
        }
        IEnumerable<QReward> RewardsFor(QuestDef def, string branch) { return def.Rewards.Where(r => r.Branch == "" || r.Branch == (branch == "" ? "a" : branch)); }
        string RewardLine(QuestDef def, string branch) { return string.Join("  ·  ", RewardsFor(def, branch).Where(r => r.Type != "FLAG").Select(RewardText).Where(s => s != "").ToArray()); }
        List<QuestDef> BoardFor(BasePlayer p) { return quests.Where(x => x.Board && QuestBlock(p, x, true) == null).ToList(); }
        QActive TrackedQuest(BasePlayer p) { var d = D(p); return d.Active.FirstOrDefault(x => x.Id == d.Tracked && !x.Board) ?? d.Active.FirstOrDefault(x => !x.Board); }

        // where the current step points (for markers, the HUD distance and the tracker)
        Vector3? QuestTarget(BasePlayer p, QActive q, QuestDef def)
        {
            if (q.Step == Ready) { var t = TurnInNpc(q, def); return t != "" ? NpcPos(t) : (Vector3?)null; }
            foreach (var i in StepObjs(q, def))
            {
                if (ObjDone(q, def, i)) continue; var o = def.Objectives[i];
                switch (o.Type)
                {
                    case "TALK": case "HOLD": { var v = NpcPos(o.Target); if (v != Vector3.zero) return v; break; }
                    case "DELIVER": { var v = NpcPos(TurnInNpc(q, def)); if (v != Vector3.zero) return v; break; }
                    case "VISIT":
                        if (o.Target.StartsWith("away:")) break;
                        if (o.Target == "") return new Vector3(o.X, o.Y, o.Z);
                        { var z = zones.FirstOrDefault(x => x.Id == o.Target); if (z != null && ZoneReady(z)) return z.Centre; if (o.Target == "m1_flat") { var s = NearestProp(p, "m1-stash"); if (s.HasValue) return s; } }
                        break;
                    case "USE_PROP": { var s = NearestProp(p, o.Target); if (s.HasValue) return s; break; }
                    case "LOOT":
                        if (o.Target.StartsWith("container:")) { var c = NearestContainer(p, o.Target.Substring(10)); if (c.HasValue) return c; }
                        break;
                }
            }
            return null;
        }
        Vector3? NearestProp(BasePlayer p, string def)
        {
            var pos = p.transform.position; Vector3? best = null; float bd = float.MaxValue;
            foreach (var s in propSpots.Values) { var pd = propData.Defs.FirstOrDefault(x => x.Id == s.Def); if (s.Def != def && (pd == null || pd.Tag != def)) continue; var dd = (s.Pos - pos).sqrMagnitude; if (dd < bd) { bd = dd; best = s.Pos; } }
            return best;
        }
        Vector3? NearestContainer(BasePlayer p, string part)
        {
            var list = new List<LootContainer>(); Vis.Entities(p.transform.position, 80f, list); var d = D(p);
            var c = list.Where(x => x != null && x.net != null && (x.ShortPrefabName ?? "").Contains(part) && !d.Trash.Contains(x.net.ID.Value)).OrderBy(x => (x.transform.position - p.transform.position).sqrMagnitude).FirstOrDefault();
            return c != null ? c.transform.position : (Vector3?)null;
        }
        void QuestMarkers(BasePlayer p)
        {
            var d = D(p); var t = TrackedQuest(p); var b = d.Active.FirstOrDefault(x => x.Board);
            Action<QActive, string> mark = (q, kind) =>
            {
                var def = q != null ? QDef(q.Id) : null; var pos = def != null ? QuestTarget(p, q, def) : null;
                if (pos.HasValue && d.TrackOn) MarkerShow(p, pos.Value, "quest", 600f); else MarkerHide(p, kind);
            };
            if (t != null || b != null) mark(t ?? b, "quest"); else MarkerHide(p, "quest");
        }
        TrackInfo BoardTrack(BasePlayer p)
        {
            var d = D(p);
            KeyValuePair<string, float> fg;
            if (findGiver.TryGetValue(p.userID, out fg)) { if (fg.Value > Time.realtimeSinceStartup) return new TrackInfo { Title = "FIND: " + NpcName(fg.Key), Step = "Talk to them to take the quest", Pos = NpcPos(fg.Key) }; findGiver.Remove(p.userID); }
            var q = d.Active.FirstOrDefault(x => x.Board); if (q == null || !QV(p).TrackBoard) return null;
            var def = QDef(q.Id); if (def == null) return null;
            var rizzo = StepObjs(q, def).Any(i => def.Objectives[i].Target == "npc_rizzo");
            return new TrackInfo { Title = def.Title, Step = StepText(p, q, def), Pos = QuestTarget(p, q, def), Left = q.Deadline > 0 ? q.Deadline - Now() : 0, Round = rizzo ? 10 : 1, Search = rizzo };
        }
        readonly Dictionary<ulong, KeyValuePair<string, float>> findGiver = new Dictionary<ulong, KeyValuePair<string, float>>();

        // ---------- timers
        int qtick;
        void QuestsTick2()
        {
            qtick++;
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (!Real(p) || p.IsSleeping()) continue; var d = D(p); if (d.Active.Count == 0) { if (Huds(p).Contains("quest_hud")) Close(p, "quest_hud"); continue; }
                var jailed = IsJailed(p.userID);
                foreach (var q in d.Active.ToList())
                {
                    var def = QDef(q.Id); if (def == null) { d.Active.Remove(q); continue; }
                    if (qtick % 5 == 0 && q.Deadline > 0 && Now() > q.Deadline) { if (def.Id == "m1_key" && q.Branch == "b") StoryM1Caught(p, q, def); else FailQuest(p, q, def, "out of time."); continue; }
                    if (jailed) continue;
                    bool hit = false;
                    foreach (var i in StepObjs(q, def).ToList())
                    {
                        var o = def.Objectives[i]; if (ObjDone(q, def, i)) continue;
                        if (o.Type == "VISIT")
                        {
                            if (o.Target.StartsWith("away:"))
                            {
                                var z = zones.FirstOrDefault(x => x.Id == o.Target.Substring(5)); Vector3? c = z != null && ZoneReady(z) ? z.Centre : o.Target == "away:m1_flat" ? NearestProp(p, "m1-stash") : null;
                                if (!c.HasValue || Dist(p.transform.position, c.Value) >= Math.Max(10f, o.Radius)) { q.Progress[i] = Need(q, def, i); hit = true; }
                            }
                            else if (o.Target == "" && o.Radius > 0 && Dist(p.transform.position, new Vector3(o.X, o.Y, o.Z)) <= o.Radius) { q.Progress[i] = Need(q, def, i); hit = true; }
                            else if (o.Target != "" && !ZoneExists(o.Target)) { var s = o.Target == "m1_flat" ? NearestProp(p, "m1-stash") : null; if (s.HasValue && Dist(p.transform.position, s.Value) < 12f) { q.Progress[i] = Need(q, def, i); hit = true; } }   // zone not drawn yet: near the stash counts
                            else if (o.Target != "" && InZone(p, o.Target)) { q.Progress[i] = Need(q, def, i); hit = true; }
                        }
                        else if (o.Type == "HOLD")
                        {
                            var at = NpcPos(o.Target); var r = o.Radius > 0 ? o.Radius : storyData.CuffRadius;
                            if (at != Vector3.zero && Dist(p.transform.position, at) <= r) { q.Progress[i] = Math.Min(Need(q, def, i), q.Progress[i] + 2); GameTip(p, "Cuffing... " + Math.Max(0, Need(q, def, i) - q.Progress[i]) + " s", 2.2f); hit = true; }
                            else if (q.Progress[i] > 0) StoryBolted(p, q, def, i);
                        }
                    }
                    if (hit) { if (def.Id == "m1_key" && q.Step == 3 && q.Branch == "b") Msg(p, "You're in. Find the stash."); Advance(p, q, def); }
                }
                if (qtick % 3 == 0) QuestMarkers(p);
                QuestHudUpdate(p);
            }
        }
        void QuestsTick60() { foreach (var k in declinedAt.Where(kv => Now() - kv.Value > 300).Select(kv => kv.Key).ToList()) declinedAt.Remove(k); }
        void QuestsIntake(BasePlayer p) { var m1 = QDef("m1_key"); if (cfg.AutoStartM1 && m1 != null && QuestBlock(p, m1) == null) StartQuest(p, m1, "npc_old_moe"); }
        void QuestsReady(BasePlayer p) { var d = D(p); if (d.IntakeDone) QuestsIntake(p); QuestMarkers(p); QuestHudUpdate(p); }
        void QuestHudUpdate(BasePlayer p)
        {
            if (p == null || !p.IsConnected) return;
            var d = D(p); if (d.HudOff || TrackedQuest(p) == null || !d.TrackOn) { Close(p, "quest_hud"); return; }
            Open(p, "quest_hud");
        }

        // ---------- story handler: the special bits of the two start missions
        void StoryStepDone(BasePlayer p, QActive q, QuestDef def, int step)
        {
            if (def.Id == "m1_key" && step == 1) { Msg(p, "You found Moe's keys. Tag: C-14 spare."); }
            if (def.Id == "m2_catch" && step == 3 && q.Branch == "b" && UnityEngine.Random.Range(0, 100) < storyData.BribeSeenChance)
            { StoryStars(p, 1, "Taking a bribe", 150, "story.m2"); D(p).Flags.Add("m2.seen"); }
        }
        void StoryProp(BasePlayer p, QActive q, QuestDef def)
        {
            if (def.Id != "m1_key" || q.Branch != "b" || q.Step != 4) return;
            GiveCash(p, storyData.StashCash, "stash");
            foreach (var s in storyData.StashItems) { var kv = s.Split(':'); int n; Give(p, kv[0], kv.Length > 1 && int.TryParse(kv[1], out n) ? n : 1); }
            StoryStars(p, storyData.BreakInStars, "Burglary (C-14)", storyData.BreakInFine, "story.m1");
            Msg(p, "A neighbour saw you. Get out: " + storyData.EscapeMeters + " m from the flat.");
        }
        // stars from a story beat: always seen, shown on the crime alert
        void StoryStars(BasePlayer p, int stars, string label, int fine, string key)
        {
            var d = D(p); d.Stars = Math.Min(cfg.MaxStars, d.Stars + stars); d.CrimeCount++;
            d.Crimes.Insert(0, new CrimeRec { T = Now(), Key = key, Label = label, Zone = ZoneName(TopZoneOf(p) ?? ""), Witness = "a neighbour", Stars = stars, Fine = fine });
            alertsFor[p.userID] = new AlertView { Label = label, Witness = "Seen by a neighbour", Mode = "SEEN", Sev = Math.Min(3, stars + 1), Added = stars, Rep = 0 };
            Popup(p, "crime_alert", 6f); LawHud(p); HudDirty(p);
        }
        void StoryM1Caught(BasePlayer p, QActive q, QuestDef def)
        {
            var d = D(p); d.Active.Remove(q);
            Msg(p, "<color=#ef4444>Sloppy.</color> The guards caught you near C-14.");
            AddRep(p, 60, "quest"); PathAdd(p, -25, "caught at C-14"); d.Flags.Add("m1.stole"); d.Flags.Add("m1.caught");
            if (!d.Titles.Contains("Sloppy Burglar")) d.Titles.Add("Sloppy Burglar"); d.Title = "Sloppy Burglar";
            TakeItem(p, "door.key", Math.Min(1, CountItem(p, "door.key")));
            d.Completed[def.Id] = Now(); d.Times[def.Id] = 1; if (d.Tracked == def.Id) d.Tracked = "";
            Jail(p, storyData.CaughtJailSeconds, "the guards");
            Interface.CallHook("OnBcQuestDone", p, def.Id, "caught");
            Msg(p, "Sgt. Okafor wants a word when you're out."); QuestMarkers(p); QuestHudUpdate(p);
        }
        void StoryBolted(BasePlayer p, QActive q, QuestDef def, int i)
        {
            q.Progress[i] = 0; Msg(p, "<color=#ef4444>Rizzo bolted!</color> Find him again.");
            var talk = def.Objectives.FindIndex(o => o.Type == "TALK" && o.Target == "npc_rizzo"); if (talk >= 0) { q.Progress[talk] = 0; q.Step = def.Objectives[talk].Step; }
            RizzoPlace(p, true); QuestMarkers(p);
        }
        // Rizzo stands at a random dock spot; hidden from everyone not looking for him
        void RizzoPlace(BasePlayer p, bool move = false)
        {
            var d = NpcById("npc_rizzo"); if (d == null) return;
            if (d.Placed && !move) { NpcRt n; if (!npcLive.TryGetValue(d.Id, out n) || n.Body == null) NpcSpawn(d); return; }
            Vector3 at;
            if (storyData.RizzoSpots.Count > 0) { var s = storyData.RizzoSpots[UnityEngine.Random.Range(0, storyData.RizzoSpots.Count)]; at = new Vector3(s[0], s[1], s[2]); }
            else { var z = zones.FirstOrDefault(x => x.Id == "riverside_docks"); at = z != null && ZoneReady(z) ? z.Centre : p.transform.position + p.eyes.BodyForward() * 25f; }
            d.X = at.x; d.Y = at.y; d.Z = at.z; NpcRespawn(d);
        }
        void CmdStory(BasePlayer p, string[] a)
        {
            switch (Arg(a, 0))
            {
                case "rizzo":
                    if (Arg(a, 1) == "add") { var v = p.transform.position; storyData.RizzoSpots.Add(new[] { v.x, v.y, v.z }); Save("story", storyData); Msg(p, "Rizzo spot " + storyData.RizzoSpots.Count + " added."); }
                    else if (Arg(a, 1) == "clear") { storyData.RizzoSpots.Clear(); Save("story", storyData); Msg(p, "Rizzo spots cleared."); }
                    else Msg(p, storyData.RizzoSpots.Count + " Rizzo spots. /story rizzo add | clear");
                    return;
                case "reset":
                {
                    var t = FindOnline(Arg(a, 1)); if (t == null) { Msg(p, "/story reset <player> [m1|m2]"); return; }
                    var d = D(t); var which = Arg(a, 2);
                    foreach (var id in new[] { "m1_key", "m2_catch" }) { if (which == "m2" && id == "m1_key") continue; if (which == "m1" && id == "m2_catch") continue; d.Active.RemoveAll(x => x.Id == id); d.Completed.Remove(id); d.Times.Remove(id); d.Failed.Remove(id); }
                    d.Flags.RemoveWhere(f => f.StartsWith("m1.") || f.StartsWith("m2.") || f == "rizzo_contact"); if (which != "m2") d.Trash.Clear();
                    Msg(p, "Story reset for " + t.displayName + "."); QuestsIntake(t); return;
                }
                case "done":
                {
                    var t = FindOnline(Arg(a, 1)); var def = QDef(Arg(a, 2) == "m2" ? "m2_catch" : "m1_key"); if (t == null || def == null) { Msg(p, "/story done <player> <m1|m2> <a|b>"); return; }
                    var d = D(t); d.Active.RemoveAll(x => x.Id == def.Id);
                    var q = new QActive { Id = def.Id, Branch = Arg(a, 3, "a") }; d.Active.Add(q); CompleteQuest(t, q, def); Msg(p, def.Title + " done for " + t.displayName + " (" + q.Branch + ")."); return;
                }
                case "who":
                    Msg(p, string.Join("\n", BasePlayer.activePlayerList.Where(Real).Select(x => { var q = D(x).Active.FirstOrDefault(y => y.Id == "m1_key" || y.Id == "m2_catch"); return x.displayName + ": " + (q != null ? q.Id + " step " + (q.Step == Ready ? "turn-in" : q.Step.ToString()) + (q.Branch != "" ? " (" + q.Branch + ")" : "") : D(x).Completed.ContainsKey("m2_catch") ? "story done" : "-"); }).ToArray()));
                    return;
            }
            Msg(p, "/story rizzo add|clear, /story reset <player> [m1|m2], /story done <player> <m1|m2> <a|b>, /story who");
        }
        void CmdPath(BasePlayer p, string[] a)
        {
            var t = FindOnline(Arg(a, 1)); int n;
            if (Arg(a, 0) != "set" || t == null || !int.TryParse(Arg(a, 2), out n)) { Msg(p, "/path set <player> <-100..100>"); return; }
            PathAdd(t, n - D(t).Path, "admin"); Msg(p, t.displayName + " path: " + D(t).Path + " (" + PathLabel(t.userID) + ").");
        }

        // ---------- player commands
        class QuestView { public string Sel = "", AvailSel = "", DoneSel = "", AvailFilter = "", MissionFilter = "", Arm = ""; public long ArmAt; public bool TrackBoard = true; public List<string> Rows = new List<string>(); }
        class OfferView { public string Id = "", Mode = "offer", Giver = ""; }
        class DoneView { public string Id = "", Branch = ""; public long Rep; public int Path; }
        readonly Dictionary<ulong, QuestView> qviews = new Dictionary<ulong, QuestView>();
        readonly Dictionary<ulong, OfferView> offers = new Dictionary<ulong, OfferView>();
        readonly Dictionary<ulong, DoneView> lastDone = new Dictionary<ulong, DoneView>();
        QuestView QV(BasePlayer p) { QuestView v; if (!qviews.TryGetValue(p.userID, out v)) qviews[p.userID] = v = new QuestView(); return v; }
        void OpenChoice(BasePlayer p, string id) { offers[p.userID] = new OfferView { Id = id, Mode = "choice" }; Open(p, "quest_offer"); }
        void CmdQuest(BasePlayer p, string[] a)
        {
            var d = D(p); var v = QV(p); var id = Arg(a, 1); var def = QDef(id); var q = d.Active.FirstOrDefault(x => x.Id == id);
            switch (Arg(a, 0))
            {
                case "select":
                {
                    var i = ArgInt(a, 1, -1); if (i < 0 || i >= v.Rows.Count) return;
                    var top = Top(p); if (top == "quest_log_avail") v.AvailSel = v.Rows[i]; else if (top == "quest_log_done") v.DoneSel = v.Rows[i]; else v.Sel = v.Rows[i];
                    RefreshTop(p); return;
                }
                case "track":
                    if (q == null) return;
                    if (q.Board) { v.TrackBoard = !v.TrackBoard; Refresh(p, "npc_missions"); }
                    else if (d.Tracked == id && d.TrackOn) { d.TrackOn = false; Msg(p, "Tracking off."); }
                    else { d.Tracked = id; d.TrackOn = true; Msg(p, "Tracking " + def.Title + "."); }
                    QuestMarkers(p); QuestHudUpdate(p); Refresh(p, "quest_log"); return;
                case "waypoint":
                {
                    if (q == null || def == null) return; var t = QuestTarget(p, q, def);
                    if (!t.HasValue) { Msg(p, "This step can be done anywhere."); return; }
                    MarkerShow(p, t.Value, "goal", 120f); Msg(p, "Marked for 2 minutes: " + (int)Dist(p.transform.position, t.Value) + " m " + Compass(p.transform.position, t.Value) + "."); return;
                }
                case "abandon":
                    if (q == null || def == null) return;
                    if (!def.Abortable || def.Category == "story") { Msg(p, "This one can't be dropped."); return; }
                    if (v.Arm != id || Now() - v.ArmAt > 5) { v.Arm = id; v.ArmAt = Now(); Msg(p, "Click ABANDON again within 5 s to drop " + def.Title + "."); return; }
                    v.Arm = ""; d.Active.Remove(q); d.Failed[id] = Now(); if (d.Tracked == id) d.Tracked = "";
                    Msg(p, def.Title + " dropped. You can take it again in 10 minutes."); QuestMarkers(p); QuestHudUpdate(p); RefreshTop(p); return;
                case "findgiver":
                {
                    if (def == null || def.Givers.Count == 0) { Msg(p, "Anyone can start this one."); return; }
                    var g = def.Givers.Where(x => NpcById(x) != null && NpcById(x).Placed).OrderBy(x => Dist(p.transform.position, NpcPos(x))).FirstOrDefault();
                    if (g == null) { Msg(p, NpcName(def.Givers[0]) + " isn't in town yet."); return; }
                    findGiver[p.userID] = new KeyValuePair<string, float>(g, Time.realtimeSinceStartup + 120f);
                    MarkerShow(p, NpcPos(g), "goal", 120f); Open(p, "npc_tracker"); Msg(p, NpcName(g) + " is marked (" + (int)Dist(p.transform.position, NpcPos(g)) + " m)."); return;
                }
                case "offer": if (def == null) return; offers[p.userID] = new OfferView { Id = id, Mode = "offer", Giver = talkWith.ContainsKey(p.userID) ? talkWith[p.userID] : "" }; Open(p, "quest_offer"); return;
                case "read": { if (QV(p).AvailSel == "") return; offers[p.userID] = new OfferView { Id = QV(p).AvailSel, Mode = "offer" }; Open(p, "quest_offer"); return; }
                case "accept":
                {
                    if (def == null) return;
                    OfferView ov; offers.TryGetValue(p.userID, out ov); if (ov != null && ov.Mode == "preview") { Msg(p, "Preview only."); return; }
                    string giver = "";
                    if (def.Givers.Count > 0 && def.Board) giver = def.Givers[0];
                    else if (def.Givers.Count > 0)
                    {
                        giver = def.Givers.FirstOrDefault(g => Dist(p.transform.position, NpcPos(g)) < 6f) ?? (ov != null && def.Givers.Contains(ov.Giver) ? ov.Giver : null);
                        if (giver == null) { Msg(p, "Talk to " + NpcName(def.Givers[0]) + " to take this."); CmdQuest(p, new[] { "findgiver", id }); return; }
                    }
                    if (StartQuest(p, def, giver) != null) { CloseTop(p); if (def.Board) { v.TrackBoard = true; Open(p, "npc_tracker"); } }
                    return;
                }
                case "decline":
                {
                    OfferView ov; if (offers.TryGetValue(p.userID, out ov) && ov.Giver != "") declinedAt[p.userID + "|" + ov.Giver + "|" + id] = Now();
                    CloseTop(p); return;
                }
                case "choose":
                {
                    if (q == null || def == null) return;
                    var ci = StepObjs(q, def).FirstOrDefault(i => def.Objectives[i].Type == "CHOICE" && !ObjDone(q, def, i));
                    var co = def.Objectives.ElementAtOrDefault(ci); if (co == null || co.Type != "CHOICE") return;
                    var opt = co.Options.FirstOrDefault(o => o.Id == Arg(a, 2)); if (opt == null) return;
                    q.Branch = opt.Branch; q.Progress[ci] = 1; d.Branches[def.Id] = opt.Branch;
                    if (def.Id == "m1_key" && opt.Branch == "b") q.Deadline = Now() + storyData.RobSeconds;
                    CloseTop(p); Msg(p, "You chose: " + opt.Label + ".");
                    Advance(p, q, def); return;
                }
            }
        }
        void CmdMissions(BasePlayer p, string[] a)
        {
            var v = QV(p); var d = D(p);
            switch (Arg(a, 0))
            {
                case "filter": v.MissionFilter = Arg(a, 1); break;
                case "giver": v.MissionFilter = "giver:" + Arg(a, 1); break;
                case "all": v.MissionFilter = ""; break;
                case "accept": CmdQuest(p, new[] { "accept", Arg(a, 1) }); if (!d.Active.Any(x => x.Board && x.Id == Arg(a, 1))) Refresh(p, "npc_missions"); return;
                case "track": { var q = d.Active.FirstOrDefault(x => x.Board); if (q == null) { Msg(p, "No active mission."); return; } v.TrackBoard = !v.TrackBoard; if (v.TrackBoard) Open(p, "npc_tracker"); else Close(p, "npc_tracker"); break; }
                case "abandon":
                {
                    var q = d.Active.FirstOrDefault(x => x.Board); if (q == null) return;
                    if (v.Arm != "board" || Now() - v.ArmAt > 5) { v.Arm = "board"; v.ArmAt = Now(); Msg(p, "Click ABANDON again within 5 s."); return; }
                    v.Arm = ""; d.Active.Remove(q); d.Failed[q.Id] = Now(); Msg(p, "Mission dropped."); QuestMarkers(p); break;
                }
                default: v.MissionFilter = ""; break;
            }
            Open(p, "npc_missions"); Refresh(p, "npc_missions");
        }

        // ---------- fillers
        void FillRewards(View v, IEnumerable<QReward> rs, string[][] slots, string[] rep, string[] cash)
        {
            var list = rs.ToList(); int k = 0;
            foreach (var r in list.Where(r => r.Type == "ITEM" || r.Type == "PERMIT" || r.Type == "FAVOUR" || r.Type == "XP"))
            {
                if (k >= slots.Length) break; var s = slots[k++];
                v.Item(s[1], r.Type == "ITEM" ? r.Item : r.Type == "PERMIT" ? "note" : r.Type == "FAVOUR" ? "blueprintbase" : "research.table");
                v.Text(s[2], r.Type == "PERMIT" ? r.Days + "d" : r.Type == "XP" ? r.Amount + "xp" : "x" + Math.Max(1, r.Amount));
            }
            for (; k < slots.Length; k++) v.Hidden(slots[k][0]);
            var repN = list.Where(r => r.Type == "REP").Sum(r => r.Amount); var cashN = list.Where(r => r.Type == "MONEY").Sum(r => r.Amount);
            if (repN > 0) v.Text(rep[1], "+" + repN); else v.Hidden(rep[0]);
            if (cashN > 0) v.Text(cash[1], Money(cashN)); else v.Hidden(cash[0]);
        }
        void Pips(View v, string[] ids, int n) { for (int i = 0; i < ids.Length; i++) v.Color(ids[i], i < n ? COrange : "1 1 1 0.12"); }
        void FillObjRows(BasePlayer p, View v, QActive q, QuestDef def, string[][] rows, bool live)
        {
            var objs = new List<int>(); for (int i = 0; i < def.Objectives.Count; i++) { var o = def.Objectives[i]; if (o.Hidden && (q == null || o.Step > q.Step)) continue; if (q != null && !ObjOn(q, o)) continue; if (q == null && o.Branch == "b") continue; objs.Add(i); }
            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r]; if (r >= objs.Count) { v.Hidden(row[0]); continue; }
                var i = objs[r]; var o = def.Objectives[i]; var need = q != null ? Need(q, def, i) : Math.Max(1, o.Amount);
                var have = q != null ? (live ? Math.Min(Prog(q, i), need) : need) : 0;
                v.Text(row[1], q != null ? ObjText(p, q, def, i) : (o.Label != "" ? o.Label : o.Type.ToLowerInvariant() + " " + o.Target));
                if (row.Length > 2 && row[2] != "") v.Text(row[2], q == null ? "x" + (o.AmountMax > o.Amount ? o.Amount + "-" + o.AmountMax : need.ToString()) : have + "/" + need).TextColor(row[2], q != null && have >= need ? CGreen : CWhite);
                if (row.Length > 3 && row[3] != "") v.Bar(row[3], q != null ? (double)have / need : 0);
            }
        }
        string GiverLine(QuestDef def, QActive q) { var g = q != null && q.Giver != "" ? q.Giver : def.Givers.FirstOrDefault(); if (g == null) return "From the city"; var z = TopZoneAt(NpcPos(g)); return "Given by " + NpcName(g) + (z != null ? " - " + ZoneName(z) : ""); }
        string TurnInHint(QActive q, QuestDef def) { var t = q != null ? TurnInNpc(q, def) : def.TurnIn == "auto" ? "" : def.TurnIn == "giver" ? def.Givers.FirstOrDefault() ?? "" : def.TurnIn; return t == "" ? "Completes on its own" : "Turn in to " + NpcName(t) + "\nwhen done"; }
        void QuestTabs(BasePlayer p, View v, string[] tabs, int on, string tag)
        {
            for (int i = 0; i < 3; i++) v.Color(tabs[i], Tab(i == on));
            v.Text(tag, "LV " + D(p).Level);
        }
        void FillQuestLog(BasePlayer p, View v)
        {
            var d = D(p); var qv = QV(p); var act = d.Active.ToList();
            QuestTabs(p, v, new[] { "k3foq4", "fxa8eq", "idwe7r" }, 0, "fkr692");
            v.Text("9r87jj", d.Active.Count(x => !x.Board) + " ACTIVE - MAX " + cfg.MaxActiveQuests + (act.Any(x => x.Board) ? "  +  1 MISSION" : ""));
            var rows = new[] { new[] { "xaiiyx", "7nboyr", "c0xogy", "hvfnzp", "5c4m3d", "pwh46k", "i0pn2b", "wlz0d4" }, new[] { "p9vgme", "u3fk7f", "4hjr46", "6qhsls", "hytg0i", "1qsxbi", "5oum97", "5n2xed" },
                               new[] { "ojnq79", "qwxf30", "bbzbul", "0eolyb", "sw9tf8", "dq7st2", "j76m5g", "qko56q" }, new[] { "tyicdd", "800rjp", "9gkc9t", "wculnd", "6er0d0", "w6t3dc", "r3a6em", "rvqmrq" } };
            qv.Rows = act.Select(x => x.Id).ToList();
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; if (i >= act.Count) { v.Hidden(r[0]); continue; }
                var q = act[i]; var def = QDef(q.Id); if (def == null) { v.Hidden(r[0]); continue; }
                var pct = QuestPct(q, def);
                v.Command(r[0], "bcp.c quest select " + i).Text(r[1], def.Title + (q.Board ? "  (mission)" : "")).Text(r[2], q.Giver != "" ? "From " + NpcName(q.Giver) : "From the city").Text(r[3], pct + "%");
                Pips(v, new[] { r[4], r[5], r[6] }, def.Difficulty); v.Bar(r[7], pct / 100.0);
            }
            var sel = act.FirstOrDefault(x => x.Id == qv.Sel) ?? TrackedQuest(p) ?? act.FirstOrDefault();
            if (sel == null) { v.Hidden("eptfwn"); v.Text("azzxvk", "No active quests: see AVAILABLE, or ask around town"); return; }
            var sd = QDef(sel.Id); qv.Sel = sel.Id;
            v.Text("mny820", Up(sd.Title)).Text("kj9f0b", GiverLine(sd, sel)).Text("46vn0g", Cut(sd.Description, 220));
            Pips(v, new[] { "5t7mn5", "k98edh", "bsvq8s" }, sd.Difficulty);
            var objs = Enumerable.Range(0, sd.Objectives.Count).Where(i => ObjOn(sel, sd.Objectives[i])).ToList();
            v.Text("5h30oa", (sel.Step == Ready ? objs.Count : objs.Count(i => ObjDone(sel, sd, i))) + " of " + objs.Count + " done" + (sel.Deadline > 0 ? "   -   " + Clock(sel.Deadline - Now()) + " left" : ""));
            FillObjRows(p, v, sel, sd, new[] { new[] { "jcz1v1", "wms06l", "zeg9gq", "bbcwti" }, new[] { "cyh4ur", "oh5yck", "8yhzxz", "z8mgfk" }, new[] { "wdws9t", "oezt71", "wkza2i", "" }, new[] { "inp4b8", "szuhxr", "r6e9ju", "" } }, true);
            v.Hidden("fgtf9u");
            FillRewards(v, RewardsFor(sd, sel.Branch), new[] { new[] { "lamfja", "9faq4b", "fn3q6a" }, new[] { "h0gu4l", "m9huvk", "mp8x90" }, new[] { "70oz6i", "dyo2cs", "vj0uu3" } }, new[] { "vksprm", "3vikkd" }, new[] { "eldwnm", "7h2qy2" });
            v.Text("x27ci0", sel.Step == Ready ? "Ready: go to " + NpcName(TurnInNpc(sel, sd)) : TurnInHint(sel, sd));
            var tracked = sel.Board ? qv.TrackBoard : d.Tracked == sel.Id && d.TrackOn;
            v.Command("kseadl", "bcp.c quest track " + sel.Id).Text("kseadl", "             " + (tracked ? "TRACKING" : "TRACK")).Color("kseadl", tracked ? COn : "0.3 0.3 0.32 1");
            v.Command("z0tpfi", "bcp.c quest waypoint " + sel.Id).Command("mrrzqs", sel.Board ? "bcp.c missions abandon" : "bcp.c quest abandon " + sel.Id);
            if (!sd.Abortable || sd.Category == "story") v.Hidden("mrrzqs");
        }
        void FillQuestAvail(BasePlayer p, View v)
        {
            var qv = QV(p); var d = D(p);
            QuestTabs(p, v, new[] { "bzd7fy", "morp69", "ja5p62" }, 1, "kv2zg4");
            // takeable first, then near misses (level within 5 or the other path) so players see what exists
            var list = quests.Where(x => !x.Board && x.Enabled && (qv.AvailFilter == "" || x.Category == qv.AvailFilter) && !d.Active.Any(a => a.Id == x.Id))
                             .Select(x => new { Q = x, B = QuestBlock(p, x, true) })
                             .Where(x => x.B == null || x.B.StartsWith("Needs LV") && x.Q.MinLevel - d.Level <= 5 || x.B.Contains("players only") || x.B.Contains("straight arrows") || x.B.StartsWith("Again in"))
                             .OrderBy(x => x.B == null ? 0 : 1).ThenBy(x => x.Q.MinLevel).Take(6).ToList();
            v.Text("ra0k80", list.Count(x => x.B == null) + " AVAILABLE" + (qv.AvailFilter == "job" ? " - JOB QUESTS" : ""));
            var rows = new[] { new[] { "t3w993", "t8e3sb", "glpgg3", "ndql2w", "bmldur", "45vw4x", "solqw2" }, new[] { "u1wpee", "qyaqyv", "3rdtfv", "lc8usa", "z32i4x", "tv41kd", "cx93rk" },
                               new[] { "cpf4ca", "nhq8y8", "8o4dq4", "cad8x4", "b47jit", "36wp39", "8iwy3s" }, new[] { "xq3fkw", "b5rra6", "2p5wv7", "q99qnj", "rfah9x", "usly3e", "r1as2i" },
                               new[] { "yg9w20", "58cuaw", "cbr6ft", "0oao7o", "34i14h", "4xxrko", "clnask" }, new[] { "wltqk6", "zbz7n1", "hcr7zg", "78inqp", "7e9p5k", "40mfnx", "iga9xs" } };
            qv.Rows = list.Select(x => x.Q.Id).ToList();
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; if (i >= list.Count) { v.Hidden(r[0]); continue; }
                var x = list[i];
                v.Command(r[0], "bcp.c quest select " + i).Text(r[1], x.Q.Title).Text(r[2], x.Q.Givers.Count > 0 ? "From " + NpcName(x.Q.Givers[0]) : "From the city");
                v.Text(r[3], x.B ?? (x.Q.MinLevel > 0 ? "LV " + x.Q.MinLevel + "+" : "Open")).TextColor(r[3], x.B == null ? CGreen : CGrey);
                Pips(v, new[] { r[4], r[5], r[6] }, x.Q.Difficulty);
            }
            var sel = list.FirstOrDefault(x => x.Q.Id == qv.AvailSel) ?? list.FirstOrDefault();
            if (sel == null) { v.Hidden("tvm5c2"); v.Text("bkxmgd", "Nothing new right now. Level up, or check the missions board (/missions)"); return; }
            qv.AvailSel = sel.Q.Id; var sd = sel.Q;
            v.Text("z5o3uy", Up(sd.Title)).Text("xweujs", GiverLine(sd, null)).Text("gi7nj7", Cut(sd.Description, 220)).Text("uua6wf", sel.B ?? "Not started").TextColor("uua6wf", sel.B == null ? CWhite : CYellow);
            Pips(v, new[] { "w3hcc5", "xrosjj", "w177ux" }, sd.Difficulty);
            FillObjRows(p, v, null, sd, new[] { new[] { "eegasg", "7tdajr", "ke3rtx" }, new[] { "w483ht", "4v7ow5", "que40f" }, new[] { "59zyxq", "iz2693", "nozl15" } }, false);
            FillRewards(v, RewardsFor(sd, ""), new[] { new[] { "b30rf7", "r9eih4", "zvwzin" }, new[] { "gmv4u1", "xf2kuo", "id7t7p" }, new[] { "8t4umm", "nfssmk", "3aan10" } }, new[] { "4mxdwy", "zu0gmc" }, new[] { "o5xyeb", "czequh" });
            v.Text("o5bxde", TurnInHint(null, sd));
            v.Command("9si0hj", "bcp.c quest read").Command("rltxun", "bcp.c quest findgiver " + sd.Id);
            if (sd.Givers.Count == 0) v.Hidden("rltxun");
        }
        void FillQuestDone(BasePlayer p, View v)
        {
            var d = D(p); var qv = QV(p);
            QuestTabs(p, v, new[] { "x372n3", "o7nque", "t1qqar" }, 2, "7n04jk");
            var list = d.Completed.OrderByDescending(kv => kv.Value).Select(kv => new { Def = QDef(kv.Key), At = kv.Value }).Where(x => x.Def != null).ToList();
            v.Text("qc9v37", list.Count + " COMPLETED");
            var rows = new[] { new[] { "fmscav", "bhw8tq", "h4g8gg", "uqabvp", "r6w65i", "v9wrj1" }, new[] { "gcvlgo", "tcrs5s", "rf2tiz", "xmwuf8", "otmcyc", "w60iuk" },
                               new[] { "xfhzj8", "xuxt48", "qzqinl", "k24fhy", "6izsx7", "sh5xsn" }, new[] { "6jbv59", "yyd0rs", "rqd4wn", "12j3vf", "s0y4m1", "41rona" } };
            qv.Rows = list.Take(rows.Length).Select(x => x.Def.Id).ToList();
            for (int i = 0; i < rows.Length; i++)
            {
                var r = rows[i]; if (i >= list.Count) { v.Hidden(r[0]); continue; }
                var x = list[i]; int times; d.Times.TryGetValue(x.Def.Id, out times);
                v.Command(r[0], "bcp.c quest select " + i).Text(r[1], x.Def.Title).Text(r[2], "Done " + Ago(x.At) + (times > 1 ? "  x" + times : "") + (x.Def.Givers.Count > 0 ? " - " + NpcName(x.Def.Givers[0]) : ""));
                Pips(v, new[] { r[3], r[4], r[5] }, x.Def.Difficulty);
            }
            var sel = list.FirstOrDefault(x => x.Def.Id == qv.DoneSel) ?? list.FirstOrDefault();
            if (sel == null) { v.Hidden("8kc6ac"); v.Text("zs297j", "Nothing finished yet. Old Moe has a job for you."); return; }
            qv.DoneSel = sel.Def.Id; var sd = sel.Def; string br; d.Branches.TryGetValue(sd.Id, out br); br = br ?? "";
            var fake = new QActive { Id = sd.Id, Branch = br, Step = Ready }; foreach (var o in sd.Objectives) { fake.Progress.Add(o.Amount); fake.Rolled.Add(o.Amount); }
            v.Text("ccp6ru", Up(sd.Title)).Text("3oyv1l", GiverLine(sd, null)).Text("aydkxt", Cut(sd.Description, 220)).Text("a1m31n", "All done" + (br == "a" ? "  -  the honest way" : br == "b" ? "  -  the crooked way" : ""));
            Pips(v, new[] { "u2z1jl", "t5bvbz", "2qzowl" }, sd.Difficulty);
            FillObjRows(p, v, fake, sd, new[] { new[] { "n1arra", "2ljkxd", "w7klsa", "2xqiqv" }, new[] { "ed6z45", "vljuqa", "tga2x1", "wsng95" }, new[] { "0fcn32", "3pirjo", "8cy0g1", "ihjtko" } }, false);
            FillRewards(v, RewardsFor(sd, br), new[] { new[] { "j8t4lq", "rurqo7", "m0nd02" }, new[] { "9hghje", "kfectb", "1obgqm" }, new[] { "0vc34k", "3bey68", "dgknkq" } }, new[] { "dxe8jc", "8tz41g" }, new[] { "eyxz2u", "pr9hrr" });
            var left = sd.Repeatable ? sel.At + (long)(sd.CooldownHours * 3600) - Now() : 0;
            if (!sd.Repeatable) v.Text("iqpvrn", "Once only"); else v.Text("iqpvrn", left > 0 ? "Repeatable in " + Dur(left) : "Can be taken again now");
        }
        void FillOffer(BasePlayer p, View v)
        {
            OfferView ov; offers.TryGetValue(p.userID, out ov);
            QuestDef def; var qa = QA(p);
            if (ov != null && ov.Mode == "preview") def = qa.Draft; else def = ov != null ? QDef(ov.Id) : null;
            if (def == null) { v.Text("jy24kg", "NOTHING TO OFFER").Text("bx18z3", "").HideAll(new[] { "tcfr0l", "rmssmu" }); return; }
            var giver = ov.Giver != "" ? ov.Giver : def.Givers.FirstOrDefault() ?? "";
            var gd = NpcById(giver);
            v.Text("swz02e", gd != null ? gd.Name : "The city").Text("lsk3rt", gd != null ? (RoleName.ContainsKey(gd.Role) ? RoleName[gd.Role].ToLowerInvariant() : gd.Role) + (TopZoneAt(gd.Pos) != null ? ", " + ZoneName(TopZoneAt(gd.Pos)) : "") : def.Category);
            Pips(v, new[] { "9eybt9", "n28ye8", "oiymb8" }, def.Difficulty);
            v.Text("jy24kg", Up(def.Title));
            var q = D(p).Active.FirstOrDefault(x => x.Id == def.Id);
            if (ov.Mode == "choice" && q != null)
            {
                var co = def.Objectives.FirstOrDefault(o => o.Type == "CHOICE" && o.Step == q.Step);
                if (co == null || co.Options.Count < 2) { v.Text("bx18z3", "Nothing to choose."); return; }
                v.Text("3az77i", "MAKE A CHOICE").Text("usiwsn", "There's no going back").Text("bx18z3", "\"" + co.Label + "\"");
                v.Text("9pm3k9", "YOUR OPTIONS");
                FillObjRows(p, v, null, new QuestDef { Objectives = co.Options.Select(o => new QObj { Label = o.Label + (o.Branch == "a" ? "  -  the honest way" : "  -  the crooked way"), Amount = 1 }).ToList() }, new[] { new[] { "5o1eht", "lszgs9", "" }, new[] { "r4xvov", "gyso5k", "" }, new[] { "lnthke", "ugs1y5", "" } }, false);
                v.HideAll(new[] { "1t0m0k", "jm6s18", "shk47e" });
                v.Text("biifr9", "IF YOU " + Up(co.Options[0].Label));
                FillRewards(v, def.Rewards.Where(r => r.Branch == co.Options[0].Branch), new[] { new[] { "eefmlv", "y03rgo", "g0wt9n" }, new[] { "8cxdmb", "t4z0f0", "rvdki5" }, new[] { "kxyp0h", "fyhlko", "4hcz9e" } }, new[] { "bpnrlm", "5igrx9" }, new[] { "okozn9", "oah6qo" });
                v.Text("tcfr0l", "             " + Up(co.Options[0].Label)).Command("tcfr0l", "bcp.c quest choose " + def.Id + " " + co.Options[0].Id);
                v.Text("rmssmu", Up(co.Options[1].Label)).Command("rmssmu", "bcp.c quest choose " + def.Id + " " + co.Options[1].Id).Color("rmssmu", "0.55 0.16 0.16 1");
                return;
            }
            var block = ov.Mode == "preview" ? null : QuestBlock(p, def);
            v.Text("3az77i", def.Board ? "MISSION" : def.Category == "story" ? "STORY" : "NEW JOB").Text("usiwsn", ov.Mode == "preview" ? "Preview: buttons do nothing" : block ?? (def.TimeLimitMin > 0 ? "Time limit " + def.TimeLimitMin + " min" : "Someone wants a favour"));
            v.Text("bx18z3", "\"" + IntroFor(p, def) + "\"");
            FillObjRows(p, v, null, def, new[] { new[] { "5o1eht", "lszgs9", "1t0m0k" }, new[] { "r4xvov", "gyso5k", "jm6s18" }, new[] { "lnthke", "ugs1y5", "shk47e" } }, false);
            FillRewards(v, RewardsFor(def, ""), new[] { new[] { "eefmlv", "y03rgo", "g0wt9n" }, new[] { "8cxdmb", "t4z0f0", "rvdki5" }, new[] { "kxyp0h", "fyhlko", "4hcz9e" } }, new[] { "bpnrlm", "5igrx9" }, new[] { "okozn9", "oah6qo" });
            var near = def.Givers.Count == 0 || def.Givers.Any(g => Dist(p.transform.position, NpcPos(g)) < 6f) || def.Givers.Contains(ov.Giver);
            v.Command("tcfr0l", near ? "bcp.c quest accept " + def.Id : "bcp.c quest findgiver " + def.Id).Text("tcfr0l", "             " + (near ? (def.Board ? "TAKE MISSION" : "ACCEPT JOB") : "FIND GIVER"));
            if (block != null) v.Hidden("tcfr0l");
            v.Command("rmssmu", "bcp.c quest decline " + def.Id);
        }
        void FillDoneCard(BasePlayer p, View v)
        {
            DoneView dv; lastDone.TryGetValue(p.userID, out dv); var def = dv != null ? QDef(dv.Id) : null; if (def == null) return;
            v.Text("xcd0ny", def.Title).Text("o4sxui", "NICE WORK, " + Up(p.displayName) + ".");
            var path = dv.Path == 0 ? "" : "   " + (dv.Path > 0 ? "+" + dv.Path + " LAWFUL" : -dv.Path + " CROOKED");
            v.Text("vdatj8", (dv.Branch == "b" ? "The city will remember this." : def.Thanks != "" ? def.Thanks : "The block won't forget it.") + path);
            FillRewards(v, RewardsFor(def, dv.Branch), new[] { new[] { "04cajq", "bgyvp9", "udxqob" }, new[] { "1nsahq", "e1gte5", "9z9ds0" }, new[] { "lwur8n", "p2w2gu", "o1xv9s" } }, new[] { "pwn3sm", "nscp1b" }, new[] { "tsaxd7", "1en5nr" });
            var li = LevelInfo(p.userID);
            v.Text("w1wwt5", "+" + dv.Rep + " REP").Text("nn9f6h", "LV " + li.Level).Text("ikava1", li.Max ? "MAX" : li.Into.ToString("N0", CultureInfo.InvariantCulture) + " / " + li.Need.ToString("N0", CultureInfo.InvariantCulture));
            v.Text("pjlqqb", li.Max ? "Top level" : (li.Need - li.Into).ToString("N0", CultureInfo.InvariantCulture) + " REP to LV " + (li.Level + 1));
            var frac = li.Max ? 1 : (double)li.Into / Math.Max(1, li.Need); var gained = li.Max ? 0 : (double)Math.Min(li.Into, dv.Rep) / Math.Max(1, li.Need);
            v.Bar("to5t3j", frac).Bar("6nt90o", Math.Max(0, frac - gained));
        }
        void FillQuestHud(BasePlayer p, View v)
        {
            var q = TrackedQuest(p); var def = q != null ? QDef(q.Id) : null; if (def == null) return;
            var t = QuestTarget(p, q, def);
            v.Text("6b3yza", "TRACKED QUEST" + (t.HasValue ? "   " + (int)(Dist(p.transform.position, t.Value) / 10) * 10 + " m " + Compass(p.transform.position, t.Value) : "") + (q.Deadline > 0 ? "   " + Math.Max(0, (q.Deadline - Now()) / 60) + " min" : ""));
            v.Text("xgm1mk", def.Title); Pips(v, new[] { "7ylpob", "kbk48s", "fv0tg6" }, def.Difficulty);
            var rows = new[] { new[] { "t0z1sl", "bcjr7m" }, new[] { "o4j7ol", "1gy05a" }, new[] { "b3e4ul", "6oermz" } };
            var icons = new[] { "i5o4ws", "edbdrq", "hzs190" };
            var objs = q.Step == Ready ? new List<int>() : StepObjs(q, def).ToList();
            for (int i = 0; i < rows.Length; i++)
            {
                if (q.Step == Ready && i == 0) { v.Text(rows[0][0], "Return to " + NpcName(TurnInNpc(q, def))).Text(rows[0][1], "").TextColor(rows[0][0], CYellow); continue; }
                if (i >= objs.Count) { v.Hidden(rows[i][0]).Hidden(rows[i][1]).Hidden(icons[i]); continue; }
                var k = objs[i]; var need = Need(q, def, k); var have = Math.Min(Prog(q, k), need);
                v.Text(rows[i][0], ObjText(p, q, def, k)).Text(rows[i][1], have + "/" + need).TextColor(rows[i][1], have >= need ? CGreen : CWhite);
            }
            var li = LevelInfo(p.userID);
            v.Text("xu0epm", "LV " + li.Level).Text("dn1qk1", D(p).Rep.ToString("N0", CultureInfo.InvariantCulture)).Bar("vx8gjr", li.Max ? 1 : (double)li.Into / Math.Max(1, li.Need));
        }
        void FillMissions(BasePlayer p, View v)
        {
            var qv = QV(p); var d = D(p); var f = qv.MissionFilter;
            var list = BoardFor(p).Where(x => f == "" || (f.StartsWith("giver:") ? x.Givers.Contains(f.Substring(6)) : x.Category == f))
                                  .OrderBy(x => x.Difficulty).ThenByDescending(x => x.Rewards.Where(r => r.Type == "MONEY").Sum(r => r.Amount)).Take(6).ToList();
            v.Text("q2qgyo", f.StartsWith("giver:") ? "Work from " + NpcName(f.Substring(6)) + ". One mission at a time." : "Honest work, mostly. One mission at a time.");
            v.Text("m33qm3", list.Count + " OPEN").Text("b7s805", "Balance  " + Money(d.Cash));
            v.Color("j968x0", Tab(f == "")).Command("j968x0", "bcp.c missions all");
            v.Color("evitwp", Tab(f == "delivery")).Color("6zh1cj", Tab(f == "collect")).Color("51h9hu", Tab(f == "combat"));
            var cards = new[] { new[] { "41iorz", "yj52b2", "2z5c7z", "n1c92p", "oahah1", "2zhqx6", "pohfb6", "sswihb", "n3og2l" }, new[] { "x9guyi", "139tys", "u393rc", "0l4f33", "jnvoec", "kwrvop", "wo2c3o", "xepmx6", "7jyiak" },
                                new[] { "lsljgq", "joufor", "60opru", "4q4hec", "94clf0", "kkvsu4", "htiwnv", "y5rjxo", "t0jbi5" }, new[] { "lqk8q0", "9lh1ow", "ag0vb6", "f69fkf", "s20x5v", "l6d55a", "t6j6ep", "60g2iu", "" },
                                new[] { "u3a7xp", "29pufn", "uwaejy", "xfi99c", "pvdmq2", "pos08n", "348opm", "4ayp89", "" }, new[] { "m36p7h", "kjme3m", "qy0jvv", "84vp6s", "2nyhdp", "gq4o9l", "zv6q5c", "1bv9vy", "" } };
            var busy = d.Active.Any(x => x.Board);
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i]; if (i >= list.Count) { v.Hidden(c[0]); continue; }
                var m = list[i];
                v.Text(c[1], m.Difficulty <= 1 ? "EASY" : m.Difficulty == 2 ? "MEDIUM" : "HARD").Text(c[2], Up(m.Title)).Text(c[3], "Given by " + (m.Givers.Count > 0 ? NpcName(m.Givers[0]) : "the city"));
                v.Text(c[4], Cut(m.Description, 120)).Text(c[5], RewardLine(m, "")).Text(c[6], m.TimeLimitMin > 0 ? m.TimeLimitMin + " min" : "no limit");
                v.Command(c[7], "bcp.c missions accept " + m.Id); if (busy) v.Hidden(c[7]);
                if (c[8] != "") v.Hidden(c[8], d.Completed.ContainsKey(m.Id));
            }
            if (list.Count == 0) v.Text("q2qgyo", "No work right now: come back later.");
            var aq = d.Active.FirstOrDefault(x => x.Board); var ad = aq != null ? QDef(aq.Id) : null;
            if (ad == null) { v.Hidden("w8q44f"); return; }
            var t = QuestTarget(p, aq, ad);
            v.Text("s9bv7i", ad.Title + "  -  " + StepText(p, aq, ad)).Text("crc7eq", (t.HasValue ? (int)Dist(p.transform.position, t.Value) + " m   |   " : "") + (aq.Deadline > 0 ? Clock(aq.Deadline - Now()) + " left" : "no limit"));
            v.Bar("ohzx1t", QuestPct(aq, ad) / 100.0);
            v.Text("tabtna", "            " + (qv.TrackBoard ? "TRACKING" : "TRACK")).Command("tabtna", "bcp.c missions track").Command("618nuy", "bcp.c missions abandon");
        }

        // ---------- quest maker (admin): a draft per admin, written only on SAVE
        class QaView { public QuestDef Draft; public string EditId = "", Status = "", Search = "", Arm = ""; public long ArmAt; public int ObjOff, RewOff, ListPage, GiverPage; public bool Dirty; }
        readonly Dictionary<ulong, QaView> qaViews = new Dictionary<ulong, QaView>();
        QaView QA(BasePlayer p) { QaView v; if (!qaViews.TryGetValue(p.userID, out v)) qaViews[p.userID] = v = new QaView(); return v; }
        void QaLoad(QaView v, QuestDef def) { v.Draft = JsonConvert.DeserializeObject<QuestDef>(JsonConvert.SerializeObject(def)); v.EditId = def.Id; v.Dirty = false; v.Status = "Editing " + def.Id; v.ObjOff = v.RewOff = 0; }
        void CmdQa(BasePlayer p, string[] a)
        {
            var v = QA(p); if (v.Draft == null) { if (quests.Count > 0) QaLoad(v, quests[0]); else { CmdQa2(p, v, new[] { "new" }); } }
            CmdQa2(p, v, a);
            Open(p, "quest_admin"); Refresh(p, "quest_admin");
        }
        void CmdQa2(BasePlayer p, QaView v, string[] a)
        {
            var q = v.Draft; int n;
            switch (Arg(a, 0))
            {
                case "search": v.Search = Rest(a, 1).ToLowerInvariant(); v.ListPage = 0; return;
                case "page": v.ListPage++; return;
                case "givers": v.GiverPage++; return;
                case "edit": { var def = QDef(Arg(a, 1)); if (def == null) return; if (v.Dirty) Msg(p, "Unsaved changes to " + v.EditId + " were dropped."); QaLoad(v, def); return; }
                case "new":
                {
                    var k = 1; while (QDef("quest_" + k) != null) k++;
                    v.Draft = new QuestDef { Id = "quest_" + k, Title = "New quest", Enabled = false, Objectives = { new QObj { Type = "TALK", Target = "bill", Amount = 1 } }, Rewards = { new QReward { Type = "MONEY", Amount = 100 } } };
                    v.EditId = ""; v.Dirty = true; v.Status = "New draft (unsaved)"; return;
                }
                case "set":
                {
                    var field = Arg(a, 1); var val = Rest(a, 2); v.Dirty = true;
                    switch (field)
                    {
                        case "title": if (val.Length < 1 || val.Length > 40) { v.Status = "Title: 1-40 characters"; return; } q.Title = val; break;
                        case "id":
                            val = val.ToLowerInvariant();
                            if (!Regex.IsMatch(val, "^[a-z0-9_]{2,32}$")) { v.Status = "Id: a-z 0-9 _ (2-32)"; return; }
                            if (val != v.EditId && QDef(val) != null) { v.Status = "Id " + val + " is taken"; return; }
                            if (v.EditId != "" && val != v.EditId && pf.P.Values.Any(d => d.Active.Any(x => x.Id == v.EditId))) { v.Status = "Players have it active: can't rename"; return; }
                            q.Id = val; break;
                        case "description": q.Description = val; if (q.Intro == "") q.Intro = val; break;
                        case "intro": q.Intro = val; break;
                        case "thanks": q.Thanks = val; break;
                        case "minlevel": if (!int.TryParse(val, out n) || n < 0 || n > 200) { v.Status = "Min level 0-200"; return; } q.MinLevel = n; break;
                        case "xp": { if (!int.TryParse(val, out n) || n < 0) { v.Status = "REP: a number"; return; } var r = q.Rewards.FirstOrDefault(x => x.Type == "REP"); if (r == null) q.Rewards.Add(r = new QReward { Type = "REP" }); r.Amount = n; break; }
                        case "difficulty": q.Difficulty = Mathf.Clamp(ArgInt(a, 2, 1), 1, 3); break;
                        case "cooldown": float h; if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out h)) q.CooldownHours = Mathf.Max(0, h); break;
                        case "time": if (int.TryParse(val, out n)) q.TimeLimitMin = Math.Max(0, n); break;
                        case "path": if (new[] { "any", "lawful", "crooked", "notlawful", "notcrooked" }.Contains(val)) q.PathReq = val; break;
                        case "job": q.Job = val; break;
                        case "category": q.Category = val; break;
                        case "board": q.Board = val == "on" || val == "true"; break;
                        case "next": q.Next = val; break;
                        case "requires": q.Requires = val.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList(); break;
                        default: v.Status = "Unknown field " + field; return;
                    }
                    v.Status = "Unsaved changes"; return;
                }
                case "toggle":
                    switch (Arg(a, 1)) { case "repeatable": q.Repeatable = !q.Repeatable; break; case "abortable": q.Abortable = !q.Abortable; break; case "enabled": q.Enabled = !q.Enabled; break; }
                    v.Dirty = true; v.Status = "Unsaved changes"; return;
                case "objpage": v.ObjOff = v.ObjOff + 3 >= q.Objectives.Count ? 0 : v.ObjOff + 3; return;
                case "rewpage": v.RewOff = v.RewOff + 3 >= q.Rewards.Count ? 0 : v.RewOff + 3; return;
                case "obj":
                {
                    if (Arg(a, 1) == "add") { if (q.Objectives.Count >= 8) { v.Status = "Max 8 objectives"; return; } q.Objectives.Add(new QObj { Type = "GATHER", Target = "wood", Amount = 10, Step = q.Objectives.Count > 0 ? q.Objectives.Max(o => o.Step) + 1 : 0 }); v.ObjOff = (q.Objectives.Count - 1) / 3 * 3; v.Dirty = true; return; }
                    var i = ArgInt(a, 1, -1); if (i < 0 || i >= q.Objectives.Count) return; var o = q.Objectives[i]; v.Dirty = true; v.Status = "Unsaved changes";
                    switch (Arg(a, 2))
                    {
                        case "type": o.Type = ObjTypes[(Array.IndexOf(ObjTypes, o.Type) + 1) % ObjTypes.Length]; o.Target = ""; break;
                        case "target": o.Target = Rest(a, 3); break;
                        case "amount": { var s = Rest(a, 3).Split('-'); if (int.TryParse(s[0], out n)) o.Amount = Math.Max(1, n); o.AmountMax = s.Length > 1 && int.TryParse(s[1], out n) ? n : 0; break; }
                        case "label": o.Label = Rest(a, 3); break;
                        case "step": o.Step = Math.Max(0, ArgInt(a, 3)); break;
                        case "branch": o.Branch = Arg(a, 3) == "a" || Arg(a, 3) == "b" ? Arg(a, 3) : ""; break;
                        case "give": o.Give = Rest(a, 3); break;
                        case "here": { var pos = p.transform.position; o.Type = "VISIT"; o.Target = ""; o.X = pos.x; o.Y = pos.y; o.Z = pos.z; if (o.Radius <= 0) o.Radius = 5; break; }
                        case "radius": float r; if (float.TryParse(Arg(a, 3), NumberStyles.Float, CultureInfo.InvariantCulture, out r)) o.Radius = r; break;
                        case "option": { var oid = Arg(a, 3); var br = Arg(a, 4); var lab = Rest(a, 5); o.Options.RemoveAll(x => x.Id == oid); if (lab != "") o.Options.Add(new QOpt { Id = oid, Branch = br, Label = lab }); break; }
                        case "remove": q.Objectives.RemoveAt(i); if (v.ObjOff >= q.Objectives.Count) v.ObjOff = Math.Max(0, v.ObjOff - 3); break;
                    }
                    return;
                }
                case "reward":
                {
                    if (Arg(a, 1) == "add") { if (q.Rewards.Count >= 10) { v.Status = "Max 10 rewards"; return; } q.Rewards.Add(new QReward { Type = "ITEM", Item = "scrap", Amount = 50 }); v.RewOff = (q.Rewards.Count - 1) / 3 * 3; v.Dirty = true; return; }
                    var i = ArgInt(a, 1, -1); if (i < 0 || i >= q.Rewards.Count) return; var r = q.Rewards[i]; v.Dirty = true; v.Status = "Unsaved changes";
                    switch (Arg(a, 2))
                    {
                        case "type": r.Type = RewTypes[(Array.IndexOf(RewTypes, r.Type) + 1) % RewTypes.Length]; break;
                        case "item": r.Item = Rest(a, 3); break;
                        case "amount": if (int.TryParse(Arg(a, 3), out n)) r.Amount = n; break;
                        case "days": if (int.TryParse(Arg(a, 3), out n)) r.Days = n; break;
                        case "branch": r.Branch = Arg(a, 3) == "a" || Arg(a, 3) == "b" ? Arg(a, 3) : ""; break;
                        case "remove": q.Rewards.RemoveAt(i); if (v.RewOff >= q.Rewards.Count) v.RewOff = Math.Max(0, v.RewOff - 3); break;
                    }
                    return;
                }
                case "giver":
                    if (Arg(a, 1) != "toggle" || NpcById(Arg(a, 2)) == null) return;
                    if (!q.Givers.Remove(Arg(a, 2))) q.Givers.Add(Arg(a, 2)); v.Dirty = true; v.Status = "Unsaved changes"; return;
                case "turnin":
                {
                    var cycle = new List<string> { "giver" }; cycle.AddRange(q.Givers); cycle.Add("auto");
                    var at = cycle.IndexOf(q.TurnIn); q.TurnIn = cycle[(at + 1) % cycle.Count]; v.Dirty = true; return;
                }
                case "save":
                {
                    var err = QaValidate(q); if (err != null) { v.Status = "Not saved: " + err; Msg(p, v.Status); return; }
                    if (v.EditId != "" && v.EditId != q.Id) quests.RemoveAll(x => x.Id == v.EditId);
                    var idx = quests.FindIndex(x => x.Id == q.Id); var copy = JsonConvert.DeserializeObject<QuestDef>(JsonConvert.SerializeObject(q));
                    if (idx >= 0) quests[idx] = copy; else quests.Add(copy);
                    foreach (var nd in npcData.Npcs) nd.Quests = quests.Where(x => x.Givers.Contains(nd.Id)).Select(x => x.Id).ToList();
                    QuestsSave(true); v.EditId = q.Id; v.Dirty = false; v.Status = "Saved " + q.Id; Log("quests", p.displayName + " saved quest " + q.Id); Msg(p, "Quest " + q.Id + " saved."); return;
                }
                case "test":
                {
                    var d = D(p); d.Active.RemoveAll(x => x.Id == q.Id);
                    var copy = JsonConvert.DeserializeObject<QuestDef>(JsonConvert.SerializeObject(q)); var i = quests.FindIndex(x => x.Id == q.Id);
                    if (i < 0) { Msg(p, "Save it first, then TEST ON ME."); return; }
                    quests[i] = copy; StartQuest(p, copy, q.Givers.FirstOrDefault() ?? "", true); CloseTop(p); return;
                }
                case "preview": offers[p.userID] = new OfferView { Mode = "preview", Id = q.Id }; Open(p, "quest_offer"); return;
                case "finish": { var d = D(p); var aq = d.Active.FirstOrDefault(x => x.Id == Arg(a, 1)); var def = QDef(Arg(a, 1)); if (aq != null && def != null) { if (aq.Branch == "") aq.Branch = Arg(a, 2, "a"); CompleteQuest(p, aq, def); } return; }
                case "delete":
                {
                    if (v.EditId == "") { v.Draft = null; return; }
                    if (v.Arm != v.EditId || Now() - v.ArmAt > 5) { v.Arm = v.EditId; v.ArmAt = Now(); v.Status = "Click DELETE again within 5 s"; return; }
                    var id = v.EditId; quests.RemoveAll(x => x.Id == id); foreach (var d in pf.P.Values) d.Active.RemoveAll(x => x.Id == id);
                    QuestsSave(true); Log("quests", p.displayName + " deleted quest " + id); v.Draft = null; v.EditId = ""; v.Arm = "";
                    if (quests.Count > 0) QaLoad(v, quests[0]); v.Status = "Deleted " + id; return;
                }
            }
        }
        string QaValidate(QuestDef q)
        {
            if (!Regex.IsMatch(q.Id ?? "", "^[a-z0-9_]{2,32}$")) return "bad id";
            if (string.IsNullOrEmpty(q.Title)) return "no title";
            if (q.Objectives.Count == 0) return "needs an objective";
            foreach (var o in q.Objectives)
            {
                if ((o.Type == "TALK" || o.Type == "HOLD" || o.Type == "USE_PROP") && o.Target == "") return o.Type + " needs a target";
                if (o.Type == "VISIT" && o.Target == "" && o.Radius <= 0) return "VISIT needs a zone or HERE";
                if (o.Type == "DELIVER" && o.Target == "") return "DELIVER needs an item";
                if (o.Type == "CHOICE" && o.Options.Count != 2) return "CHOICE needs 2 options (/qa obj N option <id> <a|b> <label>)";
                if (o.Branch != "" && !q.Objectives.Any(c => c.Type == "CHOICE" && c.Options.Any(x => x.Branch == o.Branch))) return "branch " + o.Branch + " has no CHOICE";
            }
            if ((q.TurnIn == "giver" || q.TurnIn == "") && q.Givers.Count == 0 && q.Objectives.Any(o => o.Type == "DELIVER")) return "DELIVER needs a giver or a turn-in NPC";
            return null;
        }
        void FillQa(BasePlayer p, View v)
        {
            var qa = QA(p); var q = qa.Draft;
            var list = quests.Where(x => qa.Search == "" || x.Id.Contains(qa.Search) || x.Title.ToLowerInvariant().Contains(qa.Search)).ToList();
            var rows = new[] { new[] { "eaqpsv", "lzyuzy", "o92x7v" }, new[] { "3ii9ju", "ur5ut7", "ywarbz" }, new[] { "2f2x4n", "84tmol", "cnlhyz" }, new[] { "rx3nwz", "nfn9sn", "y42aiw" },
                               new[] { "shuynh", "1spw38", "eh0mrb" }, new[] { "pqc00q", "abgauh", "3twgbv" }, new[] { "70t57s", "r1p6fn", "3oucka" }, new[] { "a6ivh1", "by4ctm", "ilmzhp" } };
            var pages = Math.Max(1, (list.Count + rows.Length - 1) / rows.Length); if (qa.ListPage >= pages) qa.ListPage = 0;
            v.Text("o1pdbt", "QUESTS (" + quests.Count + ")" + (pages > 1 ? "  page " + (qa.ListPage + 1) + "/" + pages + " >" : "")); if (pages > 1) v.Button("o1pdbt", "", "bcp.c qa page");
            v.Input("8x3rt9", qa.Search);
            for (int i = 0; i < rows.Length; i++)
            {
                var k = qa.ListPage * rows.Length + i; var r = rows[i];
                if (k >= list.Count) { v.Hidden(r[0]); continue; }
                var x = list[k];
                v.Command(r[0], "bcp.c qa edit " + x.Id).Text(r[1], x.Title + (x.Enabled ? "" : "  (off)")).TextColor(r[1], x.Enabled ? CWhite : CGrey).Text(r[2], x.Id + (x.Board ? "  -  board" : "  -  " + x.Category));
                v.Color(r[0], q != null && x.Id == qa.EditId ? "1 0.478 0.102 0.18" : "1 1 1 0.03");
            }
            v.Text("e7jphm", qa.Status != "" ? qa.Status : "Make jobs for the block");
            if (q == null) { v.Hidden("9xw713").Hidden("zljsip").Hidden("3p8gfc"); return; }
            v.Input("a3z1ch", q.Title).Input("ofmkpq", q.Id).Input("1onzky", q.Description).Input("q1f7zp", q.MinLevel.ToString());
            v.Input("0zapw3", q.Rewards.Where(r => r.Type == "REP").Sum(r => r.Amount).ToString());
            foreach (var kv in new[] { new[] { "49aqth", "1" }, new[] { "hhe0d0", "2" }, new[] { "xqgngq", "3" } }) v.Color(kv[0], Tab(q.Difficulty.ToString() == kv[1]));
            v.Color("lf6nx6", q.Repeatable ? CGreen : "0.3 0.3 0.32 1").Color("mn3zbw", q.Abortable ? CGreen : "0.3 0.3 0.32 1").Color("kj8ib4", q.Enabled ? CGreen : "0.3 0.3 0.32 1");
            v.Text("i0jhwe", "OBJECTIVES " + (q.Objectives.Count > 3 ? (qa.ObjOff / 3 + 1) + "/" + ((q.Objectives.Count + 2) / 3) + " >" : "(" + q.Objectives.Count + ")")); if (q.Objectives.Count > 3) v.Button("i0jhwe", "", "bcp.c qa objpage");
            var orows = new[] { new[] { "vuk8s3", "eakraa", "29qydc", "qxa4l1", "zurymm" }, new[] { "hy4osb", "vksoya", "fcsuhu", "uzpmbx", "k1sxj3" }, new[] { "kphdul", "7iz7t4", "uepbpn", "ffpmee", "5ydivt" } };
            for (int i = 0; i < orows.Length; i++)
            {
                var r = orows[i]; var k = qa.ObjOff + i;
                if (k >= q.Objectives.Count) { foreach (var id in r) v.Hidden(id); continue; }
                var o = q.Objectives[k]; var pre = "bcp.c qa obj " + k + " ";
                v.Text(r[0], "  " + o.Type + (o.Branch != "" ? " " + o.Branch : "") + "  s" + o.Step).Command(r[0], pre + "type next");
                v.Input(r[1], o.Type == "CHOICE" ? string.Join(" / ", o.Options.Select(x => x.Id).ToArray()) : o.Target).Command(r[1], pre + "target");
                v.Input(r[2], o.AmountMax > o.Amount ? o.Amount + "-" + o.AmountMax : o.Amount.ToString()).Command(r[2], pre + "amount");
                v.Input(r[3], o.Label).Command(r[3], pre + "label").Command(r[4], pre + "remove");
            }
            v.Text("p6jbq9", "REWARDS " + (q.Rewards.Count > 3 ? (qa.RewOff / 3 + 1) + "/" + ((q.Rewards.Count + 2) / 3) + " >" : "(" + q.Rewards.Count + ")")); if (q.Rewards.Count > 3) v.Button("p6jbq9", "", "bcp.c qa rewpage");
            var rrows = new[] { new[] { "yyv1s9", "6cpzko", "10sg23", "x3pt47", "zdtyex" }, new[] { "k1uvvo", "zhd1y0", "qoocaa", "fa9tzg", "l0q06b" }, new[] { "i1jr1g", "", "rl2rkk", "o9kgkb", "ad7rys" } };
            for (int i = 0; i < rrows.Length; i++)
            {
                var r = rrows[i]; var k = qa.RewOff + i;
                if (k >= q.Rewards.Count) { foreach (var id in r) if (id != "") v.Hidden(id); continue; }
                var rw = q.Rewards[k]; var pre = "bcp.c qa reward " + k + " ";
                v.Text(r[0], "  " + rw.Type + (rw.Branch != "" ? " " + rw.Branch : "")).Command(r[0], pre + "type next");
                if (r[1] != "") { if (rw.Type == "ITEM") v.Item(r[1], rw.Item); else v.Hidden(r[1]); }
                v.Input(r[2], rw.Type == "ITEM" || rw.Type == "PERMIT" || rw.Type == "FLAG" || rw.Type == "TITLE" ? rw.Item : "(" + rw.Type.ToLowerInvariant() + ")").Command(r[2], pre + "item");
                v.Input(r[3], rw.Amount.ToString()).Command(r[3], pre + "amount").Command(r[4], pre + "remove");
            }
            var givers = npcData.Npcs.Where(x => x.Role == "quest").ToList(); var gslots = new[] { new[] { "zkosjw", "1vfm63", "8vgj8k" }, new[] { "t0zdoe", "nsl1re", "0w4hoi" }, new[] { "6bvel7", "2r3716", "4g9lf7" }, new[] { "a4kud9", "d9zo6w", "9svdai" }, new[] { "zjej4d", "w0bhq0", "1pz995" } };
            var gpages = Math.Max(1, (givers.Count + 4) / 5); if (qa.GiverPage >= gpages) qa.GiverPage = 0;
            v.Text("18ytgo", "QUEST GIVER" + (gpages > 1 ? "  " + (qa.GiverPage + 1) + "/" + gpages + " >" : "")); if (gpages > 1) v.Button("18ytgo", "", "bcp.c qa givers");
            for (int i = 0; i < gslots.Length; i++)
            {
                var s = gslots[i]; var k = qa.GiverPage * 5 + i; if (k >= givers.Count) { v.Hidden(s[0]); continue; }
                var g = givers[k]; var z = g.Placed ? TopZoneAt(g.Pos) : null;
                v.Command(s[0], "bcp.c qa giver toggle " + g.Id).Color(s[0], q.Givers.Contains(g.Id) ? "1 0.478 0.102 0.35" : "1 1 1 0.04").Text(s[1], g.Name).Text(s[2], z != null ? ZoneName(z) : g.Id);
            }
            v.Text("3moypu", "  " + (q.TurnIn == "auto" ? "COMPLETES ON ITS OWN" : q.TurnIn == "giver" || q.TurnIn == "" ? "SAME AS GIVER" : Up(NpcName(q.TurnIn))));
            v.Command("1a3gp1", "bcp.c qa preview").Text("eiyn98", "             SAVE QUEST" + (qa.Dirty ? " *" : ""));
        }

        // ---------- shipped quests (B5.7 - B5.9)
        List<QuestDef> QuestPresets()
        {
            Func<int, string, string, int, string, string, QObj> O = (step, type, target, amount, label, branch) => new QObj { Step = step, Type = type, Target = target, Amount = amount, Label = label, Branch = branch };
            Func<string, int, string, string, QReward> R = (type, amount, item, branch) => new QReward { Type = type, Amount = amount, Item = item, Branch = branch };
            var l = new List<QuestDef>();
            var m1 = new QuestDef
            {
                Id = "m1_key", Title = "The key", Category = "story", Givers = { "npc_old_moe" }, TurnIn = "npc_old_moe", Abortable = false, Next = "m2_catch", AutoBranch = { "b" },
                Description = "Old Moe lost his spare key ring somewhere in the bins.",
                Intro = "Lost my spare keys in the bins round the block. Find them and I'll make it worth your while.", Thanks = "Honest folk are rare in here. I won't forget it.",
                Objectives = { O(0, "TALK", "npc_old_moe", 1, "Talk to Old Moe", ""), O(1, "LOOT", "container:trash", 5, "Search the trash cans", ""),
                               new QObj { Step = 2, Type = "CHOICE", Label = "The tag says C-14. Moe is old. Nobody would know.", Give = "door.key|Moe's key ring (C-14 spare)", Options = { new QOpt { Id = "return", Label = "Give them back", Branch = "a" }, new QOpt { Id = "keep", Label = "Keep them", Branch = "b" } } },
                               O(3, "DELIVER", "door.key", 1, "Bring the keys to Old Moe", "a"), O(3, "VISIT", "m1_flat", 1, "Get into flat C-14", "b"),
                               O(4, "USE_PROP", "m1-stash", 1, "Search the stash", "b"), new QObj { Step = 5, Type = "VISIT", Target = "away:m1_flat", Radius = 50, Label = "Get away from the flat (50 m)", Branch = "b" } },
                Rewards = { R("MONEY", 150, "", "a"), R("REP", 120, "", "a"), R("FAVOUR", 1, "", "a"), R("PATH", 40, "", "a"), R("FLAG", 0, "m1.returned", "a"), R("TITLE", 0, "Good Samaritan", "a"),
                            R("REP", 250, "", "b"), R("PATH", -40, "", "b"), R("FLAG", 0, "m1.stole", "b"), R("TITLE", 0, "Certified Criminal", "b") }
            };
            var m2 = new QuestDef
            {
                Id = "m2_catch", Title = "The catch", Category = "story", Givers = { "npc_sgt_okafor" }, TurnIn = "npc_sgt_okafor", Difficulty = 2, Abortable = false, Requires = { "m1_key" }, AutoBranch = { "b" }, Next = "welcome_to_block",
                Description = "Sgt. Okafor wants \"Rat\" Rizzo found at the docks.",
                Intro = "Moe says you're honest. I need honest. Rizzo's hiding at the docks. Bring him in.", Thanks = "Good work. Here: a permit. Don't make me regret it.",
                Objectives = { O(0, "TALK", "npc_sgt_okafor", 1, "Talk to Sgt. Okafor", ""), O(1, "VISIT", "riverside_docks", 1, "Go to the docks", ""), O(2, "TALK", "npc_rizzo", 1, "Find Rizzo", ""),
                               new QObj { Step = 3, Type = "CHOICE", Label = "Easy, friend. $400 and you never saw me.", Options = { new QOpt { Id = "arrest", Label = "Arrest him", Branch = "a" }, new QOpt { Id = "bribe", Label = "Take the $400", Branch = "b" } } },
                               new QObj { Step = 4, Type = "HOLD", Target = "npc_rizzo", Amount = 10, Radius = 5, Label = "Cuff Rizzo (stay close)", Branch = "a" }, O(5, "TALK", "npc_sgt_okafor", 1, "Report to Sgt. Okafor", "a") },
                Rewards = { R("MONEY", 250, "", "a"), R("REP", 150, "", "a"), new QReward { Type = "PERMIT", Item = "pistol", Days = 7, Branch = "a" }, R("PATH", 40, "", "a"), R("FLAG", 0, "m2.arrested", "a"), R("TITLE", 0, "Deputized", "a"),
                            R("MONEY", 400, "", "b"), R("REP", 100, "", "b"), R("PATH", -40, "", "b"), R("FLAG", 0, "m2.bribed", "b"), R("FLAG", 0, "rizzo_contact", "b"), R("TITLE", 0, "On the Take", "b") }
            };
            m2.Extra["Intro:m1.stole"] = "I know what happened at C-14. Help me and I lose that file. Rizzo's at the docks.";
            l.Add(m1); l.Add(m2);
            Func<string, string, string, string, string, int, string, float, int, QuestDef> Q = (id, title, cat, giver, desc, diff, path, cdHours, timeMin) =>
                new QuestDef { Id = id, Title = title, Category = cat, Givers = giver == "" ? new List<string>() : new List<string> { giver }, TurnIn = giver == "" ? "auto" : "giver", Description = desc, Intro = desc, Difficulty = diff, PathReq = path, Repeatable = cdHours > 0, CooldownHours = cdHours, TimeLimitMin = timeMin };
            QuestDef x;
            l.Add(x = Q("welcome_to_block", "Welcome to the Block", "story", "", "Learn your way around: the street, the yard and your block.", 1, "any", 0, 0)); x.Abortable = false;
            x.Objectives.AddRange(new[] { O(0, "VISIT", "main_street", 1, "Walk down Main Street", ""), O(1, "VISIT", "the_yard", 1, "Check out the yard", ""), O(2, "VISIT", "cell_block_c", 1, "Find Cell Block C", "") }); x.Rewards.AddRange(new[] { R("MONEY", 100, "", ""), R("REP", 80, "", "") });
            l.Add(x = Q("first_paycheck", "First Paycheck", "job", "jobs-junk", "Rusty wants to see you earn a wage. Take a job and get paid once.", 1, "any", 0, 0));
            x.Objectives.AddRange(new[] { O(0, "TALK", "jobs-junk", 1, "Talk to Foreman Rusty with a job", ""), O(1, "WAGE", "", 1, "Earn your first wage", "") }); x.Rewards.AddRange(new[] { R("MONEY", 100, "", ""), R("REP", 100, "", "") });
            l.Add(x = Q("laundry_duty", "Laundry Duty", "job", "npc_cook_marla", "The laundry floor is a disgrace. Clean five spots.", 1, "any", 6, 0));
            x.Objectives.Add(O(0, "USE_PROP", "dirty-floor", 5, "Clean the dirty floor", "")); x.Rewards.AddRange(new[] { R("MONEY", 120, "", ""), R("REP", 60, "", ""), R("XP", 60, "", "") });
            l.Add(x = Q("kitchen_shift", "Kitchen Shift", "job", "npc_cook_marla", "Marla needs corn for the stew. Lots of it.", 1, "any", 6, 0));
            x.Objectives.Add(new QObj { Type = "DELIVER", Target = "corn", Amount = 10, AmountMax = 20, Label = "Bring corn to Cook Marla" }); x.Rewards.AddRange(new[] { R("MONEY", 150, "", ""), R("REP", 80, "", "") });
            l.Add(x = Q("missing_keys", "Missing Keys", "collect", "npc_old_moe", "Moe lost another key. Of course he did.", 1, "notcrooked", 12, 0));
            x.Objectives.AddRange(new[] { O(0, "LOOT", "container:trash", 3, "Search the trash cans", ""), new QObj { Step = 1, Type = "DELIVER", Target = "door.key", Amount = 1, Label = "Bring the key to Old Moe", Give = "door.key|Moe's spare key" } }); x.Rewards.AddRange(new[] { R("MONEY", 120, "", ""), R("REP", 70, "", "") });
            l.Add(x = Q("yard_brawl", "Yard Brawl", "combat", "npc_warden_hale", "Hale wants you fit. Ten rounds on the sandbags in the yard.", 1, "any", 6, 0));
            x.Objectives.Add(O(0, "USE_PROP", "sandbag", 10, "Hit the sandbags", "")); x.Rewards.AddRange(new[] { R("MONEY", 80, "", ""), R("REP", 90, "", "") });
            l.Add(x = Q("paint_the_wall", "Paint the Wall", "collect", "npc_warden_hale", "Three windows got smashed last night. Fix them.", 1, "any", 6, 0));
            x.Objectives.Add(O(0, "USE_PROP", "broken-window", 3, "Repair broken windows", "")); x.Rewards.AddRange(new[] { R("MONEY", 100, "", ""), R("REP", 60, "", "") });
            l.Add(x = Q("night_watch", "Night Watch", "law", "npc_sgt_okafor", "Walk the rounds: the yard, Block C and the laundry.", 2, "lawful", 24, 0));
            x.Objectives.AddRange(new[] { O(0, "VISIT", "the_yard", 1, "Check the yard", ""), O(0, "VISIT", "cell_block_c", 1, "Check Cell Block C", ""), O(0, "VISIT", "laundry_room", 1, "Check the laundry", "") });
            x.Rewards.AddRange(new[] { R("MONEY", 200, "", ""), R("REP", 150, "", ""), R("PATH", 5, "", "") });
            l.Add(x = Q("rat_block_d", "Rat in Block D", "law", "npc_sgt_okafor", "Someone in Block D is passing notes. Find out who.", 2, "lawful", 0, 0));
            x.Objectives.AddRange(new[] { O(0, "VISIT", "cell_block_d", 1, "Go to Cell Block D", ""), O(1, "USE_PROP", "notice-board", 1, "Search the notice board", ""), O(2, "TALK", "npc_sgt_okafor", 1, "Report to Sgt. Okafor", "") });
            x.Rewards.AddRange(new[] { R("MONEY", 250, "", ""), R("REP", 180, "", ""), R("PATH", 5, "", "") });
            l.Add(x = Q("snitch_hunt", "Snitch Hunt", "crime", "npc_lefty", "Somebody's talking to the guards. Lefty wants a name.", 2, "crooked", 0, 0));
            x.Objectives.AddRange(new[] { O(0, "TALK", "cit-market-1", 1, "Lean on the market vendor", ""), O(1, "USE_PROP", "vent-cover", 1, "Search the vent", ""), new QObj { Step = 2, Type = "DELIVER", Target = "note", Amount = 1, Label = "Bring the list to Lefty", Give = "note|Snitch list" } });
            x.Rewards.AddRange(new[] { R("MONEY", 250, "", ""), R("REP", 180, "", ""), R("PATH", -5, "", "") });
            l.Add(x = Q("contraband_run", "Contraband Run", "crime", "npc_lefty", "Rizzo's buying scrap, no questions asked. Bring him fifty.", 2, "crooked", 12, 15)); x.TurnIn = "npc_rizzo"; x.RequiresFlags.Add("rizzo_contact");
            x.Objectives.Add(O(0, "DELIVER", "scrap", 50, "Bring 50 scrap to Rizzo", "")); x.Rewards.AddRange(new[] { R("MONEY", 300, "", ""), R("REP", 150, "", ""), R("PATH", -5, "", "") });
            l.Add(x = Q("cigarette_economy", "Cigarette Economy", "crime", "npc_lefty", "Bandages are the new cigarettes. Make some, sell them to Lefty.", 2, "crooked", 12, 0));
            x.Objectives.AddRange(new[] { O(0, "GATHER", "cloth", 50, "Gather cloth", ""), O(1, "CRAFT", "bandage", 5, "Craft bandages", ""), O(2, "DELIVER", "bandage", 5, "Bring the bandages to Lefty", "") });
            x.Rewards.AddRange(new[] { R("MONEY", 200, "", ""), R("REP", 120, "", "") });
            l.Add(x = Q("tunnel_vision", "Tunnel Vision", "crime", "npc_lefty", "There's a cell door in the tunnels nobody watches. Open it and vanish.", 3, "crooked", 24, 0)); x.TurnIn = "auto";
            x.Objectives.AddRange(new[] { O(0, "VISIT", "tunnels", 1, "Get into the tunnels", ""), O(1, "USE_PROP", "cell-door-b", 1, "Pick the cell door", ""), new QObj { Step = 2, Type = "VISIT", Target = "away:tunnels", Radius = 60, Label = "Get clear of the tunnels" } });
            x.Rewards.AddRange(new[] { R("MONEY", 400, "", ""), R("REP", 250, "", ""), R("PATH", -5, "", "") });
            l.Add(x = Q("lockdown_survivor", "Lockdown Survivor", "story", "npc_warden_hale", "Make it to level 10 and the warden takes notice.", 2, "any", 0, 0));
            x.Objectives.Add(O(0, "LEVEL", "", 10, "Reach level 10", "")); x.Rewards.AddRange(new[] { R("FAVOUR", 1, "", ""), R("REP", 100, "", "") });
            // missions board
            Func<string, string, string, string, string, int, string, int, QuestDef> B = (id, title, cat, giver, desc, diff, path, timeMin) => { var b = Q(id, title, cat, giver, desc, diff, path, 2, timeMin); b.Board = true; b.TurnIn = "auto"; return b; };
            l.Add(x = B("parcel", "Parcel for Bill", "delivery", "bill", "Pick up a sealed parcel from the market vendor and bring it to Bill.", 1, "any", 15)); x.TurnIn = "giver";
            x.Objectives.AddRange(new[] { O(0, "TALK", "cit-market-1", 1, "Pick up the parcel at the market", ""), new QObj { Step = 1, Type = "DELIVER", Target = "note", Amount = 1, Label = "Bring the parcel to Bill", Give = "note|Parcel" } }); x.Rewards.AddRange(new[] { R("MONEY", 120, "", ""), R("REP", 60, "", "") });
            l.Add(x = B("scrap", "Scrap Drive", "collect", "jobs-junk", "The junk yard pays for scrap. Bring a load to Foreman Rusty.", 1, "any", 0)); x.TurnIn = "giver";
            x.Objectives.Add(new QObj { Type = "DELIVER", Target = "scrap", Amount = 60, AmountMax = 100, Label = "Bring scrap to Foreman Rusty" }); x.Rewards.AddRange(new[] { R("MONEY", 120, "", ""), R("REP", 50, "", "") });
            l.Add(x = B("northroad", "Clear the North Road", "combat", "quest-police", "Scientists camp on the north road. Clear them out.", 3, "notcrooked", 30));
            x.Objectives.AddRange(new[] { new QObj { Step = 0, Type = "VISIT", Target = "north_road", Label = "Get to the north road" }, new QObj { Step = 1, Type = "KILL", Target = "scientist", Amount = 4, AmountMax = 6, Label = "Take down scientists" } }); x.Rewards.AddRange(new[] { R("MONEY", 350, "", ""), R("REP", 200, "", "") });
            l.Add(x = B("rent3b", "Rent from 3B", "delivery", "bill", "Collect the rent envelope from Landlord Pike and bring it to Bill.", 2, "any", 20)); x.TurnIn = "giver";
            x.Objectives.AddRange(new[] { O(0, "TALK", "landlord-east", 1, "Collect the envelope from Landlord Pike", ""), new QObj { Step = 1, Type = "DELIVER", Target = "note", Amount = 1, Label = "Bring the envelope to Bill", Give = "note|Rent envelope" } }); x.Rewards.AddRange(new[] { R("MONEY", 180, "", ""), R("REP", 90, "", "") });
            l.Add(x = B("fish", "Fresh Catch", "collect", "npc_cook_marla", "The market is out of fish. Bring Marla three.", 1, "any", 0)); x.TurnIn = "giver";
            x.Objectives.Add(O(0, "DELIVER", "fish.*", 3, "Bring 3 fish to Cook Marla", "")); x.Rewards.AddRange(new[] { R("MONEY", 100, "", ""), R("REP", 40, "", "") });
            l.Add(x = B("evidence", "Evidence Locker", "delivery", "quest-police", "Two evidence bags were pinned to notice boards. Bring them in.", 2, "lawful", 20)); x.TurnIn = "giver";
            x.Objectives.AddRange(new[] { O(0, "USE_PROP", "notice-board", 2, "Search notice boards", ""), new QObj { Step = 1, Type = "DELIVER", Target = "note", Amount = 2, Label = "Bring the bags to Officer Bell", Give = "note|Evidence bag" } });
            x.Rewards.AddRange(new[] { R("MONEY", 220, "", ""), R("REP", 140, "", ""), R("PATH", 5, "", "") });
            return l;
        }
