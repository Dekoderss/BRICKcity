        // /pianotest [song]: a piano appears where the admin looks, a pianist walks up, sits down and plays the song's notes
        // on the real Rust piano while a boombox behind it streams the vocals; then the pianist walks off and both vanish.
        // Songs: tools/prison-plugin/songs/to_notes.py turns a piano recording into a note line (start:length:midi:velocity;...).
        class PianoSong { public string Vocals = "", Notes = ""; public float Lead = 3f; }   // Lead = seconds of silence at the start of the vocals mp3
        partial class Cfg
        {
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public Dictionary<string, PianoSong> PianoSongs = new Dictionary<string, PianoSong>
            {
                ["rollcall1"] = new PianoSong { Vocals = "https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/audio/rollcall1-vocals-pad3.mp3", Lead = 3f, Notes = "2.29:0.16:48:0.70;2.31:1.03:41:0.93;2.36:0.89:29:0.81;2.58:0.30:69:0.71;2.81:0.38:48:0.72;3.34:0.13:40:0.99;3.36:0.21:47:0.72;3.47:0.66:40:0.95;3.55:0.39:28:0.75;3.89:0.22:36:0.78;4.12:0.19:36:0.97;4.14:0.79:40:0.94;4.31:2.20:36:0.98;4.32:0.56:28:0.71;4.93:0.19:29:0.72;4.93:0.34:41:0.75;5.11:1.08:28:0.79;5.26:1.14:40:0.93;6.41:0.23:41:0.79;6.64:1.01:29:0.84;6.64:1.18:41:0.89;7.06:0.19:36:0.72;7.82:0.37:35:0.74;7.83:0.69:40:0.93;7.89:0.36:29:0.73;8.29:0.10:36:0.71;8.40:0.09:36:0.76;8.49:0.21:36:0.98;8.52:2.50:40:0.87;8.70:1.99:28:0.74;8.70:2.24:36:0.96;11.11:1.13:41:0.93;11.12:0.13:48:0.75;11.14:0.92:29:0.81;11.20:0.49:36:0.72;12.23:0.64:28:0.76;12.23:0.88:40:0.91;12.85:0.20:36:0.73;13.05:0.09:36:0.92;13.12:1.55:40:0.84;13.14:0.12:36:1.00;13.25:2.16:36:0.96;13.50:0.10:60:0.70;13.74:0.78:28:0.75;14.42:0.12:70:0.71;14.66:0.09:41:0.79;14.77:0.67:41:0.80;15.44:0.91:36:0.79;15.44:1.02:41:0.92;15.57:0.88:29:0.82;16.46:0.19:41:0.79;16.65:0.77:40:0.94;16.81:0.45:28:0.76;16.87:0.35:48:0.71;17.37:0.13:34:0.80;17.41:0.63:41:0.75;17.49:0.94:34:0.91;17.63:0.22:28:0.72;18.04:0.39:28:0.80;18.04:0.39:40:0.94" },
            };
        }
        readonly List<BaseEntity> pianoShow = new List<BaseEntity>();
        void PianoStart()
        {
            Route("pianotest", CmdPianoTest, true);
            PianoSong r; if (cfg.PianoSongs.TryGetValue("rollcall1", out r) && r.Vocals.EndsWith("/rollcall1-vocals.mp3")) { r.Vocals = r.Vocals.Replace("/rollcall1-vocals.mp3", "/rollcall1-vocals-pad3.mp3"); r.Lead = 3f; SaveConfig(); }   // first build's link had no silence
        }
        void PianoStop() { foreach (var e in pianoShow) if (e != null && !e.IsDestroyed) e.Kill(); pianoShow.Clear(); }

        void CmdPianoTest(BasePlayer p, string[] a)
        {
            PianoSong song; var name = Arg(a, 0, cfg.PianoSongs.Keys.FirstOrDefault() ?? "");
            if (!cfg.PianoSongs.TryGetValue(name, out song)) { Msg(p, "PianoMan songs: " + string.Join(", ", cfg.PianoSongs.Keys.ToArray()) + ". Add them in /bca settings, PIANOMAN."); return; }
            if (pianoShow.Count > 0) { Msg(p, "A piano show is already running."); return; }
            var fwd = p.eyes.HeadRay().direction; fwd.y = 0; fwd.Normalize();
            Vector3 at; if (!LookPoint(p, 30f, out at)) at = p.transform.position + fwd * 3f;
            PianoShow(p, at, YawOf(-fwd.x, -fwd.z), song);
        }

        static string DeployPrefab(ItemDefinition def) { var d = def != null ? def.GetComponent<ItemModDeployable>() : null; return d != null ? d.entityPrefab.resourcePath : null; }

        void PianoShow(BasePlayer admin, Vector3 at, float yaw, PianoSong song)
        {
            var path = DeployPrefab(ItemManager.itemList.FirstOrDefault(i => i.shortname.Contains("piano") && DeployPrefab(i) != null));
            var piano = path != null ? GameManager.server.CreateEntity(path, at, Quaternion.Euler(0f, yaw, 0f)) as StaticInstrument : null;
            if (piano == null) { Msg(admin, "Rust has no deployable piano item on this server."); return; }
            piano.enableSaving = false; piano.Spawn(); pianoShow.Add(piano);

            DeployableBoomBox box = null;
            var url = (song.Vocals ?? "").Trim(); var notes = (song.Notes ?? "").Trim();
            if (url != "")
            {
                var bpath = DeployPrefab(ItemManager.FindItemDefinition("boombox"));
                // sunk into the ground under the piano: out of sight, the sound still plays from there
                box = bpath != null ? GameManager.server.CreateEntity(bpath, at + Vector3.down * 0.9f, piano.transform.rotation) as DeployableBoomBox : null;
                if (box != null)
                {
                    box.enableSaving = false; box.IsStatic = true; box.Spawn(); pianoShow.Add(box);
                    var list = BoomBox.ServerUrlList ?? "";
                    if (!list.Contains(url)) ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "boombox.serverurllist", (list == "" ? "" : list + ",") + "PianoVocals" + pianoShow.Count + "," + url);
                    box.BoxController.CurrentRadioIp = url; box.SendNetworkUpdate();   // clients get the link while the pianist walks
                }
            }

            var side = Quaternion.Euler(0f, yaw, 0f) * new Vector3(6f, 0f, 2f);
            var start = at + side; RaycastHit g;
            if (Physics.Raycast(start + Vector3.up * 5f, Vector3.down, out g, 15f, GroundMask, QueryTriggerInteraction.Ignore)) start = g.point;
            var body = GameManager.server.CreateEntity("assets/prefabs/player/player.prefab", start, Quaternion.identity) as BasePlayer;
            if (body == null) { PianoStop(); return; }
            body.userID = FakeId("pianist"); body.UserIDString = body.userID.ToString(); body.displayName = "Pianist"; body.enableSaving = false;
            body.Spawn(); if (body.IsSleeping()) body.EndSleeping(); BasePlayer.bots.Remove(body); body.InitializeHealth(100f, 100f);
            pianoShow.Add(body);

            var length = notes == "" ? 60f : notes.Split(';').Where(n => n.Split(':').Length >= 4).Select(n => { var f = n.Split(':'); return Fl(f[0]) + Fl(f[1]); }).DefaultIfEmpty(0f).Max() + 1.5f;   // shortcut: a vocals-only song plays 60 s
            PianoWalk(body, at, 1.3f, () =>
            {
                if (piano == null || piano.IsDestroyed) { PianoStop(); return; }
                piano.MountPlayer(body);
                var lead = 0f;
                if (box != null)
                {
                    box.BoxController.ServerTogglePlay(true);
                    lead = Mathf.Max(0f, song.Lead);   // the mp3 starts with this much silence, so a late stream start only loses silence
                }
                if (notes != "") timer.Once(lead, () => PianoPlay(piano, notes));
                timer.Once(lead + length, () =>
                {
                    if (box != null && !box.IsDestroyed) box.BoxController.ServerTogglePlay(false);
                    if (piano != null && !piano.IsDestroyed && body != null && !body.IsDestroyed) piano.DismountPlayer(body);
                    if (body == null || body.IsDestroyed) { PianoStop(); return; }
                    PianoWalk(body, start, 0.5f, PianoStop);
                });
            });
        }
        static float Fl(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

        // walks a body on the ground at 1.6 m/s until it is near the spot
        void PianoWalk(BasePlayer b, Vector3 to, float stopAt, Action done)
        {
            Timer t = null; var tries = 0;
            t = timer.Every(0.1f, () =>
            {
                if (b == null || b.IsDestroyed || ++tries > 600) { t.Destroy(); PianoStop(); return; }
                var cur = b.transform.position; var flat = new Vector3(to.x - cur.x, 0f, to.z - cur.z); var dist = flat.magnitude;
                if (dist <= stopAt) { t.Destroy(); done(); return; }
                var next = cur + flat / dist * Mathf.Min(0.16f, dist); RaycastHit g;
                if (Physics.Raycast(next + Vector3.up * 0.6f, Vector3.down, out g, 2.6f, GroundMask, QueryTriggerInteraction.Ignore)) next.y = g.point.y;
                SetYaw(b, YawOf(flat.x, flat.z)); b.ServerPosition = next; b.SendNetworkUpdate_Position();
            });
        }

        // each note becomes the piano key with the same MIDI number (moved by octaves into the piano's range), sent like a player's key press
        void PianoPlay(StaticInstrument piano, string notes)
        {
            var keys = piano?.KeyController?.Bindings?.BaseBindings; if (keys == null || keys.Length == 0) return;
            int lo = keys.Min(k => k.MidiNoteNumber), hi = keys.Max(k => k.MidiNoteNumber);
            foreach (var n in notes.Split(';'))
            {
                var f = n.Split(':'); if (f.Length < 4) continue;
                float at = Fl(f[0]), len = Mathf.Max(0.1f, Fl(f[1])), vel = Fl(f[3]); int midi = int.Parse(f[2]);
                while (midi < lo) midi += 12; while (midi > hi) midi -= 12;
                var i = Array.FindIndex(keys, k => k.MatchMidiCode(midi)); if (i < 0) continue;
                var key = keys[i]; int note = (int)key.Note, type = (int)key.Type, oct = key.NoteOctave;
                timer.Once(at, () => { if (piano != null && !piano.IsDestroyed) piano.ClientRPC(RpcTarget.NetworkGroup("Client_PlayNote"), note, type, oct, vel); });
                timer.Once(at + len, () => { if (piano != null && !piano.IsDestroyed) piano.ClientRPC(RpcTarget.NetworkGroup("Client_StopNote"), note, type, oct); });
            }
        }

        // /bca settings, PIANOMAN: add, remove and edit songs (vocals link, piano notes from songs/to_notes.py)
        void PianoSettings(List<SetItem> list)
        {
            list.Add(new SetItem { Key = "cfg.piano.add", Cat = "PIANOMAN", Label = "Add song", Hint = "Type a name (no spaces) and press Enter. Then set its vocals link and notes.", Kind = "text", Str = () => "", Def = "",
                Put = s => { var n = s.Trim().Replace(" ", "_"); if (n != "" && !cfg.PianoSongs.ContainsKey(n)) cfg.PianoSongs[n] = new PianoSong(); } });
            list.Add(new SetItem { Key = "cfg.piano.remove", Cat = "PIANOMAN", Label = "Remove song", Hint = "Type a song's name and press Enter.", Kind = "text", Str = () => "", Def = "",
                Put = s => cfg.PianoSongs.Remove(s.Trim()) });
            foreach (var kv in cfg.PianoSongs.OrderBy(x => x.Key))
            {
                var song = kv.Value; var name = kv.Key;
                list.Add(new SetItem { Key = "cfg.piano." + name + ".vocals", Cat = "PIANOMAN", Label = name + ": vocals link", Hint = "Direct link to an mp3 the boombox plays. Empty = piano only.  Test: /pianotest " + name, Kind = "text", Def = "",
                    Str = () => song.Vocals, Put = s => song.Vocals = s.Trim() });
                list.Add(new SetItem { Key = "cfg.piano." + name + ".lead", Cat = "PIANOMAN", Label = name + ": silence before vocals", Hint = "Seconds of silence at the start of the mp3. The piano starts after this.", Kind = "float", Unit = "s", Def = "3", Max = 30,
                    Num = () => song.Lead, Put = s => song.Lead = float.Parse(s, CultureInfo.InvariantCulture) });
                list.Add(new SetItem { Key = "cfg.piano." + name + ".notes", Cat = "PIANOMAN", Label = name + ": piano notes", Hint = "Paste a note line (start:length:midi:velocity;...) and press Enter. Empty = vocals only.", Kind = "text", Def = "",
                    Str = () => song.Notes == "" ? "" : song.Notes.Split(';').Length + " notes", Put = s => { s = s.Trim(); if (s == "" || s.Contains(":")) song.Notes = s; } });
            }
        }
