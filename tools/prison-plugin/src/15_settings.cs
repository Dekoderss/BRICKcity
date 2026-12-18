        // ---------- /bca settings: one scrollable page with every number, switch and item list the plugin uses.
        // Built by hand (not from the editor export). A change saves at once; only the changed row is redrawn so the scroll stays put.
        class SetItem { public string Key, Cat, Label, Hint, Unit = "", Kind = "int"; public Func<double> Num; public Func<string> Str; public Action<string> Put; public string Def; public double Min, Max = 1000000; }

        static readonly string[] SetCats = { "ECONOMY", "HOMES", "BUILDING", "LAW & JAIL", "PERMITS", "TAXI & QUESTS", "LEVELS & JOBS", "SWITCHES", "ITEM LISTS", "LIMITS", "ADMIN TOOLS", "PIANOMAN" };
        static readonly Dictionary<string, string> SetCatInfo = new Dictionary<string, string>
        {
            ["ECONOMY"] = "Money in: start cash, roll call and the starter kit.", ["HOMES"] = "Rent, deposits, eviction and the sky slots for apartments.",
            ["BUILDING"] = "What each piece and tier costs in the build editor.", ["LAW & JAIL"] = "Stars, fines, bounties, stops and jail time.",
            ["PERMITS"] = "Gun, taxi and build permits: price, renewal, length and level.", ["TAXI & QUESTS"] = "Taxi fares and how quests start.",
            ["LEVELS & JOBS"] = "REP curve, job pay and parole.", ["SWITCHES"] = "Features you can turn on or off.",
            ["ITEM LISTS"] = "Item shortnames, comma separated.", ["LIMITS"] = "Deployable points every player gets.", ["ADMIN TOOLS"] = "Broadcast to everyone, and every online player's cash.", ["PIANOMAN"] = "Songs the pianists play: vocals link and piano notes. Pianists, zones and kits: /pianoman.",
        };
        // field|category|label|hint (fields not listed still show, under ECONOMY)
        static readonly string[] SetText =
        {
            "StartCash|ECONOMY|Start cash|Money a new inmate gets on first join.", "RollCallCash|ECONOMY|Roll call pay|Paid for reaching a roll call zone in time.",
            "RollCallRep|ECONOMY|Roll call REP|REP for each roll call.", "RollCallHours|ECONOMY|Roll call every|Hours between roll calls.",
            "PianoAtRollCall|PIANOMAN|Roll call shows|Pianists walk up in their zones when a roll call starts (each pianist also has its own switch).", "RollCallMinutes|ECONOMY|Roll call lasts|Minutes players get to reach a roll call zone. Zones: /zadmin, Players, Roll call.", "KitItems|ITEM LISTS|Starter kit|shortname:amount, given on first join and after jail.",
            "DoorRentCell|HOMES|Cell rent|Per day. Small cells.", "DoorRentApartment|HOMES|Apartment rent|Per day. Medium homes.", "DoorRentVip|HOMES|VIP suite rent|Per day. Big homes.",
            "VipDiscountPct|HOMES|VIP discount|Rent off for the vip group.", "MaxDaysAhead|HOMES|Max days paid ahead|Most days of rent a tenant can prepay.",
            "GraceHours|HOMES|Eviction after|Hours after rent runs out before eviction.", "WarnHours|HOMES|Rent warning|Hours before rent runs out that tenants are warned.",
            "KeysMax|HOMES|Keys per home|How many friends can get a key.", "LockerDays|HOMES|Locker keeps items|Days an evicted tenant's items wait in the locker.",
            "ExitRentPerDay|HOMES|Emergency exit rent|Per day for each extra exit (free for VIP).", "FurnishPrice|HOMES|Furnish price|Bed, box, table and lantern, once.",
            "MaxExits|HOMES|Max emergency exits|Per home.", "DefaultHouses|HOMES|Default houses|Use ready-made houses instead of player designs.",
            "SkyHeight|HOMES|Sky build height|Advanced: metres up where apartments are built.", "SkySlot|HOMES|Sky slot size|Advanced: metres between apartments in the sky.",
            "PieceLimit|BUILDING|Pieces per home|Most building pieces one apartment can have.", "RefundPct|BUILDING|Remove refund|Money back when a piece is removed.",
            "AdminsCommitNoCrimes|LAW & JAIL|Admins never get stars|Admins can test without crimes.", "AirlockLoiterSeconds|LAW & JAIL|Airlock loiter time|Seconds in the airlock before guards react.",
            "TaxiBaseFare|TAXI & QUESTS|Taxi base fare|Every ride starts at this, plus $1 per 25 m.", "TaxiMaxFare|TAXI & QUESTS|Taxi max fare|A ride never costs more.",
            "TaxiCallFee|TAXI & QUESTS|Taxi call fee|Extra to call a taxi to you.", "TaxiBlockStars|TAXI & QUESTS|No taxi from stars|Wanted players with this many stars can't ride.",
            "TaxiCallSeconds|TAXI & QUESTS|Taxi arrives in|Seconds after a call.", "MaxActiveQuests|TAXI & QUESTS|Active quests|How many quests a player can run at once.",
            "AutoStartM1|TAXI & QUESTS|Auto start Mission 1|New players get the first story mission.",
            "Pistols|ITEM LISTS|Pistols|Need a pistol permit.", "PermitRifles|ITEM LISTS|Permit rifles|Need a rifle permit.", "Contraband|ITEM LISTS|Contraband|Always illegal.",
            "Lockpicks|ITEM LISTS|Lockpicks|Items that count as a lockpick.", "Masks|ITEM LISTS|Masks|Hide the face: witnesses can't name you.",
            "MaxStars|LAW & JAIL|Max stars|Highest wanted level.", "DecayUnseenSeconds|LAW & JAIL|Star decay|Seconds unseen by guards to lose one star.",
            "DecaySlowFromStars|LAW & JAIL|Slow decay from|At this many stars decay takes twice as long.", "FineGreen|LAW & JAIL|Small fine|Minor crimes.",
            "FineYellow|LAW & JAIL|Medium fine|Serious crimes.", "FineRed|LAW & JAIL|Big fine|Violent crimes.", "BountyPerStar|LAW & JAIL|Bounty per star|Paid to whoever brings the wanted player in.",
            "FineClearsMaxStars|LAW & JAIL|Fine clears up to|Paying fines clears stars up to this many.", "WarrantAfterHours|LAW & JAIL|Warrant after|Hours an unpaid fine waits before a warrant.",
            "JailStars|LAW & JAIL|Jail from stars|Guards arrest instead of fining from this many stars.", "JailSecondsPerStar|LAW & JAIL|Jail per star|Seconds of jail for each star.",
            "JailMinSeconds|LAW & JAIL|Shortest jail|Seconds.", "JailChoreSeconds|LAW & JAIL|Chore cuts|Seconds off jail per chore.",
            "CrimeCooldownSeconds|LAW & JAIL|Crime cooldown|Seconds before the same crime counts again.", "StopCooldownSeconds|LAW & JAIL|Stop cooldown|Seconds before a guard stops the same player again.",
            "StopCountdownSeconds|LAW & JAIL|Stop countdown|Seconds to comply when a guard stops you.", "StopFleeMeters|LAW & JAIL|Flee distance|Metres away from a stop that counts as fleeing.",
            "FinePistolItem|LAW & JAIL|Fine per pistol|Carrying a pistol without a permit.", "FineRifleItem|LAW & JAIL|Fine per rifle|Carrying a rifle without a permit.",
            "BountyPairMinutes|LAW & JAIL|Bounty farm guard|Minutes before the same pair can earn a bounty again.", "OfficerPayPerStar|LAW & JAIL|Officer pay per star|Paid to guards for an arrest.",
            "CleanSearchRep|LAW & JAIL|Clean search REP|REP for passing a search clean.",
            "PistolPermitPrice|PERMITS|Pistol permit|Price.", "PistolPermitRenew|PERMITS|Pistol renew|Price to renew.", "PistolPermitDays|PERMITS|Pistol permit length|Days.", "PistolPermitLevel|PERMITS|Pistol permit level|Lowest level to buy.",
            "RiflePermitPrice|PERMITS|Rifle permit|Price.", "RiflePermitRenew|PERMITS|Rifle renew|Price to renew.", "RiflePermitDays|PERMITS|Rifle permit length|Days.", "RiflePermitLevel|PERMITS|Rifle permit level|Lowest level to buy.",
            "TaxiPermitPrice|PERMITS|Taxi licence|Price.", "TaxiPermitRenew|PERMITS|Taxi renew|Price to renew.", "TaxiPermitDays|PERMITS|Taxi licence length|Days.", "TaxiPermitLevel|PERMITS|Taxi licence level|Lowest level to buy.",
            "BuildPermitPrice|PERMITS|Build permit|Price.", "BuildPermitRenew|PERMITS|Build renew|Price to renew.", "BuildPermitDays|PERMITS|Build permit length|Days.",
            "WeaponsmithCarriesPistols|PERMITS|Weaponsmiths carry pistols|Weaponsmith job counts as a pistol permit.",
        };
        static readonly Dictionary<string, string> ProfText = new Dictionary<string, string>
        {
            ["rep_base"] = "REP for level 2|REP the first level-up needs.", ["rep_exp"] = "REP curve|Each level needs this times more REP.", ["max_level"] = "Max level|Highest player level.",
            ["points_per_level"] = "Skill points per level|", ["bonus_every"] = "Bonus point every|Levels between bonus skill points (0 = never).", ["job_max"] = "Max job level|",
            ["job_base"] = "Job XP for level 2|", ["job_exp"] = "Job XP curve|", ["pay_every"] = "Paycheck every|Minutes between job paychecks.", ["switch_cd"] = "Job switch cooldown|Minutes before a player can change job again.",
            ["max_paroles"] = "Max paroles|Times a player can reset a full skill tree for a bonus.", ["parole_bonus"] = "Parole bonus|REP bonus per parole (0.10 = +10%).",
            ["parole_chance"] = "Parole chance|% chance the board grants parole.", ["clean_scrap"] = "Clean record scrap|Scrap paid on parole with a clean record.", ["plan_slots"] = "Saved skill plans|",
        };
        static readonly Dictionary<string, string> ToggleText = new Dictionary<string, string>
        {
            ["levelup_popup"] = "Level-up popup|Show the big popup on level up.", ["rep_kills"] = "REP for kills|Killing wanted players gives REP.", ["hud_stars"] = "Stars on HUD|Show wanted stars on the HUD.",
            ["open_by_cmd"] = "Jobs by command only|Players open jobs with /jobs, not from NPCs.", ["job_bench"] = "Job needs a bench|Job perks only work at a workbench.",
            ["pay_offline"] = "Pay offline players|Paychecks while offline (off stops AFK money).", ["favours"] = "Favours|NPC favours in the job menu.",
            ["stars_block"] = "Stars block jobs|Wanted players get no paycheck.", ["board"] = "Mission board|Board missions are on.",
        };
        readonly Dictionary<ulong, string> setCat = new Dictionary<ulong, string>();
        static readonly Cfg CfgDefaults = new Cfg();

        void SettingsInit() { Route("bcaset", CmdSettings, true); }

        static string Human(string field) { var s = Regex.Replace(field, "(?<=[a-z])(?=[A-Z])", " ").Replace("_", " ").ToLowerInvariant(); return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }
        string SetCatOf(BasePlayer p) { string c; return setCat.TryGetValue(p.userID, out c) ? c : SetCats[0]; }
        static string UnitOf(string field)
        {
            if (Regex.IsMatch(field, "Price|Cash|Fee|Fare|Fine|Bounty|Rent|Pay|Renew")) return "$";
            if (field.EndsWith("Pct")) return "%"; if (field.Contains("Seconds")) return "s"; if (field.Contains("Hours")) return "h";
            if (field.Contains("Days")) return "days"; if (field.Contains("Minutes")) return "min"; if (field.Contains("Meters")) return "m"; return "";
        }
        static string Fmt(double v) { return v.ToString(Math.Abs(v - Math.Round(v)) < 1e-9 ? "0" : "0.###", CultureInfo.InvariantCulture); }
        static bool TryNum(string s, out double v) { return double.TryParse((s ?? "").Replace("$", "").Replace(",", "").Replace("%", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }

        List<SetItem> SetItems()
        {
            var list = new List<SetItem>();
            var text = SetText.Select(s => s.Split('|')).ToDictionary(x => x[0], x => x);
            foreach (var f in typeof(Cfg).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (f.Name == "StorageBase") continue;   // limits use their own base (LIMITS tab)
                if (f.Name.StartsWith("Piano") && f.Name != "PianoAtRollCall") continue;   // pianists live in /pianoman; the rest is old single-pianist data
                string[] t; text.TryGetValue(f.Name, out t);
                var fi = f; var it = new SetItem { Key = "cfg." + f.Name, Cat = t != null ? t[1] : "ECONOMY", Label = t != null ? t[2] : Human(f.Name), Hint = t != null ? t[3] : "", Unit = UnitOf(f.Name) };
                if (f.FieldType == typeof(int)) { it.Num = () => (int)fi.GetValue(cfg); it.Put = s => fi.SetValue(cfg, (int)Math.Round(double.Parse(s, CultureInfo.InvariantCulture))); it.Def = Fmt((int)fi.GetValue(CfgDefaults)); }
                else if (f.FieldType == typeof(float)) { it.Kind = "float"; it.Num = () => (float)fi.GetValue(cfg); it.Put = s => fi.SetValue(cfg, float.Parse(s, CultureInfo.InvariantCulture)); it.Def = Fmt((float)fi.GetValue(CfgDefaults)); }
                else if (f.FieldType == typeof(bool)) { it.Kind = "bool"; it.Str = () => (bool)fi.GetValue(cfg) ? "ON" : "OFF"; it.Put = s => fi.SetValue(cfg, s == "ON"); it.Def = (bool)fi.GetValue(CfgDefaults) ? "ON" : "OFF"; }
                else if (f.FieldType == typeof(string)) { it.Kind = "text"; it.Str = () => (string)fi.GetValue(cfg); it.Put = s => fi.SetValue(cfg, s.Trim()); it.Def = (string)fi.GetValue(CfgDefaults); }
                else if (f.FieldType == typeof(List<string>)) { it.Kind = "list"; it.Str = () => string.Join(", ", (List<string>)fi.GetValue(cfg)); it.Put = s => fi.SetValue(cfg, SplitList(s)); it.Def = string.Join(", ", (List<string>)fi.GetValue(CfgDefaults)); }
                else if (f.FieldType == typeof(Dictionary<string, int>))
                {
                    var dict = (Dictionary<string, int>)fi.GetValue(cfg); var defs = (Dictionary<string, int>)fi.GetValue(CfgDefaults);
                    var what = f.Name == "PiecePrice" ? "Piece price: " : f.Name == "TierPrice" ? "Tier extra: " : Human(f.Name) + ": ";
                    foreach (var k in dict.Keys.ToList())
                    {
                        var key = k; int dv;
                        list.Add(new SetItem { Key = "cfg." + f.Name + "." + k, Cat = t != null ? t[1] : "BUILDING", Label = what + k, Hint = f.Name == "TierPrice" ? "Added to every piece built in this tier." : "Cost of one piece (stone).", Unit = "$",
                            Num = () => { int v; return ((Dictionary<string, int>)fi.GetValue(cfg)).TryGetValue(key, out v) ? v : 0; },
                            Put = s => ((Dictionary<string, int>)fi.GetValue(cfg))[key] = (int)Math.Round(double.Parse(s, CultureInfo.InvariantCulture)), Def = defs.TryGetValue(k, out dv) ? Fmt(dv) : "" });
                    }
                    continue;
                }
                else continue;
                if (it.Unit == "%") it.Max = 100;
                list.Add(it);
            }
            foreach (var kv in NumRange)
            {
                var k = kv.Key; string tx; var parts = ProfText.TryGetValue(k, out tx) ? tx.Split('|') : new[] { Human(k), "" };
                list.Add(new SetItem { Key = "prof." + k, Cat = "LEVELS & JOBS", Label = parts[0], Hint = parts[1], Kind = kv.Value[0] % 1 != 0 || kv.Value[2] <= 3 ? "float" : "int", Min = kv.Value[1], Max = kv.Value[2],
                    Unit = k == "pay_every" || k == "switch_cd" ? "min" : k == "parole_chance" ? "%" : "", Num = () => PN(k), Put = s => profCfg.Num[k] = double.Parse(s, CultureInfo.InvariantCulture), Def = Fmt(kv.Value[0]) });
            }
            foreach (var j in jobs)
            {
                var job = j;
                list.Add(new SetItem { Key = "job." + j.Id + ".on", Cat = "LEVELS & JOBS", Label = j.Name + " job", Hint = j.Kind.ToLowerInvariant() + " - players can take it", Kind = "bool", Str = () => job.Enabled ? "ON" : "OFF", Put = s => job.Enabled = s == "ON", Def = "ON" });
                list.Add(new SetItem { Key = "job." + j.Id + ".pay", Cat = "LEVELS & JOBS", Label = j.Name + " pay", Hint = "Paycheck at job level 1.", Unit = "$", Num = () => job.PayBase, Put = s => job.PayBase = (int)Math.Round(double.Parse(s, CultureInfo.InvariantCulture)), Def = "" });
                list.Add(new SetItem { Key = "job." + j.Id + ".lvl", Cat = "LEVELS & JOBS", Label = j.Name + " pay per level", Hint = "Added to the paycheck for each job level.", Unit = "$", Num = () => job.PayPerLevel, Put = s => job.PayPerLevel = (int)Math.Round(double.Parse(s, CultureInfo.InvariantCulture)), Def = "5" });
            }
            foreach (var k in ToggleKeys)
            {
                var key = k; string tx; var parts = ToggleText.TryGetValue(k, out tx) ? tx.Split('|') : new[] { Human(k), "" };
                list.Add(new SetItem { Key = "tog." + k, Cat = "SWITCHES", Label = parts[0], Hint = parts[1], Kind = "bool", Str = () => PT(key) ? "ON" : "OFF", Put = s => profCfg.Toggles[key] = s == "ON", Def = k == "open_by_cmd" || k == "job_bench" || k == "pay_offline" ? "OFF" : "ON" });
            }
            list.Add(new SetItem { Key = "lim.base", Cat = "LIMITS", Label = "Base points", Hint = "Deployable points every player has.", Num = () => limitData.Base, Put = s => limitData.Base = (int)Math.Round(double.Parse(s, CultureInfo.InvariantCulture)), Def = "15" });
            list.Add(new SetItem { Key = "lim.perk", Cat = "LIMITS", Label = "Storage perk points", Hint = "Extra points for skill perk ranks 1, 2, 3 (comma separated).", Kind = "list", Str = () => string.Join(", ", limitData.Perk), Put = s => limitData.Perk = SplitList(s).Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToList(), Def = "10, 20, 30" });
            list.Add(new SetItem { Key = "adm.broadcast", Cat = "ADMIN TOOLS", Label = "Broadcast", Hint = "Type a message and press Enter: every player sees it in chat.", Kind = "text", Str = () => "", Def = "",
                Put = s => { if (s.Trim() == "") return; foreach (var x in BasePlayer.activePlayerList) x.ChatMessage("<color=#f5c518>[CITY] " + s.Trim() + "</color>"); } });
            foreach (var pl in BasePlayer.activePlayerList.Where(Real).OrderBy(x => x.displayName))
            {
                var t = pl; var d = D(t); var apt = AptOf(t.userID);
                list.Add(new SetItem { Key = "adm.cash." + t.UserIDString, Cat = "ADMIN TOOLS", Label = t.displayName, Unit = "$", Def = "",
                    Hint = "Cash.  Level " + d.Level + ",  " + d.Stars + " stars,  " + (apt != null ? DoorOf(apt).Label : "no home") + ",  path " + d.Path,
                    Num = () => D(t).Cash, Put = s => { var dd = D(t); var n = (long)Math.Round(double.Parse(s, CultureInfo.InvariantCulture)); CashNote(dd, n - dd.Cash, "admin"); dd.Cash = n; HudDirty(t); } });
            }
            PianoSettings(list);
            return list;
        }
        static List<string> SplitList(string s) { return (s ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x != "").ToList(); }
        string Val(SetItem it) { return it.Num != null ? Fmt(it.Num()) : it.Str(); }
        bool Changed(SetItem it) { return it.Def != "" && it.Def != null && Val(it) != it.Def; }

        void SetSave(string key)
        {
            if (key.StartsWith("adm.")) return;
            if (key.StartsWith("cfg.")) SaveConfig();
            else if (key.StartsWith("lim.")) LimitsSave(true);
            else ProfSave(true);
        }

        void CmdSettings(BasePlayer p, string[] a)
        {
            var cat = SetCatOf(p);
            switch (Arg(a, 0))
            {
                case "close": setCat.Remove(p.userID); CuiHelper.DestroyUi(p, "bcp.settings"); return;
                case "back": setCat.Remove(p.userID); CuiHelper.DestroyUi(p, "bcp.settings"); Open(p, "hub_admin"); return;
                case "cat": { CloseTop(p); var c = SetCats.FirstOrDefault(x => x.Replace(" ", "").Replace("&", "") == Arg(a, 1)); if (c != null) setCat[p.userID] = c; SetDraw(p); return; }
                case "add": case "type": case "tog": case "reset":
                {
                    var items = SetItems(); var it = items.FirstOrDefault(x => x.Key == Arg(a, 1)); if (it == null) return;
                    string nv = null;
                    if (Arg(a, 0) == "reset") nv = it.Def;
                    else if (Arg(a, 0) == "tog" && it.Kind == "bool") nv = Val(it) == "ON" ? "OFF" : "ON";
                    else if (Arg(a, 0) == "add" && it.Num != null) { double step; if (!TryNum(Arg(a, 2), out step)) return; nv = Fmt(it.Num() + step); }
                    else if (Arg(a, 0) == "type") nv = Rest(a, 2);
                    if (nv == null) return;
                    if (it.Num != null)
                    {
                        double v; if (!TryNum(nv, out v)) { Msg(p, it.Label + ": type a number."); SetRow(p, items, it); return; }
                        v = Math.Max(it.Min, Math.Min(it.Max, v)); if (it.Kind == "int") v = Math.Round(v);
                        nv = v.ToString("0.####", CultureInfo.InvariantCulture);
                    }
                    var old = Val(it);
                    try { it.Put(nv); } catch { Msg(p, it.Label + ": that value doesn't fit."); SetRow(p, items, it); return; }
                    SetSave(it.Key); Log("settings", p.displayName + " " + it.Key + ": " + old + " -> " + Val(it));
                    SetRow(p, items, it); SetSide(p, items, cat); SetFoot(p);
                    return;
                }
            }
            CloseTop(p); setCat[p.userID] = cat; SetDraw(p);
        }

        // ---------- drawing
        const string SBg = "0.078 0.082 0.086 0.98", SHead = "0.047 0.047 0.051 1", SText = "0.925 0.914 0.886 1", SDim = "0.627 0.62 0.588 1", SRow = "0.118 0.122 0.129 0.96", SRow2 = "0.098 0.102 0.11 0.96";
        static string Rt(float x0, float y0, float x1, float y1) { return "{\"type\":\"RectTransform\",\"anchormin\":\"0 1\",\"anchormax\":\"0 1\",\"offsetmin\":\"" + F(x0) + " " + F(-y1) + "\",\"offsetmax\":\"" + F(x1) + " " + F(-y0) + "\"}"; }
        static string E(string name, string parent, string comps) { return "{\"name\":\"" + name + "\",\"parent\":\"" + parent + "\",\"components\":[" + comps + "]}"; }
        static string Img(string color) { return "{\"type\":\"UnityEngine.UI.Image\",\"color\":\"" + color + "\"}"; }
        static string Tx(string text, int size, string color, string align = "MiddleLeft", string font = "robotocondensed-bold.ttf") { return "{\"type\":\"UnityEngine.UI.Text\",\"text\":\"" + Esc(text) + "\",\"fontSize\":" + size + ",\"font\":\"" + font + "\",\"align\":\"" + align + "\",\"color\":\"" + color + "\"}"; }
        static string Bt(string cmd, string color) { return "{\"type\":\"UnityEngine.UI.Button\",\"command\":\"" + Esc(cmd) + "\",\"color\":\"" + color + "\",\"normalColor\":\"" + color + "\",\"highlightedColor\":\"" + Lighter(color) + "\",\"pressedColor\":\"" + Lighter(color) + "\",\"selectedColor\":\"" + color + "\"}"; }
        static string Full() { return "{\"type\":\"RectTransform\",\"anchormin\":\"0 0\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 0\",\"offsetmax\":\"0 0\"}"; }
        static void Button(List<string> o, string name, string parent, float x0, float y0, float x1, float y1, string cmd, string bg, string text, int size, string tc)
        {
            o.Add(E(name, parent, Bt(cmd, bg) + "," + Rt(x0, y0, x1, y1)));
            if (text != "") o.Add(E(name + ".t", name, Tx(text, size, tc, "MiddleCenter") + "," + Full()));
        }
        void SetSend(BasePlayer p, List<string> o, string destroy) { CuiHelper.DestroyUi(p, destroy); CuiHelper.AddUi(p, PngRx.Replace("[" + string.Join(",", o) + "]", x => PngId(x.Groups[1].Value))); }

        void SetDraw(BasePlayer p)
        {
            var cat = SetCatOf(p); var items = SetItems(); var rows = items.Where(x => x.Cat == cat).ToList();
            var o = new List<string>();
            o.Add(E("bcp.settings", "Overlay", "{\"type\":\"UnityEngine.UI.Image\",\"color\":\"0 0 0 0.72\",\"material\":\"assets/content/ui/uibackgroundblur.mat\"}," + Full() + ",{\"type\":\"NeedsCursor\"},{\"type\":\"NeedsKeyboard\"}"));
            o.Add(E("bcp.settings.win", "bcp.settings", Img(SBg) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 0.5\",\"anchormax\":\"0.5 0.5\",\"offsetmin\":\"-550 -320\",\"offsetmax\":\"550 320\"},{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 0.478 0.102 0.45\",\"distance\":\"1 -1\"}"));
            o.Add(E("bcp.settings.tex", "bcp.settings.win", "{\"type\":\"UnityEngine.UI.RawImage\",\"png\":\"__PNG_textures-tex-concrete.png__\",\"color\":\"1 1 1 0.05\"}," + Full()));
            // header: big marker title, live change count, back and close
            o.Add(E("bcp.settings.head", "bcp.settings.win", Img(SHead) + "," + Rt(0, 0, 1100, 70)));
            o.Add(E("bcp.settings.haz", "bcp.settings.head", "{\"type\":\"UnityEngine.UI.RawImage\",\"png\":\"__PNG_dividers-div-hazard.png__\",\"color\":\"1 1 1 0.9\"}," + Rt(0, 66, 1100, 70)));
            o.Add(E("bcp.settings.glow", "bcp.settings.head", Img("1 0.478 0.102 0.9") + "," + Rt(0, 0, 6, 66)));
            o.Add(E("bcp.settings.title", "bcp.settings.head", Tx("CITY SETTINGS", 30, "1 0.478 0.102 1", "MiddleLeft", "permanentmarker.ttf") + "," + Rt(24, 4, 600, 44)));
            o.Add(E("bcp.settings.sub", "bcp.settings.head", Tx("Every number the city runs on. Type a value and press Enter, nudge with - / +, click a switch. Saved the moment you change it.", 11, SDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(26, 42, 860, 62)));
            Button(o, "bcp.settings.back", "bcp.settings.head", 860, 16, 1036, 50, "bcp.c bcaset back", "0.188 0.192 0.2 1", "<  CONTROL ROOM", 12, SText);
            Button(o, "bcp.settings.x", "bcp.settings.head", 1046, 16, 1084, 50, "bcp.c bcaset close", "0.6 0.15 0.12 1", "X", 15, SText);
            // category title and the scrolling list
            o.Add(E("bcp.settings.cat", "bcp.settings.win", Tx(cat, 22, SText, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(236, 80, 700, 110)));
            o.Add(E("bcp.settings.catinfo", "bcp.settings.win", Tx(GetOr(SetCatInfo, cat, "") + "  -  " + rows.Count + " settings", 11, SDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(236, 108, 1084, 124)));
            float rowH = 58, contentH = Math.Max(456, rows.Count * rowH + 8);
            o.Add(E("bcp.settings.scroll", "bcp.settings.win", Img("0 0 0 0.25") + "," +
                "{\"type\":\"UnityEngine.UI.ScrollView\",\"vertical\":true,\"horizontal\":false,\"movementType\":\"Clamped\",\"inertia\":true,\"decelerationRate\":0.2,\"scrollSensitivity\":28," +
                "\"contentTransform\":{\"anchormin\":\"0 1\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 " + F(-contentH) + "\",\"offsetmax\":\"0 0\"}," +
                "\"verticalScrollbar\":{\"size\":8,\"autoHide\":false,\"handleColor\":\"1 0.478 0.102 0.85\",\"highlightColor\":\"1 0.6 0.25 1\",\"pressedColor\":\"1 0.6 0.25 1\",\"trackColor\":\"0.05 0.05 0.055 0.9\"}}," + Rt(232, 128, 1084, 584)));
            SetSend(p, o, "bcp.settings");
            for (int i = 0; i < rows.Count; i++) SetRow(p, items, rows[i]);
            SetSide(p, items, cat); SetFoot(p);
        }

        // one row; drawn alone after a change so the list keeps its scroll position
        void SetRow(BasePlayer p, List<SetItem> items, SetItem it)
        {
            var rows = items.Where(x => x.Cat == it.Cat).ToList(); int i = rows.IndexOf(it); if (i < 0) return;
            var n = "bcp.settings.r" + i; var ch = Changed(it); var o = new List<string>();
            float y0 = 4 + i * 58;
            o.Add(E(n, "bcp.settings.scroll", Img(i % 2 == 0 ? SRow : SRow2) + "," + Rt(6, y0, 834, y0 + 52)));
            o.Add(E(n + ".bar", n, Img(ch ? "1 0.478 0.102 1" : "1 1 1 0.08") + "," + Rt(0, 0, 4, 52)));
            o.Add(E(n + ".l", n, Tx(it.Label + (it.Unit != "" && it.Unit != "$" ? "  (" + it.Unit + ")" : ""), 14, SText) + "," + Rt(16, 6, 470, 28)));
            var hint = it.Hint + (ch ? "  Default: " + (it.Unit == "$" ? "$" : "") + it.Def + "." : "");
            o.Add(E(n + ".h", n, Tx(hint, 10, ch ? "1 0.72 0.45 1" : SDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(16, 27, it.Kind == "list" || it.Kind == "text" ? 420 : 540, 47)));
            var key = it.Key; var val = Val(it);
            if (it.Kind == "bool")
            {
                var on = val == "ON";
                Button(o, n + ".tg", n, 690, 12, 790, 40, "bcp.c bcaset tog " + key, on ? "0.239 0.863 0.518 0.95" : "0.25 0.1 0.1 0.95", on ? "ON" : "OFF", 14, on ? "0.05 0.1 0.06 1" : "1 0.55 0.5 1");
                o.Add(E(n + ".knob", n + ".tg", Img(on ? "0.05 0.1 0.06 0.55" : "1 1 1 0.25") + "," + Rt(on ? 78 : 4, 4, on ? 96 : 22, 24)));
            }
            else if (it.Kind == "list" || it.Kind == "text")
            {
                o.Add(E(n + ".box", n, Img("0.04 0.04 0.045 1") + "," + Rt(430, 10, 790, 42)));
                o.Add(E(n + ".in", n + ".box", "{\"type\":\"UnityEngine.UI.InputField\",\"text\":\"" + Esc(val) + "\",\"fontSize\":11,\"font\":\"robotocondensed-regular.ttf\",\"align\":\"MiddleLeft\",\"color\":\"" + (ch ? "1 0.72 0.45 1" : SText) + "\",\"command\":\"bcp.c bcaset type " + key + "\",\"characterLimit\":600,\"lineType\":\"SingleLine\",\"needsKeyboard\":true}," + Rt(8, 0, 352, 32)));
            }
            else
            {
                double v = it.Num(); double step = it.Kind == "float" ? (v < 5 ? 0.05 : 1) : it.Unit == "$" ? (v < 200 ? 10 : v < 2000 ? 50 : 250) : it.Unit == "s" ? (v < 120 ? 5 : 30) : it.Unit == "%" ? 5 : 1;
                Button(o, n + ".m", n, 560, 12, 596, 40, "bcp.c bcaset add " + key + " " + Fmt(-step), "0.188 0.192 0.2 1", "-", 18, SText);
                o.Add(E(n + ".box", n, Img("0.04 0.04 0.045 1") + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"" + (ch ? "1 0.478 0.102 0.8" : "1 1 1 0.12") + "\",\"distance\":\"1 -1\"}," + Rt(600, 10, 706, 42)));
                o.Add(E(n + ".in", n + ".box", "{\"type\":\"UnityEngine.UI.InputField\",\"text\":\"" + Fmt(v) + "\",\"fontSize\":15,\"font\":\"robotocondensed-bold.ttf\",\"align\":\"MiddleCenter\",\"color\":\"" + (ch ? "1 0.72 0.45 1" : SText) + "\",\"command\":\"bcp.c bcaset type " + key + "\",\"characterLimit\":12,\"lineType\":\"SingleLine\",\"needsKeyboard\":true}," + Full()));
                if (it.Unit == "$") o.Add(E(n + ".cur", n + ".box", Tx("$", 11, SDim, "MiddleLeft") + "," + Rt(5, 0, 20, 32)));
                Button(o, n + ".p", n, 710, 12, 746, 40, "bcp.c bcaset add " + key + " " + Fmt(step), "0.188 0.192 0.2 1", "+", 18, SText);
            }
            if (ch) Button(o, n + ".rs", n, 754, 14, 822, 38, "bcp.c bcaset reset " + key, "1 0.478 0.102 0.22", "RESET", 10, "1 0.72 0.45 1");
            else o.Add(E(n + ".ok", n, Tx("default", 9, "1 1 1 0.25", "MiddleCenter", "robotocondensed-regular.ttf") + "," + Rt(754, 14, 822, 38)));
            SetSend(p, o, n);
        }

        // category tabs with a count of changed values
        void SetSide(BasePlayer p, List<SetItem> items, string cat)
        {
            var o = new List<string>();
            o.Add(E("bcp.settings.side", "bcp.settings.win", Img("0 0 0 0") + "," + Rt(16, 80, 220, 584)));
            for (int i = 0; i < SetCats.Length; i++)
            {
                var c = SetCats[i]; var sel = c == cat; var inCat = items.Where(x => x.Cat == c).ToList(); var changed = inCat.Count(Changed);
                var n = "bcp.settings.side.c" + i; float y0 = i * 42f;   // 12 tabs fit the 504 px side column
                Button(o, n, "bcp.settings.side", 0, y0, 204, y0 + 38, "bcp.c bcaset cat " + c.Replace(" ", "").Replace("&", ""), sel ? "1 0.478 0.102 0.92" : "0.118 0.122 0.129 0.96", "", 12, SText);
                o.Add(E(n + ".l", n, Tx(c, 14, sel ? "0.08 0.05 0.02 1" : SText) + "," + Rt(14, 3, 200, 23)));
                o.Add(E(n + ".s", n, Tx(inCat.Count + " settings" + (changed > 0 ? "  -  " + changed + " changed" : ""), 9, sel ? "0.2 0.1 0.03 1" : changed > 0 ? "1 0.72 0.45 1" : SDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 22, 200, 38)));
                if (!sel) o.Add(E(n + ".a", n, Img(changed > 0 ? "1 0.478 0.102 1" : "1 1 1 0.06") + "," + Rt(0, 0, 3, 38)));
            }
            SetSend(p, o, "bcp.settings.side");
        }

        // live balance line: what an active player earns against what living costs
        void SetFoot(BasePlayer p)
        {
            var jobPay = jobs.Where(j => j.Enabled).Select(j => (double)j.PayBase + 10 * j.PayPerLevel).DefaultIfEmpty(0).Average();
            var perHour = jobPay * 60.0 / Math.Max(5, PN("pay_every")) + (double)cfg.RollCallCash / Math.Max(1, cfg.RollCallHours);
            Func<int, string> hrs = rent => perHour <= 0 ? "-" : (rent / perHour).ToString("0.0", CultureInfo.InvariantCulture) + " h";
            var text = "BALANCE   A job-level-10 player earns about " + Money((long)perHour) + "/h (pay + roll call).   Daily rent costs: cell " + hrs(cfg.DoorRentCell) + "  -  apartment " + hrs(cfg.DoorRentApartment) + "  -  VIP " + hrs(cfg.DoorRentVip) + " of work.   Pistol permit: " + hrs(cfg.PistolPermitPrice) + ".";
            var o = new List<string>();
            o.Add(E("bcp.settings.foot", "bcp.settings.win", Img("0.047 0.047 0.051 1") + "," + Rt(0, 596, 1100, 640)));
            o.Add(E("bcp.settings.foot.a", "bcp.settings.foot", Img("0.961 0.773 0.094 0.9") + "," + Rt(0, 0, 1100, 2)));
            o.Add(E("bcp.settings.foot.t", "bcp.settings.foot", Tx(text, 12, "0.961 0.773 0.094 1") + "," + Rt(24, 4, 1080, 42)));
            SetSend(p, o, "bcp.settings.foot");
        }
