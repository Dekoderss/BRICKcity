        // Lifecycle, config, the shared player record, timers and input dispatch.
        partial class Cfg
        {
            public int StartCash = 500;
            public int RollCallCash = 50, RollCallRep = 25, RollCallHours = 2, RollCallMinutes = 5;
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> KitItems = new List<string> { "tshirt:1", "pants:1", "shoes.boots:1", "rock:1", "torch:1", "bandage:2" };
            public int DoorRentCell = 120, DoorRentApartment = 240, DoorRentVip = 400, VipDiscountPct = 10, MaxDaysAhead = 7, GraceHours = 24, WarnHours = 6, KeysMax = 6, LockerDays = 3;
            public int ExitRentPerDay = 25, FurnishPrice = 500, MaxExits = 2;
            public bool DefaultHouses;
            public float SkyHeight = 800f, SkySlot = 60f;
            public int PieceLimit = 60, RefundPct = 50;
            public Dictionary<string, int> PiecePrice = new Dictionary<string, int> { ["foundation"] = 100, ["triangle"] = 60, ["wall"] = 80, ["doorway"] = 90, ["maindoor"] = 150, ["window"] = 70, ["stairs"] = 120, ["floor"] = 60 };
            public Dictionary<string, int> TierPrice = new Dictionary<string, int> { ["wood"] = 0, ["stone"] = 0, ["metal"] = 50, ["hqm"] = 100 };
            public int StorageBase = 15;
            public bool AdminsCommitNoCrimes = true;
            public int AirlockLoiterSeconds = 60;
            public int TaxiBaseFare = 20, TaxiMaxFare = 150, TaxiCallFee = 40, TaxiBlockStars = 2, TaxiCallSeconds = 20;
            public int MaxActiveQuests = 3;
            public bool AutoStartM1 = true;
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Pistols = new List<string> { "pistol.semiauto", "pistol.m92", "pistol.python", "pistol.revolver", "pistol.prototype17", "pistol.nailgun", "pistol.eoka" };
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> PermitRifles = new List<string> { "rifle.semiauto", "rifle.bolt", "shotgun.pump", "shotgun.double", "shotgun.waterpipe", "rifle.m39" };
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Contraband = new List<string> { "rifle.ak", "rifle.lr300", "smg.mp5", "smg.thompson", "smg.2", "lmg.m249", "rifle.l96", "rocket.launcher", "explosive.timed", "explosive.satchel", "grenade.f1", "grenade.beancan", "ammo.rocket.basic", "ammo.rocket.hv", "ammo.rocket.fire" };
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Lockpicks = new List<string> { "metalspring" };   // Rust has no lockpick item: a metal spring is the pick
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Masks = new List<string> { "mask.balaclava", "mask.bandana", "burlap.headwrap", "hat.wolf", "deer.skull.mask" };
        }
        Cfg cfg;
        protected override void LoadDefaultConfig() { cfg = new Cfg(); }
        protected override void LoadConfig()
        {
            base.LoadConfig();
            try { cfg = Config.ReadObject<Cfg>(); } catch (Exception e) { PrintError("Config broken (" + e.Message + "), using defaults"); cfg = null; }
            if (cfg == null) cfg = new Cfg();
            SaveConfig();
        }
        protected override void SaveConfig() { Config.WriteObject(cfg, true); }

        class CrimeRec { public long T; public string Key, Label, Zone, Witness; public int Stars, Fine; public bool Paid; }
        class Permit { public long Bought, Expires; }
        class QActive { public string Id, Branch = "", Giver = ""; public int Step; public List<int> Progress = new List<int>(); public List<int> Rolled = new List<int>(); public long Started, Deadline, StepStarted; public bool Board; public float HoldFor; }
        class PData
        {
            public string Name = ""; public int Inmate; public long Joined, LastSeen; public bool SeenWelcome, IntakeDone, KitTaken, HudOff;
            public string Block = "", Cell = "";
            public long Cash, CashToday; public string CashDay = ""; public List<string> CashLog = new List<string>();
            // law
            public int Stars, JailPending; public long Bounty, ExtraFine, JailUntil, LastStop; public List<CrimeRec> Crimes = new List<CrimeRec>();
            public Dictionary<string, Permit> Permits = new Dictionary<string, Permit>(); public int Arrests, CrimeCount, FinesPaid, Bribes; public bool FledStop;
            // prof
            public long Rep; public int Level = 1, Favours, BonusPoints, PayBank; public string Job = "", LastTree = ""; public long JobSince, LastJobXpAt, ParoleRetryAt; public bool HadJob;
            public Dictionary<string, long> JobXp = new Dictionary<string, long>(); public Dictionary<string, int> Ranks = new Dictionary<string, int>(), Parole = new Dictionary<string, int>(), ParoleRanks = new Dictionary<string, int>();
            // quests
            public List<QActive> Active = new List<QActive>(); public Dictionary<string, long> Completed = new Dictionary<string, long>(), Failed = new Dictionary<string, long>(); public Dictionary<string, int> Times = new Dictionary<string, int>();
            public string Tracked = ""; public bool TrackOn = true; public int Path; public List<string> PathLog = new List<string>(); public HashSet<string> Flags = new HashSet<string>();
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Titles = new List<string>(); public string Title = ""; public List<ulong> Trash = new List<ulong>();
            public Dictionary<string, string> Branches = new Dictionary<string, string>();
        }
        class PlayersFile { public int NextInmate = 1; public Dictionary<ulong, PData> P = new Dictionary<ulong, PData>(); }
        PlayersFile pf;
        PData D(ulong id) { PData d; if (!pf.P.TryGetValue(id, out d)) { pf.P[id] = d = new PData { Inmate = pf.NextInmate++, Joined = Now(), Cash = 0 }; } return d; }
        PData D(BasePlayer p) { var d = D(p.userID); if (p.displayName != null) d.Name = p.displayName; return d; }
        string NameOf(ulong id) { PData d; var p = BasePlayer.FindByID(id); if (p != null) return p.displayName; return pf.P.TryGetValue(id, out d) && d.Name != "" ? d.Name : id.ToString(); }

        bool unloading;
        void Init()
        {
            Named = new Dictionary<string, string[]>();
            foreach (var kv in NamedRaw) Named[kv.Key] = kv.Value.Split(',');
            DefineMenus();
            foreach (var x in new[] { PermUse, PermVip, PermAdmin, PermGuard, PermBypassLimits, PermBypassRent }) permission.RegisterPermission(x, this);
            cmd.AddConsoleCommand(Prefix + ".c", this, nameof(CcC));
            cmd.AddConsoleCommand(Prefix + ".ui", this, nameof(CcUi));
            pf = Load<PlayersFile>("players");
            CoreInit(); ApsInit(); BuildInit(); PropsInit(); LimitsInit(); ZonesInit(); LawInit(); NpcInit(); ProfInit(); QuestsInit(); SettingsInit();
            Unsubscribe(nameof(CanNetworkTo));
        }

        void OnServerInitialized()
        {
            UnloadOldMenus();
            if (ImageLibrary == null) PrintWarning("Pictures need the ImageLibrary plugin (umod.org/plugins/imagelibrary). Menus work without it, just without pictures.");
            else AddToImageLibrary();
            if (!permission.GroupHasPermission("default", PermUse)) permission.GrantGroupPermission("default", PermUse, this);   // every player may use the menus
            ApsStart(); PropsStart(); LimitsStart(); ZonesStart(); NpcStart(); QuestsStart(); PianoStart();
            timer.Every(1f, Tick1);
            timer.Every(0.2f, LookFast);   // door / prop prompts: 5x a second so looking at a door feels instant
            timer.Every(2f, Tick2);
            timer.Every(5f, Tick5);
            timer.Every(60f, Tick60);
            timer.Every(300f, SaveAll);
            foreach (var p in BasePlayer.activePlayerList) PlayerReady(p);
            Puts("Brick City Prison ready: " + menus.Count + " menus. Admins: /bca, then /bca setup.");
        }

        // the old menus-only plugin draws the same menus with chat.say buttons and opens every HUD on join: it must not run next to this one
        const string OldMenus = "BrickCityPrisonMenus";
        void UnloadOldMenus()
        {
            if (plugins.Find(OldMenus) == null) return;
            PrintWarning(OldMenus + ".cs is replaced by this plugin and was unloaded. Delete it from the plugins folder.");
            Interface.Oxide.UnloadPlugin(OldMenus);
        }

        void Unload()
        {
            unloading = true;
            SaveAll();
            NpcStop(); MarkersStop(); ApsStop(); PianoStop(); PianoUiStop();
            foreach (var p in BasePlayer.activePlayerList) { CuiHelper.DestroyUi(p, "bcp.settings"); CuiHelper.DestroyUi(p, "bcp.doors"); CuiHelper.DestroyUi(p, "bcp.mine"); foreach (var id in menus.Keys) CuiHelper.DestroyUi(p, Prefix + "." + id); }
        }
        void OnServerSave() { SaveAll(); }
        void SaveAll()
        {
            if (pf == null) return;
            Save("players", pf);
            ApsSave(); BuildSave(false); PropsSave(false); LimitsSave(false); ZonesSave(false); NpcSave(false); ProfSave(false); QuestsSave(false);
        }

        readonly HashSet<ulong> joining = new HashSet<ulong>();
        void OnPlayerConnected(BasePlayer p) { if (Real(p)) { joining.Add(p.userID); var d = D(p); d.LastSeen = Now(); } }
        void OnPlayerSleepEnded(BasePlayer p) { if (p != null && joining.Remove(p.userID)) PlayerReady(p); }
        void OnPlayerDisconnected(BasePlayer p)
        {
            if (p == null) return;
            D(p).LastSeen = Now();
            LawLeft(p); ZonesLeft(p); PropsLeft(p); NpcLeft(p); MarkersLeft(p); BuildLeft(p);
            open.Remove(p.userID); huds.Remove(p.userID); sent.Remove(p.userID); joining.Remove(p.userID); setCat.Remove(p.userID);
        }
        // the player is awake after connecting (or the plugin loaded): HUDs and first-join intake
        void PlayerReady(BasePlayer p)
        {
            if (!Real(p) || !p.IsConnected) return;
            var d = D(p);
            if (p.IsSleeping()) { joining.Add(p.userID); return; }
            ShowHuds(p);
            LawReady(p); QuestsReady(p);
            if (!d.SeenWelcome) { d.SeenWelcome = true; Open(p, "welcome"); }
        }
        void ShowHuds(BasePlayer p)
        {
            var d = D(p);
            if (d.HudOff) { foreach (var h in new[] { "hud_main", "quest_hud", "npc_tracker" }) Close(p, h); return; }
            Open(p, "hud_main");
            QuestHudUpdate(p);
            LawHud(p);
        }
        void OnPlayerRespawned(BasePlayer p) { if (Real(p)) { LawRespawned(p); timer.Once(1f, () => { if (p != null && p.IsConnected) ShowHuds(p); }); } }

        // ---------- timers
        int tick;
        void Tick1()
        {
            tick++;
            var list = BasePlayer.activePlayerList.ToList();
            foreach (var p in list)
            {
                if (!Real(p) || p.IsSleeping() || p.IsDead()) continue;
                try { ZonesTick(p); } catch (Exception e) { PrintError("Zones tick: " + e.Message); }
                try { RollCallSeen(p); } catch (Exception e) { PrintError("Roll call: " + e.Message); }
            }
            try { RollCallTick(); } catch (Exception e) { PrintError("Roll call tick: " + e.Message); }
            try { LawTick1(); } catch (Exception e) { PrintError("Law tick: " + e.Message); }
            try { PropsTick1(); } catch (Exception e) { PrintError("Props tick: " + e.Message); }
            try { NpcTick1(); } catch (Exception e) { PrintError("NPC tick: " + e.Message); }
        }
        void Tick2()
        {
            try { QuestsTick2(); } catch (Exception e) { PrintError("Quests tick: " + e.Message); }
            try { LawTick2(); } catch (Exception e) { PrintError("Law tick 2: " + e.Message); }
            try { MarkersTick(); } catch (Exception e) { PrintError("Markers tick: " + e.Message); }
        }
        void Tick5()
        {
            try { ApsTick5(); } catch (Exception e) { PrintError("APS tick: " + e.Message); }
            foreach (var p in BasePlayer.activePlayerList) if (Real(p) && IsOpen(p, "hud_main")) Refresh(p, "hud_main");
            if (adminMarkers.Count > 0) try { AdminMarkersTick(); } catch (Exception e) { PrintError("Markers: " + e.Message); }
        }
        void Tick60()
        {
            try { ProfTick60(); } catch (Exception e) { PrintError("Wage tick: " + e.Message); }
            try { PianoTick60(); } catch (Exception e) { PrintError("Piano tick: " + e.Message); }
            try { LawTick60(); } catch (Exception e) { PrintError("Jail tick: " + e.Message); }
            try { ApsTick60(); } catch (Exception e) { PrintError("Rent tick: " + e.Message); }
            try { QuestsTick60(); } catch (Exception e) { PrintError("Quest tick: " + e.Message); }
        }

        // ---------- input: E (use) on an NPC, a prop or a door prompt; R and right mouse in the build HUD; middle mouse for zone marking
        void OnPlayerInput(BasePlayer p, InputState input)
        {
            if (p == null || input == null || !Real(p)) return;
            if (input.WasJustPressed(BUTTON.USE))
            {
                if (DoorPickUse(p)) return;
                if (AnyMenu(p)) return;
                if (NpcUse(p)) return;
                if (PropUse(p)) return;
                if (ApsUse(p)) return;
            }
            else if (input.WasJustReleased(BUTTON.USE)) PropRelease(p);
            if (input.WasJustPressed(BUTTON.FIRE_THIRD)) ZoneMarkPoint(p);
            if (input.WasJustPressed(BUTTON.RELOAD)) BuildKey(p, "rotate");
        }
        // each second: what the player looks at (rent prompt, prop prompt); only players near a marked door or prop do a ray
        void LookTick(BasePlayer p) { ApsLook(p); PropLook(p); }
        void LookFast()
        {
            foreach (var p in BasePlayer.activePlayerList)
            {
                if (!Real(p) || p.IsSleeping() || p.IsDead()) continue;
                try { LookTick(p); } catch (Exception e) { PrintError("Look tick: " + e.Message); }
            }
        }

        // text boxes: "bcp.ui input <menu>.<part id>" (Enter) carry the typed text
        void MenuInput(BasePlayer p, string part, string text)
        {
            var dot = part.IndexOf('.'); if (dot < 0) return;
            var menu = part.Substring(0, dot); var id = part.Substring(dot + 1);
            text = (text ?? "").Trim();
            Action<BasePlayer, string, string> h;
            if (inputs.TryGetValue(menu, out h)) h(p, id, text);
        }
        readonly Dictionary<string, Action<BasePlayer, string, string>> inputs = new Dictionary<string, Action<BasePlayer, string, string>>();
        void OnInput(string menu, Action<BasePlayer, string, string> h) { inputs[menu] = h; }

        // a normal menu was closed with X / outside / CLOSE
        void OnMenuClosed(BasePlayer p, string menu)
        {
            if (menu == "npc_permits") LawPermitsClosed(p);
            if (menu == "prop_minigame") PropMgQuit(p, false);
        }
