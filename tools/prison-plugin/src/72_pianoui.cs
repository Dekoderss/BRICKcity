        // Piano Man admin window (/pianoman, or the Piano Man card in /bca) and Dress mode.
        // Dress mode opens the admin's inventory with a real 12-slot "tray" box on the right (loot panel) and a menu on top:
        // a scrollable grid of every item. Clicking an item puts a stack of the chosen amount in the tray; the admin drags it
        // to any slot of their own inventory and the tray slot refills. (Rust menus can't drop onto inventory slots themselves,
        // so the tray is what makes real drag and drop work.) Then SAVE ME AS HIS KIT copies what the admin wears and carries.
        partial class Cfg
        {
            public string PianoName = "Pianist";
            public bool PianoGod = true, PianoDropLoot = true;
        }
        class PmDress
        {
            public StorageContainer Box; public bool Filling, Testing;
            public string Cat = "ALL", Sort = "az", Find = ""; public int Pick, Amount = 1; public ulong Skin;
            public string[] Tray = new string[12];   // shortname|amount|skin per tray slot
        }
        readonly Dictionary<ulong, PmDress> pmDress = new Dictionary<ulong, PmDress>();
        readonly Dictionary<ulong, string> pmSure = new Dictionary<ulong, string>();   // second click confirms a delete
        const string PmBg = "0.086 0.082 0.075 0.98", PmHead = "0.055 0.051 0.047 1", PmCard = "0.149 0.141 0.129 0.96", PmCard2 = "0.118 0.11 0.102 0.96",
            PmAcc = "0.808 0.376 0.208 1", PmGood = "0.553 0.651 0.322 1", PmRed = "0.69 0.235 0.18 1", PmText = "0.906 0.878 0.82 1", PmDim = "0.62 0.596 0.553 1", PmBtn = "0.2 0.188 0.173 1", PmBox = "0.035 0.035 0.035 1";
        static readonly string[] PmCats = { "ALL", "HIS KIT", "ATTIRE", "WEAPON", "AMMO", "TOOL", "MEDICAL", "FOOD", "RESOURCES", "COMPONENT", "CONSTRUCT", "ITEMS", "ELECTRICAL", "TRAPS", "FUN", "MISC" };

        bool IsPianist(BaseEntity e) { return e is BasePlayer && pianoShows.Any(s => s.Contains(e)); }
        object PianoDamage(BaseCombatEntity ent) { return cfg.PianoGod && IsPianist(ent) ? (object)true : null; }
        void PianoDeath(BasePlayer p) { if (!cfg.PianoDropLoot && IsPianist(p)) p.inventory.Strip(); }

        void PianoUiStart() { Route("pianoman", CmdPianoMan, true); }
        void PianoUiStop()
        {
            foreach (var kv in pmDress) if (kv.Value.Box != null && !kv.Value.Box.IsDestroyed) kv.Value.Box.Kill();
            foreach (var p in BasePlayer.activePlayerList) foreach (var n in new[] { "bcp.pm", "bcp.pmd", "bcp.pmd.pill" }) CuiHelper.DestroyUi(p, n);
        }

        void PianoCopyKit(BasePlayer p)
        {
            cfg.PianoKit.Clear();
            foreach (var c in new[] { "wear", "belt", "main" })
                foreach (var it in PmCont(p, c).itemList) cfg.PianoKit.Add(c + ":" + it.info.shortname + ":" + it.amount + ":" + it.skin);
            SaveConfig();
        }
        static ItemContainer PmCont(BasePlayer p, string c) { return c == "wear" ? p.inventory.containerWear : c == "belt" ? p.inventory.containerBelt : p.inventory.containerMain; }
        // his kit as (container, shortname, amount, skin); the outfit list when no kit was saved
        List<string[]> PmKit() { return cfg.PianoKit.Count > 0 ? cfg.PianoKit.Select(k => k.Split(':')).Where(f => f.Length >= 4).ToList() : cfg.PianoOutfit.Select(s => new[] { "wear", s, "1", "0" }).ToList(); }

        void CmdPianoMan(BasePlayer p, string[] a)
        {
            var w = Arg(a, 0); string sure; pmSure.TryGetValue(p.userID, out sure); pmSure.Remove(p.userID);
            if (w == "d") { CmdPmDress(p, a.Skip(1).ToArray()); return; }
            switch (w)
            {
                case "back": CuiHelper.DestroyUi(p, "bcp.pm"); Open(p, "hub_admin"); return;
                case "close": CuiHelper.DestroyUi(p, "bcp.pm"); return;
                case "tog":
                    if (Arg(a, 1) == "roll") cfg.PianoAtRollCall = !cfg.PianoAtRollCall;
                    if (Arg(a, 1) == "god") cfg.PianoGod = !cfg.PianoGod;
                    if (Arg(a, 1) == "drop") cfg.PianoDropLoot = !cfg.PianoDropLoot;
                    SaveConfig(); break;
                case "name": { var n = Rest(a, 1); if (n != "") { cfg.PianoName = n.Length > 32 ? n.Substring(0, 32) : n; SaveConfig(); } break; }
                case "play": PmPlayHere(p, Arg(a, 1)); break;
                case "rollnow": PianoRollCall(true); Msg(p, "Piano Man walks up in every roll call (muster) zone now."); break;
                case "stop": PianoStop(); Msg(p, "Every Piano Man show stopped."); break;
                case "add": { var n = Rest(a, 1).Replace(" ", "_"); if (n != "" && !cfg.PianoSongs.ContainsKey(n)) { cfg.PianoSongs[n] = new PianoSong(); SaveConfig(); } break; }
                case "del": if (sure == "del " + Arg(a, 1)) { cfg.PianoSongs.Remove(Arg(a, 1)); SaveConfig(); } else pmSure[p.userID] = "del " + Arg(a, 1); break;
                case "on": { var s = PmSong(a); if (s != null) { s.On = !s.On; SaveConfig(); } break; }
                case "link": { var s = PmSong(a); if (s != null) { s.Vocals = Rest(a, 2); SaveConfig(); } break; }
                case "lead": { var s = PmSong(a); float d; if (s != null && float.TryParse(Arg(a, 2), NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { s.Lead = Mathf.Clamp(s.Lead + d, 0f, 30f); SaveConfig(); } break; }
                case "kit":
                    switch (Arg(a, 1))
                    {
                        case "copy": PianoCopyKit(p); Msg(p, "Saved: Piano Man now wears and carries what you have on you (" + cfg.PianoKit.Count + " items)."); break;
                        case "clear": if (sure == "kitclear") { cfg.PianoKit.Clear(); SaveConfig(); } else pmSure[p.userID] = "kitclear"; break;
                        case "load": PmLoadKit(p); break;
                        case "empty": if (sure == "empty") p.inventory.Strip(); else pmSure[p.userID] = "empty"; break;
                    }
                    break;
                case "dress": CuiHelper.DestroyUi(p, "bcp.pm"); PmdOpen(p); return;
            }
            CloseTop(p); CuiHelper.DestroyUi(p, "bcp.settings"); PmDraw(p);
        }
        PianoSong PmSong(string[] a) { PianoSong s; return cfg.PianoSongs.TryGetValue(Arg(a, 1), out s) ? s : null; }

        void PmPlayHere(BasePlayer p, string name)
        {
            var songs = cfg.PianoSongs.Where(x => x.Value.On && (x.Value.Notes != "" || x.Value.Vocals != "")).Select(x => x.Value).ToList();
            PianoSong song; if (!cfg.PianoSongs.TryGetValue(name, out song)) song = songs.Count > 0 ? songs[UnityEngine.Random.Range(0, songs.Count)] : null;
            if (song == null) { Msg(p, "No songs yet. Add one in the SONGS list."); return; }
            var fwd = p.eyes.HeadRay().direction; fwd.y = 0; fwd.Normalize();
            Vector3 at; if (!LookPoint(p, 30f, out at)) at = p.transform.position + fwd * 3f;
            PianoShow(p, at, YawOf(-fwd.x, -fwd.z), song);
        }

        void PmLoadKit(BasePlayer p)
        {
            if (p.inventory.containerWear.itemList.Count + p.inventory.containerBelt.itemList.Count + p.inventory.containerMain.itemList.Count > 0)
            { Msg(p, "Empty your inventory first (EMPTY MY INVENTORY), so nothing of yours gets lost."); return; }
            foreach (var f in PmKit())
            {
                int amt; ulong skin; int.TryParse(f[2], out amt); ulong.TryParse(f[3], out skin);
                var it = ItemManager.CreateByName(f[1], Math.Max(1, amt), skin); if (it == null) continue;
                if (!it.MoveToContainer(PmCont(p, f[0])) && !it.MoveToContainer(p.inventory.containerMain)) it.Remove();
            }
            Msg(p, "You now wear and carry Piano Man's kit. Change it, then SAVE ME AS HIS KIT.");
        }

        // ---------- the Piano Man window
        void PmDraw(BasePlayer p)
        {
            string sure; pmSure.TryGetValue(p.userID, out sure);
            var o = new List<string>();
            o.Add(E("bcp.pm", "Overlay", "{\"type\":\"UnityEngine.UI.Image\",\"color\":\"0 0 0 0.72\",\"material\":\"assets/content/ui/uibackgroundblur.mat\"}," + Full() + ",{\"type\":\"NeedsCursor\"},{\"type\":\"NeedsKeyboard\"}"));
            o.Add(E("bcp.pm.w", "bcp.pm", Img(PmBg) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 0.5\",\"anchormax\":\"0.5 0.5\",\"offsetmin\":\"-500 -300\",\"offsetmax\":\"500 300\"},{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0 0 0 0.6\",\"distance\":\"2 -2\"}"));
            o.Add(E("bcp.pm.hd", "bcp.pm.w", Img(PmHead) + "," + Rt(0, 0, 1000, 64)));
            o.Add(E("bcp.pm.hd.a", "bcp.pm.hd", Img(PmAcc) + "," + Rt(0, 0, 5, 64)));
            o.Add(E("bcp.pm.hd.l", "bcp.pm.hd", Img("1 1 1 0.05") + "," + Rt(0, 63, 1000, 64)));
            o.Add(E("bcp.pm.hd.t", "bcp.pm.hd", Tx("PIANO MAN", 28, PmAcc, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(22, 2, 400, 42)));
            o.Add(E("bcp.pm.hd.s", "bcp.pm.hd", Tx("The roll call pianist: when and where he plays, his songs, what he wears and drops.", 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(24, 40, 700, 58)));
            Button(o, "bcp.pm.back", "bcp.pm.hd", 850, 15, 980, 49, "bcp.c pianoman back", PmBtn, "<  BACK", 13, PmText);

            // left: the show
            PmCardBg(o, "bcp.pm.c1", 16, 76, 330, 586, "THE SHOW");
            PmToggle(o, "bcp.pm.c1", 0, "Plays at roll call", "Walks up in every muster zone when roll call starts.", cfg.PianoAtRollCall, "roll");
            PmToggle(o, "bcp.pm.c1", 1, "Can't be hurt", "Prisoners can't shoot or punch him.", cfg.PianoGod, "god");
            PmToggle(o, "bcp.pm.c1", 2, "Drops his loot", "If he is killed his kit drops as loot.", cfg.PianoDropLoot, "drop");
            o.Add(E("bcp.pm.c1.nl", "bcp.pm.c1", Tx("Name over his head", 12, PmText) + "," + Rt(14, 206, 300, 222)));
            o.Add(E("bcp.pm.c1.nb", "bcp.pm.c1", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 1 1 0.08\",\"distance\":\"1 -1\"}," + Rt(14, 224, 300, 250)));
            o.Add(E("bcp.pm.c1.ni", "bcp.pm.c1.nb", PmInput(cfg.PianoName, "bcp.c pianoman name", 13, "MiddleLeft", 32) + "," + Rt(8, 0, 280, 26)));
            var muster = zones.Count(z => ZoneReady(z) && RollRole(z) == "muster");
            var rot = cfg.PianoSongs.Values.Count(s => s.On && (s.Notes != "" || s.Vocals != ""));
            var info = "<color=#9e9888>Plays in</color>   " + PianoZonesText() + "\n" +
                       "<color=#9e9888>Next roll call</color>   " + (rollEnd > 0 ? "NOW" : "in " + Dur(rollNext - Now())) + "  (every " + cfg.RollCallHours + " h)\n" +
                       "<color=#9e9888>Songs in rotation</color>   " + rot + " of " + cfg.PianoSongs.Count + "  (random each time)\n" +
                       "<color=#9e9888>Shows running now</color>   " + pianoShows.Count;
            o.Add(E("bcp.pm.c1.ib", "bcp.pm.c1", Img("0 0 0 0.35") + "," + Rt(14, 262, 300, 368)));
            o.Add(E("bcp.pm.c1.it", "bcp.pm.c1.ib", Tx(info, 11, PmText, "UpperLeft", "robotocondensed-regular.ttf") + ",{\"type\":\"RectTransform\",\"anchormin\":\"0 0\",\"anchormax\":\"1 1\",\"offsetmin\":\"10 6\",\"offsetmax\":\"-8 -8\"}"));
            o.Add(E("bcp.pm.c1.zh", "bcp.pm.c1", Tx(muster == 0 ? "No muster zone yet: /zadmin, pick a zone, Players, Roll call = muster." : "Roll call zones and times are set in /zadmin and the ECONOMY settings.", 10, muster == 0 ? "1 0.6 0.45 1" : PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 372, 300, 400)));
            Button(o, "bcp.pm.play", "bcp.pm.c1", 14, 408, 300, 440, "bcp.c pianoman play", PmAcc, "PLAY HERE NOW  (random song, where you look)", 11, "0.08 0.05 0.03 1");
            Button(o, "bcp.pm.roll", "bcp.pm.c1", 14, 446, 300, 478, "bcp.c pianoman rollnow", PmBtn, "PLAY IN EVERY ROLL CALL ZONE NOW", 11, PmText);
            Button(o, "bcp.pm.stop", "bcp.pm.c1", 14, 484, 300, 516, "bcp.c pianoman stop", "0.3 0.12 0.1 1", "STOP ALL SHOWS", 11, "1 0.75 0.7 1");

            // middle: songs
            PmCardBg(o, "bcp.pm.c2", 342, 76, 668, 586, "SONGS");
            o.Add(E("bcp.pm.c2.ab", "bcp.pm.c2", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 1 1 0.08\",\"distance\":\"1 -1\"}," + Rt(14, 44, 312, 70)));
            o.Add(E("bcp.pm.c2.ap", "bcp.pm.c2.ab", Tx("+ new song: type a name, Enter", 11, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 290, 26)));
            o.Add(E("bcp.pm.c2.ai", "bcp.pm.c2.ab", PmInput("", "bcp.c pianoman add", 12, "MiddleLeft", 40) + "," + Rt(8, 0, 290, 26)));
            var songs = cfg.PianoSongs.OrderBy(x => x.Key).ToList(); float rowH = 100, ch = Math.Max(424, songs.Count * rowH + 6);
            o.Add(E("bcp.pm.sl", "bcp.pm.c2", Img("0 0 0 0.25") + "," + PmScroll(ch) + "," + Rt(14, 78, 312, 500)));
            for (int i = 0; i < songs.Count; i++)
            {
                var name = songs[i].Key; var s = songs[i].Value; var n = "bcp.pm.sl.r" + i; float y = 4 + i * rowH;
                var notes = s.Notes == "" ? 0 : s.Notes.Split(';').Count(x => x.Split(':').Length >= 4);
                o.Add(E(n, "bcp.pm.sl", Img(i % 2 == 0 ? PmCard : PmCard2) + "," + Rt(4, y, 288, y + rowH - 6)));
                o.Add(E(n + ".bar", n, Img(s.On ? PmGood : "1 1 1 0.1") + "," + Rt(0, 0, 3, rowH - 6)));
                o.Add(E(n + ".n", n, Tx(name, 14, PmText) + "," + Rt(12, 4, 180, 24)));
                o.Add(E(n + ".i", n, Tx((s.Vocals != "" ? "vocals" : "no vocals") + "  -  " + notes + " piano notes  -  " + F(s.Lead) + " s lead", 10, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(12, 22, 200, 38)));
                Button(o, n + ".on", n, 186, 6, 230, 26, "bcp.c pianoman on " + name, s.On ? PmGood : PmBtn, s.On ? "ON" : "OFF", 10, s.On ? "0.06 0.08 0.03 1" : PmDim);
                Button(o, n + ".del", n, 234, 6, 278, 26, "bcp.c pianoman del " + name, sure == "del " + name ? PmRed : PmBtn, sure == "del " + name ? "SURE?" : "DEL", 10, PmText);
                o.Add(E(n + ".lb", n, Img(PmBox) + "," + Rt(12, 42, 274, 64)));
                o.Add(E(n + ".li", n + ".lb", PmInput(s.Vocals, "bcp.c pianoman link " + name, 10, "MiddleLeft", 400) + "," + Rt(6, 0, 258, 22)));
                Button(o, n + ".lm", n, 12, 68, 34, 88, "bcp.c pianoman lead " + name + " -0.5", PmBtn, "-", 13, PmText);
                o.Add(E(n + ".lv", n, Tx("silence " + F(s.Lead) + " s", 10, PmText, "MiddleCenter", "robotocondensed-regular.ttf") + "," + Rt(34, 68, 104, 88)));
                Button(o, n + ".lp", n, 104, 68, 126, 88, "bcp.c pianoman lead " + name + " 0.5", PmBtn, "+", 13, PmText);
                Button(o, n + ".t", n, 186, 68, 278, 88, "bcp.c pianoman play " + name, PmAcc, "PLAY HERE", 10, "0.08 0.05 0.03 1");
            }
            o.Add(E("bcp.pm.c2.h", "bcp.pm.c2", Tx("Vocals link = a direct mp3 link. Piano notes come from Claude (send the song's audio) or the PIANOMAN tab in /bca settings.", 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 470, 312, 500)));

            // right: look and loot
            PmCardBg(o, "bcp.pm.c3", 680, 76, 984, 586, "LOOK & LOOT");
            var kit = PmKit();
            o.Add(E("bcp.pm.c3.s", "bcp.pm.c3", Tx(cfg.PianoKit.Count > 0 ? "His saved kit: " + kit.Count + " items" : "No kit saved: he wears the basic outfit", 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 42, 290, 58)));
            PmKitRow(o, "bcp.pm.c3.w", "WORN", kit.Where(f => f[0] == "wear").ToList(), 64, 8);
            PmKitRow(o, "bcp.pm.c3.b", "BELT", kit.Where(f => f[0] == "belt").ToList(), 138, 6);
            PmKitRow(o, "bcp.pm.c3.m", "BACKPACK", kit.Where(f => f[0] == "main").ToList(), 212, 8);
            Button(o, "bcp.pm.dress", "bcp.pm.c3", 14, 298, 290, 346, "bcp.c pianoman dress", PmAcc, "", 12, PmText);
            o.Add(E("bcp.pm.dress.t", "bcp.pm.dress", Tx("DRESS HIM", 18, "0.08 0.05 0.03 1", "MiddleCenter", "permanentmarker.ttf") + "," + Rt(0, 2, 276, 30)));
            o.Add(E("bcp.pm.dress.s", "bcp.pm.dress", Tx("opens your inventory with every item", 9, "0.15 0.08 0.04 1", "MiddleCenter", "robotocondensed-regular.ttf") + "," + Rt(0, 29, 276, 44)));
            Button(o, "bcp.pm.copy", "bcp.pm.c3", 14, 354, 290, 384, "bcp.c pianoman kit copy", "0.27 0.31 0.16 1", "SAVE WHAT I WEAR AND CARRY AS HIS KIT", 10, "0.88 0.95 0.75 1");
            Button(o, "bcp.pm.load", "bcp.pm.c3", 14, 390, 150, 420, "bcp.c pianoman kit load", PmBtn, "PUT HIS KIT ON ME", 10, PmText);
            Button(o, "bcp.pm.empty", "bcp.pm.c3", 154, 390, 290, 420, "bcp.c pianoman kit empty", sure == "empty" ? PmRed : PmBtn, sure == "empty" ? "SURE? CLICK AGAIN" : "EMPTY MY INVENTORY", 10, PmText);
            Button(o, "bcp.pm.clear", "bcp.pm.c3", 14, 426, 290, 456, "bcp.c pianoman kit clear", sure == "kitclear" ? PmRed : PmBtn, sure == "kitclear" ? "SURE? CLICK AGAIN" : "FORGET HIS KIT (basic outfit)", 10, PmText);
            o.Add(E("bcp.pm.c3.h", "bcp.pm.c3", Tx("How to: DRESS HIM, put on and carry what he should have, press SAVE ME AS HIS KIT. What he carries is his loot.", 10, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(14, 464, 290, 500)));
            SetSend(p, o, "bcp.pm");
        }

        void PmCardBg(List<string> o, string n, float x0, float y0, float x1, float y1, string title)
        {
            o.Add(E(n + ".sh", "bcp.pm.w", Img("0 0 0 0.45") + "," + Rt(x0 + 2, y0 + 3, x1 + 2, y1 + 3)));
            o.Add(E(n, "bcp.pm.w", Img(PmCard) + "," + Rt(x0, y0, x1, y1)));
            o.Add(E(n + ".hi", n, Img("1 1 1 0.05") + "," + Rt(0, 0, x1 - x0, 1)));
            o.Add(E(n + ".t", n, Tx(title, 15, PmText, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(14, 8, 300, 34)));
            o.Add(E(n + ".u", n, Img(PmAcc) + "," + Rt(14, 34, 54, 36)));
        }
        void PmToggle(List<string> o, string card, int i, string label, string hint, bool on, string key)
        {
            var n = card + ".tg" + i; float y = 46 + i * 52;
            o.Add(E(n, card, Img("0 0 0 0.2") + "," + Rt(14, y, 300, y + 46)));
            o.Add(E(n + ".l", n, Tx(label, 13, PmText) + "," + Rt(10, 4, 200, 24)));
            o.Add(E(n + ".h", n, Tx(hint, 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(10, 23, 214, 42)));
            Button(o, n + ".b", n, 218, 10, 280, 36, "bcp.c pianoman tog " + key, on ? PmGood : "0.26 0.11 0.09 1", on ? "ON" : "OFF", 12, on ? "0.06 0.08 0.03 1" : "1 0.65 0.6 1");
            o.Add(E(n + ".k", n + ".b", Img(on ? "0 0 0 0.35" : "1 1 1 0.2") + "," + Rt(on ? 48 : 4, 4, on ? 58 : 14, 22)));
        }
        void PmKitRow(List<string> o, string n, string label, List<string[]> items, float y, int slots)
        {
            o.Add(E(n, "bcp.pm.c3", Tx(label + (items.Count > slots ? "  +" + (items.Count - slots) + " more" : ""), 10, PmDim, "MiddleLeft") + "," + Rt(14, y, 290, y + 14)));
            for (int i = 0; i < slots; i++)
            {
                float x = 14 + i * 34.5f; var c = n + ".s" + i;
                o.Add(E(c, "bcp.pm.c3", Img("0 0 0 0.4") + "," + Rt(x, y + 18, x + 32, y + 50)));
                if (i >= items.Count) continue;
                var def = ItemManager.FindItemDefinition(items[i][1]); if (def == null) continue;
                ulong skin; ulong.TryParse(items[i][3], out skin);
                o.Add(E(c + ".i", c, PmIcon(def.itemid, skin) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.08 0.08\",\"anchormax\":\"0.92 0.92\"}"));
                if (items[i][2] != "1") o.Add(E(c + ".a", c, Tx("x" + items[i][2], 8, PmText, "LowerRight") + ",{\"type\":\"RectTransform\",\"anchormin\":\"0 0\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 1\",\"offsetmax\":\"-2 0\"}"));
            }
        }
        // shortcut: no skinid, a skin the client can't resolve is the likeliest cause of the AddUI crash; add it back once tested
        static string PmIcon(int itemid, ulong skin) { return "{\"type\":\"UnityEngine.UI.Image\",\"itemid\":" + itemid + "}"; }
        static string PmInput(string text, string cmd, int size, string align, int limit)
        {
            return "{\"type\":\"UnityEngine.UI.InputField\",\"text\":\"" + Esc(text) + "\",\"fontSize\":" + size + ",\"font\":\"robotocondensed-regular.ttf\",\"align\":\"" + align + "\",\"color\":\"0.906 0.878 0.82 1\",\"command\":\"" + Esc(cmd) + "\",\"characterLimit\":" + limit + ",\"lineType\":\"SingleLine\",\"needsKeyboard\":true}";
        }
        static string PmScroll(float contentH)
        {
            return "{\"type\":\"UnityEngine.UI.ScrollView\",\"vertical\":true,\"horizontal\":false,\"movementType\":\"Clamped\",\"inertia\":true,\"decelerationRate\":0.2,\"scrollSensitivity\":28," +
                "\"contentTransform\":{\"anchormin\":\"0 1\",\"anchormax\":\"1 1\",\"offsetmin\":\"0 " + F(-contentH) + "\",\"offsetmax\":\"0 0\"}," +
                "\"verticalScrollbar\":{\"size\":6,\"autoHide\":false,\"handleColor\":\"0.808 0.376 0.208 0.85\",\"highlightColor\":\"0.9 0.5 0.3 1\",\"pressedColor\":\"0.9 0.5 0.3 1\",\"trackColor\":\"0.03 0.03 0.03 0.9\"}}";
        }

        // ---------- Dress mode
        void CmdPmDress(BasePlayer p, string[] a)
        {
            PmDress s; if (!pmDress.TryGetValue(p.userID, out s)) { PmdOpen(p); return; }
            switch (Arg(a, 0))
            {
                case "pick":
                {
                    int id; if (!int.TryParse(Arg(a, 1), out id)) return; var def = ItemManager.FindItemDefinition(id); if (def == null) return;
                    s.Pick = id; s.Skin = 0;
                    var slot = Array.FindIndex(s.Tray, t => t != null && t.Split('|')[0] == def.shortname);
                    if (slot < 0) slot = Array.IndexOf(s.Tray, null);
                    if (slot < 0) { slot = 0; Array.Copy(s.Tray, 0, s.Tray, 1, s.Tray.Length - 1); PmdFillAll(s); }   // tray full: newest goes first, the oldest drops off
                    s.Tray[slot] = def.shortname + "|" + s.Amount + "|0"; PmdFill(s, slot);
                    PmdRight(p, s); PmdSel(p, s); return;
                }
                case "amt": case "amtset":
                {
                    int n; var def = ItemManager.FindItemDefinition(s.Pick);
                    if (Arg(a, 1) == "max") n = def != null ? def.stackable : 1; else if (!int.TryParse(Rest(a, 1), out n)) { PmdRight(p, s); return; }
                    s.Amount = Mathf.Clamp(n, 1, 1000000); PmdRetray(s); PmdRight(p, s); return;
                }
                case "skin": { ulong k; ulong.TryParse(Rest(a, 1), out k); s.Skin = k; PmdRetray(s); PmdRight(p, s); return; }
                case "cat": s.Cat = PmCats.FirstOrDefault(c => c.Replace(" ", "") == Arg(a, 1)) ?? "ALL"; PmdCats(p, s); PmdGrid(p, s); return;
                case "sort": s.Sort = Arg(a, 1); PmdCats(p, s); PmdGrid(p, s); return;
                case "find": s.Find = Rest(a, 1); PmdCats(p, s); PmdGrid(p, s); return;
                case "tray": Array.Clear(s.Tray, 0, s.Tray.Length); PmdFillAll(s); return;
                case "save": PianoCopyKit(p); Msg(p, "Saved: Piano Man wears and carries what you have on you (" + cfg.PianoKit.Count + " items)."); PmdRight(p, s); if (s.Cat == "HIS KIT") PmdGrid(p, s); return;
                case "test": PmdPause(p, true); Msg(p, "Test the kit. Open your inventory again and click KEEP DRESSING at the top to carry on."); return;
                case "resume": PmdOpen(p); return;
                case "done": CuiHelper.DestroyUi(p, "bcp.pmd.pill"); pmDress.Remove(p.userID); return;
                case "back": PmdPause(p, false); pmDress.Remove(p.userID); CuiHelper.DestroyUi(p, "bcp.pmd.pill"); PmDraw(p); return;
            }
        }

        void PmdOpen(BasePlayer p)
        {
            PmDress s; if (!pmDress.TryGetValue(p.userID, out s)) pmDress[p.userID] = s = new PmDress();
            CloseTop(p); CuiHelper.DestroyUi(p, "bcp.pm"); CuiHelper.DestroyUi(p, "bcp.settings"); CuiHelper.DestroyUi(p, "bcp.pmd.pill");
            s.Testing = false;
            if (s.Box == null || s.Box.IsDestroyed)
            {
                var pos = p.transform.position; pos.y = Mathf.Min(pos.y, TerrainMeta.HeightMap.GetHeight(pos)) - 4f;   // under the ground, out of sight
                var box = GameManager.server.CreateEntity("assets/prefabs/deployable/large wood storage/box.wooden.large.prefab", pos) as StorageContainer;
                if (box == null) { Msg(p, "Couldn't make the item tray."); return; }
                box.enableSaving = false; box.Spawn();
                foreach (var c in box.GetComponents<DestroyOnGroundMissing>()) UnityEngine.Object.Destroy(c);
                foreach (var c in box.GetComponents<GroundWatch>()) UnityEngine.Object.Destroy(c);
                box.inventory.capacity = s.Tray.Length;
                box.inventory.canAcceptItem = (who, it, slot) => s.Filling;   // the tray only hands items out
                var prev = box.inventory.onItemAddedRemoved;
                box.inventory.onItemAddedRemoved = (it, added, who) => { if (prev != null) prev(it, added, who); if (!added) NextTick(() => PmdFillAll(s)); };
                s.Box = box; PmdFillAll(s);
            }
            timer.Once(0.25f, () =>
            {
                if (p == null || !p.IsConnected || s.Box == null || s.Box.IsDestroyed) return;
                if (!s.Box.PlayerOpenLoot(p, "generic_resizable", false)) { Msg(p, "Couldn't open the item tray."); return; }
                PmdDraw(p, s);
            });
        }

        // inventory closed, TEST or BACK: tray and menu go away; a small KEEP DRESSING bar waits inside the inventory
        void PmdPause(BasePlayer p, bool pill)
        {
            PmDress s; if (!pmDress.TryGetValue(p.userID, out s)) return;
            var box = s.Box; s.Box = null; s.Testing = pill;
            CuiHelper.DestroyUi(p, "bcp.pmd");
            if (box != null && !box.IsDestroyed) { if (p.inventory.loot.entitySource == box) p.EndLooting(); box.Kill(); }
            if (!pill) return;
            var o = new List<string>();
            o.Add(E("bcp.pmd.pill", "Overlay", Img(PmHead) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 1\",\"anchormax\":\"0.5 1\",\"offsetmin\":\"-230 -46\",\"offsetmax\":\"230 -12\"},{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0.808 0.376 0.208 0.6\",\"distance\":\"1 -1\"}"));
            o.Add(E("bcp.pmd.pill.t", "bcp.pmd.pill", Tx("TESTING PIANO MAN'S KIT", 12, PmAcc, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(12, 0, 220, 34)));
            Button(o, "bcp.pmd.pill.k", "bcp.pmd.pill", 222, 5, 370, 29, "bcp.c pianoman d resume", PmAcc, "KEEP DRESSING", 10, "0.08 0.05 0.03 1");
            Button(o, "bcp.pmd.pill.d", "bcp.pmd.pill", 376, 5, 454, 29, "bcp.c pianoman d done", PmBtn, "DONE", 10, PmText);
            SetSend(p, o, "bcp.pmd.pill");
        }
        void OnPlayerLootEnd(PlayerLoot loot)
        {
            var p = loot?.GetComponent<BasePlayer>(); PmDress s;
            if (p == null || !pmDress.TryGetValue(p.userID, out s) || s.Box == null || loot.entitySource != s.Box) return;
            NextTick(() => { if (p != null && p.IsConnected) PmdPause(p, true); });
        }

        void PmdFill(PmDress s, int slot)
        {
            if (s.Box == null || s.Box.IsDestroyed) return;
            var old = s.Box.inventory.GetSlot(slot); if (old != null) { old.RemoveFromContainer(); old.Remove(); }
            var t = s.Tray[slot]; if (t == null) return;
            var f = t.Split('|'); int amt; ulong skin; int.TryParse(f[1], out amt); ulong.TryParse(f[2], out skin);
            var it = ItemManager.CreateByName(f[0], Math.Max(1, amt), skin); if (it == null) return;
            s.Filling = true; try { if (!it.MoveToContainer(s.Box.inventory, slot, false)) it.Remove(); } finally { s.Filling = false; }
        }
        void PmdFillAll(PmDress s)
        {
            if (s.Box == null || s.Box.IsDestroyed) return;
            for (int i = 0; i < s.Tray.Length; i++)
            {
                var cur = s.Box.inventory.GetSlot(i);
                if (cur == null ? s.Tray[i] != null : s.Tray[i] == null || cur.info.shortname != s.Tray[i].Split('|')[0]) PmdFill(s, i);
            }
        }
        // the picked item's tray stack follows the amount and skin boxes
        void PmdRetray(PmDress s)
        {
            var def = ItemManager.FindItemDefinition(s.Pick); if (def == null) return;
            var i = Array.FindIndex(s.Tray, t => t != null && t.Split('|')[0] == def.shortname); if (i < 0) return;
            s.Tray[i] = def.shortname + "|" + s.Amount + "|" + s.Skin; PmdFill(s, i);
        }

        List<ItemDefinition> PmdItems(PmDress s)
        {
            IEnumerable<ItemDefinition> l = ItemManager.itemList.Where(d => d != null && !d.hidden);
            if (s.Cat == "HIS KIT") { var names = new HashSet<string>(PmKit().Select(f => f[1])); l = l.Where(d => names.Contains(d.shortname)); }
            else if (s.Cat != "ALL")
            {
                var cat = s.Cat == "CONSTRUCT" ? "Construction" : s.Cat == "AMMO" ? "Ammunition" : s.Cat;
                l = l.Where(d => d.category.ToString().Equals(cat, StringComparison.OrdinalIgnoreCase));
            }
            if (s.Find != "") { var q = s.Find.ToLowerInvariant(); l = l.Where(d => d.shortname.Contains(q) || (d.displayName?.english ?? "").ToLowerInvariant().Contains(q)); }
            Func<ItemDefinition, string> nm = d => d.displayName?.english ?? d.shortname;
            return (s.Sort == "stack" ? l.OrderByDescending(d => d.stackable).ThenBy(nm) : s.Sort == "cat" ? l.OrderBy(d => d.category.ToString()).ThenBy(nm) : s.Sort == "za" ? l.OrderByDescending(nm) : l.OrderBy(nm)).ToList();
        }

        // the menu sits above the inventory grid, the tray is Rust's own loot panel on the right
        void PmdDraw(BasePlayer p, PmDress s)
        {
            var o = new List<string>();
            o.Add(E("bcp.pmd", "Overlay", Img(PmBg) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.5 1\",\"anchormax\":\"0.5 1\",\"offsetmin\":\"-330 -374\",\"offsetmax\":\"330 -58\"},{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0 0 0 0.7\",\"distance\":\"2 -2\"}"));
            o.Add(E("bcp.pmd.hd", "bcp.pmd", Img(PmHead) + "," + Rt(0, 0, 660, 34)));
            o.Add(E("bcp.pmd.hd.a", "bcp.pmd.hd", Img(PmAcc) + "," + Rt(0, 0, 4, 34)));
            o.Add(E("bcp.pmd.hd.t", "bcp.pmd.hd", Tx("DRESS PIANO MAN", 16, PmAcc, "MiddleLeft", "permanentmarker.ttf") + "," + Rt(14, 0, 220, 34)));
            o.Add(E("bcp.pmd.hd.s", "bcp.pmd.hd", Tx("Click an item: it lands in the tray on the right. Drag it into any slot. The tray refills.", 9, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(190, 0, 470, 34)));
            Button(o, "bcp.pmd.test", "bcp.pmd.hd", 478, 5, 562, 29, "bcp.c pianoman d test", PmAcc, "TEST", 11, "0.08 0.05 0.03 1");
            Button(o, "bcp.pmd.back", "bcp.pmd.hd", 568, 5, 654, 29, "bcp.c pianoman d back", PmBtn, "<  BACK", 11, PmText);
            SetSend(p, o, "bcp.pmd");
            PmdCats(p, s); PmdGrid(p, s); PmdRight(p, s);
        }

        void PmdCats(BasePlayer p, PmDress s)
        {
            var o = new List<string>();
            o.Add(E("bcp.pmd.cats", "bcp.pmd", Img("0 0 0 0") + "," + Rt(8, 40, 400, 310)));
            // search + sort
            o.Add(E("bcp.pmd.cats.fb", "bcp.pmd.cats", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"1 1 1 0.08\",\"distance\":\"1 -1\"}," + Rt(0, 0, 190, 24)));
            if (s.Find == "") o.Add(E("bcp.pmd.cats.fp", "bcp.pmd.cats.fb", Tx("search items...", 10, "1 1 1 0.22", "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(8, 0, 180, 24)));
            o.Add(E("bcp.pmd.cats.fi", "bcp.pmd.cats.fb", PmInput(s.Find, "bcp.c pianoman d find", 11, "MiddleLeft", 30) + "," + Rt(8, 0, 182, 24)));
            var sorts = new[] { "az", "A-Z", "za", "Z-A", "stack", "STACK", "cat", "TYPE" };
            for (int i = 0; i < 4; i++)
            {
                var sel = s.Sort == sorts[i * 2];
                Button(o, "bcp.pmd.cats.o" + i, "bcp.pmd.cats", 196 + i * 49, 0, 243 + i * 49, 24, "bcp.c pianoman d sort " + sorts[i * 2], sel ? PmAcc : PmBtn, sorts[i * 2 + 1], 9, sel ? "0.08 0.05 0.03 1" : PmText);
            }
            for (int i = 0; i < PmCats.Length; i++)
            {
                var c = PmCats[i]; var sel = s.Cat == c; float y = 30 + i * 15f;
                Button(o, "bcp.pmd.cats.c" + i, "bcp.pmd.cats", 0, y, 78, y + 14, "bcp.c pianoman d cat " + c.Replace(" ", ""), sel ? PmAcc : i == 1 ? "0.27 0.31 0.16 1" : "0.14 0.133 0.122 1", "", 8, PmText);
                o.Add(E("bcp.pmd.cats.c" + i + ".t", "bcp.pmd.cats.c" + i, Tx(c, 8, sel ? "0.08 0.05 0.03 1" : PmText, "MiddleLeft") + "," + Rt(6, 0, 78, 14)));
            }
            SetSend(p, o, "bcp.pmd.cats");
        }

        void PmdGrid(BasePlayer p, PmDress s)
        {
            var items = PmdItems(s); const int cols = 6; const float cell = 50f;
            var rows = (items.Count + cols - 1) / cols; var ch = Math.Max(240, rows * cell + 4);
            var o = new List<string>();
            o.Add(E("bcp.pmd.grid", "bcp.pmd", Img("0 0 0 0.3") + "," + PmScroll(ch) + "," + Rt(92, 84, 408, 310)));
            for (int i = 0; i < items.Count; i++)
            {
                var d = items[i]; float x = 2 + (i % cols) * cell, y = 2 + (i / cols) * cell; var n = "bcp.pmd.g" + d.itemid;
                o.Add("{\"name\":\"" + n + "\",\"parent\":\"bcp.pmd.grid\",\"components\":[" + Bt("bcp.c pianoman d pick " + d.itemid, "0.149 0.141 0.129 0.95") + "," + Rt(x, y, x + cell - 4, y + cell - 4) + "]}");
                o.Add("{\"name\":\"" + n + ".i\",\"parent\":\"" + n + "\",\"components\":[" + PmIcon(d.itemid, 0) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.1 0.1\",\"anchormax\":\"0.9 0.9\"}]}");
            }
            if (items.Count == 0) o.Add(E("bcp.pmd.grid.none", "bcp.pmd.grid", Tx(s.Cat == "HIS KIT" ? "No kit saved yet." : "Nothing matches.", 11, PmDim, "MiddleCenter") + "," + Rt(0, 10, 300, 40)));
            o.Add(E("bcp.pmd.count", "bcp.pmd", Tx(items.Count + " items", 9, PmDim, "MiddleRight", "robotocondensed-regular.ttf") + "," + Rt(300, 68, 408, 82)));
            o.Add(E("bcp.pmd.cath", "bcp.pmd", Tx(s.Cat + (s.Find != "" ? "  -  \"" + s.Find + "\"" : ""), 10, PmText, "MiddleLeft") + "," + Rt(92, 68, 300, 82)));
            CuiHelper.DestroyUi(p, "bcp.pmd.count"); CuiHelper.DestroyUi(p, "bcp.pmd.cath");
            SetSend(p, o, "bcp.pmd.grid");
            PmdSel(p, s);
        }
        void PmdSel(BasePlayer p, PmDress s)
        {
            CuiHelper.DestroyUi(p, "bcp.pmd.sel"); if (s.Pick == 0) return;
            CuiHelper.AddUi(p, "[" + E("bcp.pmd.sel", "bcp.pmd.g" + s.Pick, "{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0.808 0.376 0.208 1\",\"distance\":\"2 -2\"},{\"type\":\"UnityEngine.UI.Image\",\"color\":\"0.808 0.376 0.208 0.18\"}," + Full()) + "]");
        }

        void PmdRight(BasePlayer p, PmDress s)
        {
            var o = new List<string>(); var def = ItemManager.FindItemDefinition(s.Pick);
            o.Add(E("bcp.pmd.r", "bcp.pmd", Img(PmCard) + "," + Rt(416, 40, 652, 310)));
            // picked item
            o.Add(E("bcp.pmd.r.ib", "bcp.pmd.r", Img("0 0 0 0.4") + "," + Rt(10, 10, 66, 66)));
            if (def != null)
            {
                o.Add(E("bcp.pmd.r.ic", "bcp.pmd.r.ib", PmIcon(def.itemid, s.Skin) + ",{\"type\":\"RectTransform\",\"anchormin\":\"0.08 0.08\",\"anchormax\":\"0.92 0.92\"}"));
                o.Add(E("bcp.pmd.r.n", "bcp.pmd.r", Tx(def.displayName?.english ?? def.shortname, 13, PmText) + "," + Rt(74, 10, 230, 30)));
                o.Add(E("bcp.pmd.r.d", "bcp.pmd.r", Tx(def.shortname + "\n" + def.category + "  -  stacks to " + def.stackable, 9, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(74, 30, 230, 66)));
            }
            else o.Add(E("bcp.pmd.r.n", "bcp.pmd.r", Tx("Click an item on the left", 11, PmDim, "MiddleLeft", "robotocondensed-regular.ttf") + "," + Rt(74, 10, 230, 66)));
            // amount: typed or a quick chip
            o.Add(E("bcp.pmd.r.al", "bcp.pmd.r", Tx("AMOUNT PER DRAG", 9, PmDim, "MiddleLeft") + "," + Rt(10, 74, 230, 86)));
            o.Add(E("bcp.pmd.r.ab", "bcp.pmd.r", Img(PmBox) + ",{\"type\":\"UnityEngine.UI.Outline\",\"color\":\"0.808 0.376 0.208 0.6\",\"distance\":\"1 -1\"}," + Rt(10, 88, 76, 112)));
            o.Add(E("bcp.pmd.r.ai", "bcp.pmd.r.ab", PmInput(s.Amount.ToString(), "bcp.c pianoman d amt", 13, "MiddleCenter", 7) + "," + Full()));
            var chips = new[] { "1", "10", "100", "max" };
            for (int i = 0; i < chips.Length; i++)
                Button(o, "bcp.pmd.r.q" + i, "bcp.pmd.r", 82 + i * 37, 88, 117 + i * 37, 112, "bcp.c pianoman d amtset " + chips[i], chips[i] == s.Amount.ToString() ? PmAcc : PmBtn, chips[i].ToUpperInvariant(), 9, PmText);
            o.Add(E("bcp.pmd.r.sl", "bcp.pmd.r", Tx("SKIN ID (0 = normal)", 9, PmDim, "MiddleLeft") + "," + Rt(10, 118, 230, 130)));
            o.Add(E("bcp.pmd.r.sb", "bcp.pmd.r", Img(PmBox) + "," + Rt(10, 132, 226, 154)));
            o.Add(E("bcp.pmd.r.si", "bcp.pmd.r.sb", PmInput(s.Skin.ToString(), "bcp.c pianoman d skin", 11, "MiddleLeft", 20) + "," + Rt(6, 0, 210, 22)));
            Button(o, "bcp.pmd.r.tc", "bcp.pmd.r", 10, 160, 226, 180, "bcp.c pianoman d tray", PmBtn, "EMPTY THE TRAY", 9, PmDim);
            // his kit
            o.Add(E("bcp.pmd.r.kl", "bcp.pmd.r", Img("1 1 1 0.06") + "," + Rt(10, 188, 226, 189)));
            o.Add(E("bcp.pmd.r.kt", "bcp.pmd.r", Tx(cfg.PianoKit.Count > 0 ? "His kit: " + cfg.PianoKit.Count + " items saved" : "His kit: not saved yet", 10, PmText, "MiddleLeft") + "," + Rt(10, 192, 226, 208)));
            Button(o, "bcp.pmd.r.save", "bcp.pmd.r", 10, 212, 226, 240, "bcp.c pianoman d save", "0.27 0.31 0.16 1", "SAVE ME AS HIS KIT", 11, "0.88 0.95 0.75 1");
            o.Add(E("bcp.pmd.r.kh", "bcp.pmd.r", Tx("Everything you wear and carry becomes his look and his loot.", 9, PmDim, "UpperLeft", "robotocondensed-regular.ttf") + "," + Rt(10, 244, 226, 266)));
            SetSend(p, o, "bcp.pmd.r");
        }
