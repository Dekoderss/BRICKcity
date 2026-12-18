        // Piano Man: a piano appears, a pianist walks up, sits down and plays the song's notes
        // on the real Rust piano while a boombox behind it streams the vocals; then the pianist walks off and both vanish.
        // Songs: tools/prison-plugin/songs/to_notes.py turns a piano recording into a note line (start:length:midi:velocity;...).
        // a pianist profile: who he is, what he wears and carries, which songs he plays, where and when (window: /pianoman)
        class PianoProfile
        {
            public string Name = "Piano Man", Shown = "Pianist", Instrument = "piano";   // item shortname of the instrument he plays
            public bool On = true, AtRollCall = true, God = true, DropLoot = true;
            public int EveryMin;   // extra shows between roll calls; 0 = only at roll call
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Zones = new List<string>(), Songs = new List<string>(), Kit = new List<string>();
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> Outfit = new List<string> { "shirt.collared", "pants", "shoes.boots" };
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public Dictionary<string, string> Spots = new Dictionary<string, string>();   // zone id -> "x y z yaw"
            [JsonIgnore] public long Next;
        }
        class PianoSong { public string Vocals = "", Notes = "", Instrument = "piano"; public float Lead = 3f; public bool On = true; }   // Instrument: what the notes were written for   // Lead = seconds of silence at the start of the vocals mp3
        partial class Cfg
        {
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public Dictionary<string, PianoSong> PianoSongs = new Dictionary<string, PianoSong>
            {
                ["rollcall1"] = new PianoSong { Vocals = "https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/audio/rollcall1-vocals-pad3.mp3", Lead = 3f, Notes = "2.29:0.16:48:0.70;2.31:1.03:41:0.93;2.36:0.89:29:0.81;2.58:0.30:69:0.71;2.81:0.38:48:0.72;3.34:0.13:40:0.99;3.36:0.21:47:0.72;3.47:0.66:40:0.95;3.55:0.39:28:0.75;3.89:0.22:36:0.78;4.12:0.19:36:0.97;4.14:0.79:40:0.94;4.31:2.20:36:0.98;4.32:0.56:28:0.71;4.93:0.19:29:0.72;4.93:0.34:41:0.75;5.11:1.08:28:0.79;5.26:1.14:40:0.93;6.41:0.23:41:0.79;6.64:1.01:29:0.84;6.64:1.18:41:0.89;7.06:0.19:36:0.72;7.82:0.37:35:0.74;7.83:0.69:40:0.93;7.89:0.36:29:0.73;8.29:0.10:36:0.71;8.40:0.09:36:0.76;8.49:0.21:36:0.98;8.52:2.50:40:0.87;8.70:1.99:28:0.74;8.70:2.24:36:0.96;11.11:1.13:41:0.93;11.12:0.13:48:0.75;11.14:0.92:29:0.81;11.20:0.49:36:0.72;12.23:0.64:28:0.76;12.23:0.88:40:0.91;12.85:0.20:36:0.73;13.05:0.09:36:0.92;13.12:1.55:40:0.84;13.14:0.12:36:1.00;13.25:2.16:36:0.96;13.50:0.10:60:0.70;13.74:0.78:28:0.75;14.42:0.12:70:0.71;14.66:0.09:41:0.79;14.77:0.67:41:0.80;15.44:0.91:36:0.79;15.44:1.02:41:0.92;15.57:0.88:29:0.82;16.46:0.19:41:0.79;16.65:0.77:40:0.94;16.81:0.45:28:0.76;16.87:0.35:48:0.71;17.37:0.13:34:0.80;17.41:0.63:41:0.75;17.49:0.94:34:0.91;17.63:0.22:28:0.72;18.04:0.39:28:0.80;18.04:0.39:40:0.94" },
                ["song3"] = new PianoSong { Lead = 0f, Notes = PianoSong3 },
                ["song4"] = new PianoSong { Vocals = "https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/audio/song4-vocals-v2.mp3", Lead = 3f, Notes = PianoSong4 },
            };
            public bool PianoAtRollCall = true;
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<PianoProfile> PianoProfiles = new List<PianoProfile>();
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> PianoSeeded = new List<string>();   // songs Claude added once; deleting one keeps it deleted
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> PianoOutfit = new List<string> { "shirt.collared", "pants", "shoes.boots" };
            // before profiles (kept only to move into the first profile): slot:shortname:amount:skin
            public string PianoName = "Pianist"; public bool PianoGod = true, PianoDropLoot = true;
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)] public List<string> PianoKit = new List<string>();
        }
        // song3: piano only, from the person's MIDI (songs/midi_to_notes.py), 604 notes, 57 s
        const string PianoSong3 = "0.00:0.21:24:1.00;0.00:0.21:44:1.00;0.00:0.21:48:1.00;0.00:0.30:67:1.00;0.12:0.10:55:0.78;0.23:0.10:64:0.79;0.35:0.10:36:0.76;0.46:0.21:24:1.00;0.46:0.21:43:1.00;0.46:0.21:60:1.00;0.46:0.21:63:1.00;0.46:0.21:67:1.00;0.46:0.30:72:1.00;0.46:0.21:84:1.00;0.46:0.30:91:1.00;0.67:0.10:67:0.80;0.88:0.21:24:1.00;0.88:0.21:60:1.00;0.99:0.10:60:0.76;1.09:0.10:63:0.78;1.30:0.21:24:1.00;1.30:0.21:60:1.00;1.30:0.21:72:1.00;1.40:0.10:36:0.77;1.72:0.42:24:1.00;1.72:0.42:56:1.00;1.72:0.42:86:1.00;1.82:0.10:44:0.77;1.93:0.10:84:0.78;2.03:0.10:44:0.77;2.14:0.30:51:1.00;2.14:0.21:63:1.00;2.14:0.40:82:1.00;2.25:0.10:60:0.76;2.36:0.10:44:0.80;2.58:0.21:32:1.00;2.68:0.10:78:0.77;2.79:0.10:63:0.78;3.00:0.21:30:1.00;3.00:0.21:32:1.00;3.00:0.21:56:1.00;3.10:0.10:79:0.77;3.20:0.10:56:0.78;3.41:0.21:29:1.00;3.41:0.21:30:1.00;3.52:0.10:60:0.78;3.63:0.21:29:1.00;3.63:0.21:48:1.00;3.63:0.21:91:1.00;3.74:0.10:89:0.77;3.85:0.21:29:1.00;3.85:0.21:56:1.00;3.96:0.10:87:0.77;4.08:0.10:41:0.81;4.19:0.10:60:0.77;4.30:0.21:57:1.00;4.41:0.10:60:0.77;4.52:0.10:86:0.79;4.63:0.10:41:0.77;4.74:0.21:48:1.00;4.74:0.21:56:1.00;4.84:0.10:60:0.78;4.95:0.10:41:0.79;5.05:0.10:56:0.77;5.15:0.21:25:1.00;5.15:0.21:45:1.00;5.26:0.10:55:0.77;5.37:0.21:25:1.00;5.37:0.21:44:1.00;5.37:0.21:96:1.00;5.59:0.21:25:1.00;5.59:0.21:44:1.00;5.59:0.30:59:1.00;5.59:0.21:62:1.00;5.70:0.10:56:0.76;5.80:0.21:25:1.00;5.80:0.21:92:1.00;6.01:0.21:25:1.00;6.01:0.21:44:1.00;6.01:0.21:59:1.00;6.12:0.10:71:0.76;6.24:0.21:25:1.00;6.24:0.21:44:1.00;6.35:0.10:37:0.77;6.46:0.21:53:1.00;6.46:0.21:59:1.00;6.46:0.21:62:1.00;6.56:0.10:71:0.77;6.66:0.21:24:1.00;6.66:0.21:62:1.00;6.87:0.10:56:0.80;6.97:0.10:55:0.78;7.07:0.10:64:0.77;7.17:0.10:63:0.77;7.27:0.21:24:1.00;7.27:0.21:60:1.00;7.27:0.10:63:1.00;7.27:0.21:72:1.00;7.38:0.10:36:0.78;7.50:0.10:91:0.79;7.73:0.21:24:1.00;7.73:0.21:43:1.00;7.73:0.21:60:1.00;7.73:0.21:63:1.00;7.73:0.40:72:1.00;7.84:0.10:67:0.77;7.94:0.10:63:0.77;8.05:0.10:72:0.77;8.15:0.21:24:1.00;8.15:0.21:60:1.00;8.15:0.21:63:1.00;8.25:0.10:60:0.77;8.57:0.42:24:1.00;8.57:0.42:33:1.00;8.57:0.42:52:1.00;8.57:0.42:86:1.00;8.68:0.10:63:0.77;8.79:0.10:84:0.80;8.90:0.10:51:0.78;9.01:0.21:32:1.00;9.01:0.21:82:1.00;9.11:0.10:82:0.76;9.43:0.21:32:1.00;9.53:0.10:63:0.77;9.64:0.10:79:0.78;9.74:0.10:80:0.77;9.84:0.21:29:1.00;9.84:0.30:32:1.00;9.84:0.30:44:1.00;9.96:0.10:79:0.77;10.18:0.10:56:0.77;10.29:0.21:29:1.00;10.29:0.21:30:1.00;10.29:0.21:45:1.00;10.29:0.21:48:1.00;10.40:0.10:60:0.78;10.51:0.10:91:0.77;10.62:0.10:41:0.78;10.73:0.10:89:0.81;10.95:0.10:87:0.80;11.06:0.10:60:0.77;11.17:0.21:29:1.00;11.27:0.10:60:0.77;11.48:0.10:60:0.77;11.59:0.21:29:1.00;11.59:0.21:60:1.00;11.70:0.10:86:0.77;11.81:0.10:41:0.77;12.03:0.21:25:1.00;12.03:0.21:45:1.00;12.14:0.10:56:0.77;12.25:0.10:56:0.79;12.36:0.10:67:0.77;12.47:0.10:62:0.80;12.57:0.10:56:0.77;12.68:0.10:92:0.79;12.78:0.10:56:0.77;12.89:0.21:60:1.00;12.89:0.21:67:1.00;13.10:0.10:69:0.80;13.20:0.10:67:0.77;13.30:0.10:71:0.80;13.41:0.10:71:0.77;13.51:0.10:56:0.79;13.62:0.10:56:0.76;13.72:0.10:67:0.79;13.83:0.10:64:0.77;13.93:0.10:64:0.77;14.04:0.10:67:0.81;14.14:0.10:72:0.79;14.24:0.10:91:0.77;14.35:0.10:63:0.79;14.45:0.10:36:0.77;14.67:0.10:72:0.77;14.78:0.10:60:0.77;14.89:0.10:72:0.77;15.00:0.10:60:0.80;15.11:0.10:60:0.77;15.22:0.10:60:0.79;15.33:0.10:60:0.77;15.44:0.10:63:0.79;15.55:0.10:44:0.77;15.66:0.10:63:0.77;15.88:0.42:32:1.00;15.88:0.42:51:1.00;15.99:0.10:60:0.77;16.10:0.10:68:0.81;16.32:0.21:32:1.00;16.32:0.21:51:1.00;16.32:0.21:60:1.00;16.32:0.21:72:1.00;16.54:0.10:72:0.78;16.65:0.10:63:0.78;16.76:0.10:72:0.79;16.87:0.10:72:0.77;16.97:0.10:72:0.78;17.08:0.10:60:0.77;17.18:0.21:29:1.00;17.18:0.21:41:1.00;17.29:0.10:60:0.77;17.40:0.10:60:0.80;17.51:0.10:60:0.77;17.62:0.21:29:1.00;17.62:0.21:41:1.00;17.62:0.21:53:1.00;17.82:0.10:29:1.00;17.82:0.21:48:1.00;18.02:0.10:29:1.00;18.02:0.10:48:1.00;18.25:0.10:60:0.77;18.48:0.10:80:0.79;18.70:0.10:62:0.78;18.81:0.10:60:0.80;18.92:0.10:62:0.79;19.02:0.10:62:0.78;19.12:0.10:71:0.79;19.22:0.10:62:0.77;19.32:0.21:29:1.00;19.32:0.30:43:1.00;19.42:0.10:67:0.76;19.63:0.10:43:0.77;19.74:0.21:50:1.00;19.85:0.10:83:0.78;19.96:0.10:83:0.79;20.07:0.10:59:0.78;20.18:0.10:62:0.81;20.29:0.10:43:0.77;20.40:0.10:36:0.80;20.51:0.10:67:0.77;20.62:0.10:64:0.80;20.73:0.10:64:0.77;20.84:0.10:55:0.77;20.95:0.10:64:0.77;21.06:0.21:24:1.00;21.16:0.10:64:0.77;21.36:0.10:36:0.80;21.45:0.21:51:1.00;21.45:0.21:72:1.00;21.56:0.10:60:0.78;21.67:0.10:72:0.79;21.79:0.10:72:0.78;21.90:0.10:84:0.80;22.00:0.10:72:0.77;22.10:0.10:83:0.80;22.21:0.10:84:0.78;22.31:0.10:68:0.81;22.42:0.10:63:0.77;22.54:0.10:56:0.79;22.76:0.84:24:1.00;22.76:0.84:36:1.00;22.76:0.42:82:1.00;22.86:0.10:60:0.78;22.96:0.10:56:0.80;23.07:0.10:56:0.78;23.17:0.21:32:1.00;23.17:0.21:56:1.00;23.28:0.10:72:0.77;23.39:0.10:72:0.78;23.50:0.10:68:0.77;23.61:0.10:80:0.79;23.72:0.10:79:0.77;23.82:0.10:79:0.79;23.93:0.10:42:0.77;24.03:0.21:29:1.00;24.03:0.21:48:1.00;24.03:0.21:53:1.00;24.03:0.21:65:1.00;24.03:0.21:72:1.00;24.14:0.10:65:0.77;24.25:0.10:72:0.79;24.36:0.10:91:0.77;24.47:0.21:29:1.00;24.47:0.21:53:1.00;24.58:0.10:89:0.77;24.68:0.10:87:0.79;24.79:0.10:65:0.78;24.89:0.30:48:1.00;24.89:0.21:84:1.00;24.89:0.21:85:1.00;25.00:0.10:65:0.77;25.11:0.10:56:0.78;25.22:0.10:68:0.77;25.33:0.10:56:0.80;25.44:0.10:60:0.77;25.55:0.10:60:0.79;25.66:0.10:67:0.79;25.77:0.10:67:0.80;25.88:0.10:55:0.77;25.98:0.10:86:0.79;26.09:0.10:62:0.79;26.19:0.21:25:1.00;26.19:0.21:43:1.00;26.19:0.21:55:1.00;26.19:0.21:60:1.00;26.19:0.21:84:1.00;26.30:0.10:83:0.77;26.40:0.10:82:0.79;26.51:0.10:71:0.80;26.61:0.10:71:0.80;26.72:0.10:71:0.77;26.82:0.10:67:0.79;26.92:0.10:71:0.77;27.03:0.10:62:0.80;27.13:0.10:75:0.77;27.24:0.21:24:1.00;27.24:0.21:75:1.00;27.45:0.10:60:0.79;27.55:0.10:60:0.77;27.66:0.10:60:0.77;27.76:0.10:64:0.77;27.86:0.10:60:0.79;27.97:0.10:55:0.77;28.07:0.10:63:0.79;28.18:0.10:55:0.77;28.28:0.21:24:1.00;28.28:0.21:55:1.00;28.28:0.30:60:1.00;28.39:0.10:62:0.78;28.49:0.10:62:0.79;28.60:0.10:48:0.77;28.70:0.10:63:0.80;28.81:0.10:63:0.77;28.92:0.10:63:0.80;29.03:0.10:63:0.77;29.14:0.21:24:1.00;29.14:0.21:44:1.00;29.14:0.21:60:1.00;29.14:0.21:63:1.00;29.25:0.10:56:0.77;29.35:0.10:63:0.79;29.45:0.10:62:0.77;29.56:0.10:60:0.80;29.67:0.10:63:0.77;29.78:0.10:67:0.79;30.00:0.10:63:0.80;30.11:0.10:63:0.77;30.22:0.10:65:0.79;30.33:0.10:67:0.77;30.44:0.10:63:0.80;30.55:0.10:63:0.78;30.65:0.10:60:0.79;30.75:0.10:63:0.77;30.86:0.21:24:1.00;30.86:0.21:43:1.00;30.86:0.21:44:1.00;30.86:0.21:65:1.00;31.08:0.10:56:0.79;31.19:0.10:65:0.78;31.30:0.10:62:0.80;31.52:0.10:65:0.80;31.63:0.10:65:0.79;31.84:0.10:72:0.77;31.94:0.10:65:0.80;32.14:0.10:72:0.81;32.34:0.10:65:0.79;32.45:0.10:42:0.77;32.55:0.21:24:1.00;32.55:0.21:36:1.00;32.55:0.21:44:1.00;32.55:0.21:48:1.00;32.55:0.21:55:1.00;32.55:0.21:67:1.00;32.66:0.10:60:0.77;32.78:0.10:72:0.79;32.89:0.10:55:0.77;33.00:0.10:67:0.79;33.11:0.10:67:0.77;33.22:0.10:63:0.80;33.44:0.21:24:1.00;33.44:0.40:43:1.00;33.44:0.21:48:1.00;33.44:0.21:62:1.00;33.44:0.21:67:1.00;33.54:0.10:67:0.80;33.65:0.10:63:0.79;33.75:0.10:72:0.79;33.85:0.10:72:0.80;33.96:0.10:60:0.77;34.08:0.10:72:0.79;34.19:0.10:55:0.79;34.30:0.21:24:1.00;34.30:0.21:43:1.00;34.30:0.21:58:1.00;34.30:0.21:62:1.00;34.40:0.10:70:0.77;34.50:0.10:70:0.79;34.61:0.10:70:0.77;34.71:0.10:70:0.80;34.82:0.10:62:0.77;34.93:0.10:70:0.79;35.04:0.10:55:0.78;35.15:0.10:70:0.80;35.26:0.10:70:0.77;35.48:0.10:68:0.79;35.60:0.10:68:0.80;35.70:0.10:62:0.77;35.81:0.10:68:0.79;35.91:0.10:67:0.77;36.01:0.10:63:0.81;36.12:0.10:60:0.78;36.22:0.10:63:0.80;36.33:0.10:62:0.77;36.43:0.10:63:0.79;36.54:0.10:55:0.77;36.64:0.10:63:0.79;36.75:0.10:55:0.77;36.85:0.10:67:0.80;36.96:0.10:63:0.77;37.07:0.10:67:0.80;37.18:0.10:63:0.77;37.29:0.21:24:1.00;37.29:0.21:55:1.00;37.29:0.21:72:1.00;37.40:0.10:63:0.77;37.51:0.10:72:0.80;37.62:0.10:62:0.78;37.73:0.10:70:0.80;37.84:0.10:62:0.77;37.94:0.10:70:0.78;38.05:0.10:70:0.77;38.15:0.10:62:0.80;38.25:0.10:70:0.77;38.36:0.10:62:0.79;38.46:0.10:70:0.77;38.57:0.10:70:0.80;38.79:0.10:70:0.79;38.90:0.10:74:0.77;39.01:0.21:36:1.00;39.01:0.21:58:1.00;39.11:0.10:70:0.77;39.22:0.10:74:0.79;39.32:0.10:74:0.77;39.43:0.10:72:0.81;39.53:0.10:55:0.77;39.64:0.10:72:0.79;39.74:0.10:67:0.77;39.84:0.10:62:0.79;40.05:0.10:63:0.79;40.16:0.10:67:0.77;40.26:0.10:72:0.81;40.37:0.10:60:0.77;40.48:0.10:63:0.79;40.59:0.10:67:0.77;40.70:0.10:65:0.81;40.81:0.10:63:0.77;40.91:0.10:65:0.80;41.02:0.10:53:0.77;41.12:0.21:32:1.00;41.12:0.21:39:1.00;41.12:0.21:51:1.00;41.12:0.30:56:1.00;41.12:0.30:67:1.00;41.23:0.10:63:0.77;41.34:0.10:60:0.78;41.45:0.10:65:0.77;41.56:0.10:63:0.80;41.67:0.10:65:0.77;41.78:0.10:44:0.80;41.89:0.10:65:0.78;42.00:0.10:63:0.80;42.11:0.10:72:0.77;42.21:0.10:63:0.80;42.32:0.10:63:0.77;42.42:0.10:63:0.80;42.53:0.10:63:0.77;42.64:0.10:72:0.79;42.75:0.10:63:0.77;42.86:0.21:32:1.00;42.86:0.21:39:1.00;42.97:0.10:68:0.77;43.08:0.10:72:0.79;43.30:0.84:24:1.00;43.30:0.84:36:1.00;43.30:0.42:62:1.00;43.41:0.10:72:0.77;43.51:0.10:68:0.78;43.62:0.10:70:0.78;43.72:0.10:74:0.81;43.83:0.10:68:0.77;43.94:0.10:72:0.78;44.05:0.10:67:0.78;44.16:0.10:51:0.79;44.26:0.10:60:0.79;44.36:0.10:72:0.79;44.46:0.10:60:0.77;44.56:0.10:60:0.80;44.78:0.10:68:0.79;44.89:0.10:60:0.77;45.00:0.10:60:0.80;45.21:0.10:60:0.79;45.42:0.10:80:0.81;45.53:0.10:80:0.77;45.64:0.10:80:0.79;45.75:0.10:70:0.78;45.86:0.10:80:0.81;45.97:0.10:68:0.77;46.08:0.10:80:0.79;46.19:0.10:80:0.78;46.30:0.21:31:1.00;46.30:0.21:32:1.00;46.30:0.21:43:1.00;46.30:0.21:55:1.00;46.40:0.10:67:0.77;46.51:0.10:43:0.79;46.61:0.10:60:0.77;46.72:0.10:67:0.80;46.93:0.10:67:0.79;47.03:0.10:67:0.77;47.14:0.21:31:1.00;47.14:0.21:55:1.00;47.14:0.21:71:1.00;47.24:0.10:62:0.77;47.35:0.10:79:0.79;47.45:0.10:55:0.78;47.55:0.10:79:0.80;47.66:0.10:67:0.77;47.77:0.10:79:0.78;47.88:0.10:67:0.77;47.99:0.21:24:1.00;47.99:0.21:36:1.00;47.99:0.21:48:1.00;47.99:0.21:60:1.00;48.11:0.10:60:0.77;48.22:0.10:64:0.79;48.33:0.10:55:0.77;48.44:0.10:62:0.79;48.54:0.10:67:0.77;48.64:0.10:63:0.79;48.75:0.10:60:0.77;48.85:0.10:79:0.79;48.96:0.10:36:0.77;49.06:0.10:67:0.80;49.27:0.10:67:0.79;49.38:0.10:67:0.77;49.48:0.10:75:0.79;49.59:0.10:84:0.77;49.69:0.10:60:0.79;49.80:0.10:84:0.78;49.91:0.10:67:0.79;50.02:0.10:55:0.77;50.13:0.10:63:0.79;50.24:0.10:75:0.77;50.35:0.10:75:0.79;50.46:0.10:67:0.77;50.57:0.10:75:0.79;50.68:0.10:48:0.77;50.79:0.10:67:0.79;50.90:0.10:84:0.78;51.01:0.10:75:0.79;51.12:0.10:84:0.78;51.22:0.10:65:0.79;51.33:0.10:60:0.79;51.43:0.10:55:0.80;51.54:0.10:86:0.78;51.64:0.10:86:0.78;51.75:0.10:60:0.77;51.85:0.10:55:0.79;51.95:0.10:65:0.77;52.06:0.10:82:0.79;52.16:0.10:48:0.77;52.27:0.10:60:0.79;52.38:0.10:77:0.77;52.49:0.10:86:0.78;52.60:0.10:77:0.78;52.71:0.10:82:0.77;52.81:0.10:86:0.77;52.92:0.10:82:0.79;53.02:0.10:67:0.78;53.13:0.10:60:0.80;53.24:0.10:67:0.77;53.35:0.10:60:0.78;53.46:0.10:84:0.78;53.57:0.10:79:0.79;53.67:0.10:72:0.77;53.78:0.10:67:0.79;53.88:0.10:79:0.78;53.99:0.10:79:0.80;54.20:0.10:67:0.80;54.30:0.10:79:0.77;54.40:0.10:72:0.79;54.52:0.10:91:0.77;54.63:0.10:91:0.80;54.74:0.10:79:0.79;54.85:0.10:82:0.81;54.95:0.10:70:0.77;55.05:0.10:55:0.79;55.16:0.10:82:0.78;55.26:0.10:70:0.79;55.37:0.10:89:0.77;55.48:0.10:82:0.79;55.59:0.10:62:0.78;55.70:0.10:89:0.79;55.81:0.10:60:0.77;55.91:0.10:82:0.79;56.02:0.10:70:0.77;56.12:0.10:67:0.80;56.23:0.10:67:0.77;56.33:0.10:77:0.79;56.44:0.10:89:0.77;56.54:0.16:24:1.00;56.54:0.16:36:1.00;56.54:0.16:44:1.00;56.54:0.16:48:1.00;56.64:0.10:67:0.77";
        // song4: piano from the person's MIDI (times kept as-is so they match the vocals), last 3 s cut on request: 257 notes, 19.5 s; vocals padded 3 s at the start
        const string PianoSong4 = "0.14:0.27:31:1.00;0.14:0.27:35:1.00;0.14:0.27:40:1.00;0.14:0.27:43:1.00;0.14:0.27:54:1.00;0.14:0.27:59:1.00;0.14:0.22:66:1.00;0.25:0.12:66:0.77;0.35:0.10:66:0.77;0.45:0.10:66:0.78;0.56:0.12:48:0.76;0.67:0.12:67:0.77;0.78:0.12:64:0.76;1.00:0.27:36:1.00;1.00:0.27:55:1.00;1.00:0.27:64:1.00;1.13:0.12:66:0.76;1.26:0.12:71:0.78;1.38:0.12:59:0.76;1.51:0.12:66:0.80;1.64:0.12:66:0.78;1.78:0.12:66:0.79;1.91:0.12:66:0.76;2.04:0.27:35:1.00;2.04:0.27:42:1.00;2.04:0.27:54:1.00;2.04:0.27:59:1.00;2.04:0.27:66:1.00;2.18:0.12:52:0.76;2.58:0.53:31:1.00;2.58:0.52:52:1.00;2.71:0.12:66:0.77;2.85:0.12:71:0.77;2.98:0.12:52:0.77;3.11:0.27:40:1.00;3.11:0.50:52:1.00;3.11:0.27:55:1.00;3.11:0.27:59:1.00;3.24:0.12:66:0.76;3.37:0.12:71:0.77;3.50:0.12:52:0.77;3.62:0.12:64:0.80;3.76:0.12:64:0.77;3.89:0.12:71:0.81;4.02:0.12:64:0.77;4.16:0.27:31:1.00;4.16:0.27:36:1.00;4.16:0.27:40:1.00;4.16:0.27:52:1.00;4.16:0.27:55:1.00;4.16:0.27:59:1.00;4.16:0.27:64:1.00;4.29:0.12:71:0.76;4.42:0.27:31:1.00;4.42:0.27:35:1.00;4.42:0.27:40:1.00;4.42:0.27:43:1.00;4.42:0.27:45:1.00;4.42:0.27:50:1.00;4.42:0.27:59:1.00;4.56:0.12:71:0.77;4.69:0.12:74:0.78;4.82:0.12:71:0.77;4.95:0.27:31:1.00;4.95:0.27:50:1.00;4.95:0.27:62:1.00;5.07:0.12:64:0.76;5.20:0.10:50:1.00;5.34:0.12:55:0.76;5.47:0.12:79:0.81;5.60:0.12:62:0.77;5.74:0.27:33:1.00;5.74:0.27:50:1.00;5.74:0.27:55:1.00;5.74:0.27:74:1.00;5.86:0.12:71:0.78;5.99:0.12:79:0.80;6.12:0.12:43:0.77;6.25:0.27:43:1.00;6.25:0.27:50:1.00;6.25:0.27:55:1.00;6.25:0.27:57:1.00;6.25:0.27:59:1.00;6.38:0.12:71:0.77;6.51:0.12:62:0.77;6.65:0.12:62:0.78;6.78:0.12:69:0.80;6.91:0.12:69:0.77;7.05:0.12:60:0.80;7.18:0.12:60:0.79;7.31:0.27:33:1.00;7.31:0.27:41:1.00;7.31:0.27:52:1.00;7.31:0.27:57:1.00;7.31:0.38:64:1.00;7.31:0.25:69:1.00;7.45:0.12:69:0.76;7.58:0.12:69:0.79;7.71:0.12:60:0.77;7.85:0.12:57:0.81;7.98:0.12:60:0.77;8.10:0.12:64:0.81;8.23:0.12:64:0.77;8.36:0.27:31:1.00;8.36:0.27:41:1.00;8.36:0.27:43:1.00;8.36:0.27:46:1.00;8.36:0.27:57:1.00;8.49:0.12:52:0.76;8.63:0.38:32:1.00;8.63:0.27:33:1.00;8.63:0.27:36:1.00;8.63:0.27:40:1.00;8.63:0.27:41:1.00;8.63:0.27:48:1.00;8.63:0.27:60:1.00;8.76:0.12:67:0.77;8.89:0.12:64:0.78;9.02:0.12:48:0.77;9.15:0.27:36:1.00;9.15:0.27:48:1.00;9.15:0.27:64:1.00;9.28:0.12:60:0.77;9.40:0.10:36:1.00;9.40:0.10:48:1.00;9.40:0.27:56:1.00;9.40:0.10:64:1.00;9.53:0.12:48:0.77;9.66:0.27:30:1.00;9.66:0.10:36:1.00;9.66:0.10:48:1.00;9.66:0.10:64:1.00;9.66:0.27:72:1.00;9.79:0.12:60:0.77;9.91:0.12:60:0.80;10.05:0.12:64:0.79;10.18:0.12:72:0.79;10.31:0.12:67:0.78;10.45:0.27:42:1.00;10.45:0.25:60:1.00;10.58:0.12:60:0.76;10.72:0.12:64:0.79;10.85:0.12:52:0.77;10.98:0.12:52:0.80;11.49:1.07:28:1.00;11.49:0.53:40:1.00;11.49:0.53:52:1.00;11.49:0.53:55:1.00;11.49:0.25:64:1.00;11.63:0.12:64:0.77;11.76:0.12:71:0.79;11.89:0.12:64:0.77;12.03:0.27:31:1.00;12.03:0.27:33:1.00;12.03:0.27:40:1.00;12.03:0.27:43:1.00;12.03:0.27:52:1.00;12.03:0.25:64:1.00;12.16:0.12:64:0.77;12.30:0.11:64:0.80;12.43:0.12:64:0.78;12.56:0.27:31:1.00;12.56:0.27:38:1.00;12.56:0.27:40:1.00;12.56:0.27:43:1.00;12.56:0.27:59:1.00;12.56:0.25:64:1.00;12.70:0.12:64:0.76;12.83:0.27:31:1.00;12.83:0.27:40:1.00;12.83:0.27:45:1.00;12.83:0.27:50:1.00;12.83:0.27:59:1.00;12.96:0.12:71:0.77;13.10:0.12:64:0.77;13.23:0.12:64:0.77;13.35:0.12:71:0.80;13.48:0.12:71:0.76;13.61:0.27:31:1.00;13.61:0.27:50:1.00;13.61:0.27:59:1.00;13.61:0.27:60:1.00;13.74:0.12:71:0.76;13.87:0.27:31:1.00;13.87:0.27:40:1.00;13.87:0.27:43:1.00;13.87:0.27:50:1.00;13.87:0.27:59:1.00;13.87:0.38:62:1.00;13.87:0.27:64:1.00;14.01:0.12:55:0.77;14.14:0.12:71:0.81;14.27:0.12:71:0.80;14.40:0.12:62:0.79;14.52:0.12:64:0.77;14.65:0.27:43:1.00;14.65:0.38:50:1.00;14.65:0.27:55:1.00;14.65:0.27:57:1.00;14.79:0.12:71:0.76;14.92:0.12:71:0.80;15.05:0.12:71:0.79;15.19:0.12:69:0.81;15.31:0.12:64:0.77;15.44:0.12:76:0.78;15.57:0.12:67:0.77;15.70:0.27:33:1.00;15.70:0.27:52:1.00;15.70:0.27:60:1.00;15.70:0.25:69:1.00;15.70:0.27:76:1.00;15.83:0.12:69:0.76;15.96:0.12:69:0.78;16.10:0.12:72:0.77;16.23:0.27:33:1.00;16.23:0.27:40:1.00;16.23:0.27:41:1.00;16.23:0.27:45:1.00;16.23:0.38:64:1.00;16.36:0.12:69:0.79;16.50:0.12:69:0.81;16.63:0.12:69:0.77;16.76:0.27:33:1.00;16.76:0.27:45:1.00;16.76:0.25:60:1.00;16.90:0.12:60:0.77;17.03:0.27:36:1.00;17.03:0.27:40:1.00;17.03:0.25:48:1.00;17.03:0.27:64:1.00;17.17:0.12:48:0.77;17.30:0.12:60:0.79;17.43:0.12:48:0.78;17.57:0.12:67:0.80;17.70:0.12:48:0.77;17.83:0.27:36:1.00;17.83:0.27:48:1.00;17.83:0.27:55:1.00;17.83:0.27:67:1.00;17.97:0.12:60:0.76;18.10:0.27:36:1.00;18.10:0.27:60:1.00;18.10:0.27:64:1.00;18.10:0.38:67:1.00;18.10:0.27:79:1.00;18.23:0.12:52:0.77;18.37:0.11:67:0.81;18.50:0.12:67:0.79;18.62:0.12:67:0.80;18.75:0.12:60:0.76;18.88:0.27:42:1.00;18.88:0.27:57:1.00;18.88:0.27:60:1.00;19.01:0.12:59:0.76;19.15:0.12:64:0.77;19.28:0.12:64:0.77;19.41:0.10:52:0.81";
        readonly List<List<BaseEntity>> pianoShows = new List<List<BaseEntity>>();
        readonly Dictionary<List<BaseEntity>, string> pianoWhere = new Dictionary<List<BaseEntity>, string>();   // show -> zone id
        readonly Dictionary<BaseEntity, PianoProfile> pianoBy = new Dictionary<BaseEntity, PianoProfile>();   // pianist -> his profile
        void PianoStart()
        {
            PianoUiStart(); PianoMigrate();
            if (!cfg.PianoSeeded.Contains("song3")) { cfg.PianoSeeded.Add("song3"); if (!cfg.PianoSongs.ContainsKey("song3")) cfg.PianoSongs["song3"] = new PianoSong { Lead = 0f, Notes = PianoSong3 }; foreach (var f in cfg.PianoProfiles) f.Songs.Add("song3"); SaveConfig(); }
            if (!cfg.PianoSeeded.Contains("song4")) { cfg.PianoSeeded.Add("song4"); if (!cfg.PianoSongs.ContainsKey("song4")) cfg.PianoSongs["song4"] = new PianoSong { Vocals = "https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/audio/song4-vocals-v2.mp3", Lead = 3f, Notes = PianoSong4 }; foreach (var f in cfg.PianoProfiles) f.Songs.Add("song4"); SaveConfig(); }
            PianoSong s4; if (cfg.PianoSongs.TryGetValue("song4", out s4) && s4.Vocals.EndsWith("/song4-vocals-pad3.mp3")) { s4.Vocals = s4.Vocals.Replace("/song4-vocals-pad3.mp3", "/song4-vocals-v2.mp3"); s4.Notes = PianoSong4; SaveConfig(); }   // first song4 ran 3 s too long
            PianoSong r; if (cfg.PianoSongs.TryGetValue("rollcall1", out r) && r.Vocals.EndsWith("/rollcall1-vocals.mp3")) { r.Vocals = r.Vocals.Replace("/rollcall1-vocals.mp3", "/rollcall1-vocals-pad3.mp3"); r.Lead = 3f; SaveConfig(); }   // first build's link had no silence
        }
        // first start with profiles: the old single pianist becomes profile 1 (every muster zone, every song)
        void PianoMigrate()
        {
            if (cfg.PianoProfiles.Count > 0) return;
            cfg.PianoProfiles.Add(new PianoProfile { Shown = cfg.PianoName, God = cfg.PianoGod, DropLoot = cfg.PianoDropLoot, Kit = cfg.PianoKit.ToList(), Outfit = cfg.PianoOutfit.ToList(), Songs = cfg.PianoSongs.Keys.ToList() });
            SaveConfig();
        }
        void PianoStop() { foreach (var show in pianoShows.ToList()) PianoEnd(show); }
        void PianoEnd(List<BaseEntity> show) { foreach (var e in show) { pianoBy.Remove(e); if (e != null && !e.IsDestroyed) e.Kill(); } show.Clear(); pianoShows.Remove(show); pianoWhere.Remove(show); }

        // a profile plays in its linked zones (none linked = every roll call muster zone), one pianist per zone at a time
        List<ZoneDef> PianoZonesOf(PianoProfile f) { return zones.Where(z => ZoneReady(z) && (f.Zones.Count > 0 ? f.Zones.Contains(z.Id) : RollRole(z) == "muster")).ToList(); }
        // a pianist only plays the songs written for his instrument
        List<PianoSong> PianoSongsOf(PianoProfile f) { return f.Songs.Select(n => { PianoSong s; return cfg.PianoSongs.TryGetValue(n, out s) ? s : null; }).Where(s => s != null && (s.Notes != "" || s.Vocals != "") && SameInst(s.Instrument, f.Instrument)).ToList(); }
        static bool SameInst(string a, string b) { var x = InstDef(a); var y = InstDef(b); return x != null ? x == y : (a ?? "piano") == (b ?? "piano"); }

        // every instrument item Rust has: placed ones (piano, drum kit, xylophone...) and held ones (guitar, flute, trumpet...)
        static List<ItemDefinition> instCache;
        static GameObject PrefabOf(GameObjectRef r) { return r != null && r.isValid ? r.Get() : null; }
        static bool InstPlaced(ItemDefinition d) { var m = d != null ? d.GetComponent<ItemModDeployable>() : null; var go = m != null ? PrefabOf(m.entityPrefab) : null; return go != null && go.GetComponent<StaticInstrument>() != null; }
        static bool InstHeld(ItemDefinition d) { var m = d != null ? d.GetComponent<ItemModEntity>() : null; var go = m != null ? PrefabOf(m.entityPrefab) : null; return go != null && go.GetComponent<InstrumentTool>() != null; }
        static List<ItemDefinition> Instruments()
        {
            if (instCache == null || instCache.Count == 0) instCache = ItemManager.itemList.Where(d => InstPlaced(d) || InstHeld(d)).OrderBy(d => InstHeld(d)).ThenBy(d => d.shortname).ToList();
            return instCache;
        }
        static ItemDefinition InstDef(string key)
        {
            key = string.IsNullOrEmpty(key) ? "piano" : key;
            var d = ItemManager.FindItemDefinition(key);
            return d != null && (InstPlaced(d) || InstHeld(d)) ? d : Instruments().FirstOrDefault(x => x.shortname.Contains(key));
        }
        static string InstName(string key) { var d = InstDef(key); return d != null ? (d.displayName?.english ?? d.shortname) : key; }
        static string InstNext(string key, int dir)
        {
            var all = Instruments(); if (all.Count == 0) return key;
            var i = all.FindIndex(d => d.shortname == key); if (i < 0) { var d = InstDef(key); i = d != null ? all.IndexOf(d) : 0; }
            return all[((i + dir) % all.Count + all.Count) % all.Count].shortname;
        }
        HashSet<string> PianoBusy() { return new HashSet<string>(pianoWhere.Values); }
        int PianoRun(PianoProfile f, HashSet<string> busy)
        {
            var songs = PianoSongsOf(f); var n = 0; if (songs.Count == 0) return 0;
            foreach (var z in PianoZonesOf(f))
            {
                if (!busy.Add(z.Id)) continue;
                Vector3 at; float yaw; PianoSpot(f, z, out at, out yaw);
                PianoShow(null, at, yaw, songs[UnityEngine.Random.Range(0, songs.Count)], f, z.Id); n++;
            }
            return n;
        }
        void PianoSpot(PianoProfile f, ZoneDef z, out Vector3 at, out float yaw)
        {
            string sp; var v = f.Spots.TryGetValue(z.Id, out sp) ? sp.Split(' ') : new string[0];
            if (v.Length == 4) { at = new Vector3(Fl(v[0]), Fl(v[1]), Fl(v[2])); yaw = Fl(v[3]); return; }
            RaycastHit g; at = z.Centre; yaw = UnityEngine.Random.Range(0f, 360f);
            if (Physics.Raycast(at + Vector3.up * (z.SizeY / 2f + 2f), Vector3.down, out g, z.SizeY + 30f, GroundMask, QueryTriggerInteraction.Ignore)) at = g.point;
        }
        void PianoRollCall(bool force = false)
        {
            if (!cfg.PianoAtRollCall && !force) return;
            var busy = PianoBusy();
            foreach (var f in cfg.PianoProfiles.Where(f => f.On && (f.AtRollCall || force))) PianoRun(f, busy);
        }
        // profiles with "every N minutes" also play between roll calls
        void PianoTick60()
        {
            var now = Now();
            foreach (var f in cfg.PianoProfiles.Where(f => f.On && f.EveryMin > 0))
            {
                if (f.Next == 0) f.Next = now + f.EveryMin * 60L;
                else if (now >= f.Next) { f.Next = now + f.EveryMin * 60L; PianoRun(f, PianoBusy()); }
            }
        }
        string PianoZonesText(PianoProfile f) { var n = PianoZonesOf(f).Select(z => z.Name).ToArray(); return n.Length > 0 ? string.Join(", ", n) : f.Zones.Count > 0 ? "its zones are switched off" : "no muster zone yet (/zadmin, Players, Roll call = muster)"; }
        string PianoTimesText(PianoProfile f)
        {
            var t = new List<string>();
            if (f.AtRollCall && cfg.PianoAtRollCall) t.Add("roll call (next " + (rollEnd > 0 ? "now" : "in " + Dur(rollNext - Now())) + ")");
            if (f.EveryMin > 0) t.Add("every " + f.EveryMin + " min" + (f.Next > 0 ? " (next in " + Dur(Math.Max(0, f.Next - Now())) + ")" : ""));
            return !f.On ? "never (profile off)" : t.Count == 0 ? "only when you press PLAY" : string.Join(" and ", t.ToArray());
        }

        static string DeployPrefab(ItemDefinition def) { var d = def != null ? def.GetComponent<ItemModDeployable>() : null; return d != null ? d.entityPrefab.resourcePath : null; }

        void PianoShow(BasePlayer admin, Vector3 at, float yaw, PianoSong song, PianoProfile prof, string zoneId = "")
        {
            // a placed instrument (piano, drum kit...) appears at the spot and he sits at it; a held one (guitar...) he takes out there
            var inst = InstDef(prof.Instrument); bool held = InstHeld(inst);
            if (inst == null) { if (admin != null) Msg(admin, "Rust has no instrument called " + prof.Instrument + "."); else PrintWarning("Piano Man: no instrument " + prof.Instrument); return; }
            StaticInstrument piano = null;
            if (!held)
            {
                var path = DeployPrefab(inst);
                piano = path != null ? GameManager.server.CreateEntity(path, at, Quaternion.Euler(0f, yaw, 0f)) as StaticInstrument : null;
                if (piano == null) { if (admin != null) Msg(admin, InstName(prof.Instrument) + " can't be placed."); else PrintWarning("Piano Man: can't place " + prof.Instrument); return; }
            }
            var show = new List<BaseEntity>(); pianoShows.Add(show); if (zoneId != "") pianoWhere[show] = zoneId;
            if (piano != null) { piano.enableSaving = false; piano.Spawn(); show.Add(piano); }

            DeployableBoomBox box = null;
            var url = (song.Vocals ?? "").Trim(); var notes = (song.Notes ?? "").Trim();
            if (url != "")
            {
                var bpath = DeployPrefab(ItemManager.FindItemDefinition("boombox"));
                // sunk into the ground under the piano: out of sight, the sound still plays from there
                box = bpath != null ? GameManager.server.CreateEntity(bpath, at + Vector3.down * 0.9f, Quaternion.Euler(0f, yaw, 0f)) as DeployableBoomBox : null;
                if (box != null)
                {
                    box.enableSaving = false; box.IsStatic = true; box.Spawn(); show.Add(box);
                    var list = BoomBox.ServerUrlList ?? "";
                    if (!list.Contains(url)) ConsoleSystem.Run(ConsoleSystem.Option.Server.Quiet(), "boombox.serverurllist", (list == "" ? "" : list + ",") + "PianoVocals" + pianoShows.Count + "," + url);
                    box.BoxController.CurrentRadioIp = url; box.SendNetworkUpdate();   // clients get the link while the pianist walks
                }
            }

            var side = Quaternion.Euler(0f, yaw, 0f) * new Vector3(6f, 0f, 2f);
            var start = at + side; RaycastHit g;
            if (Physics.Raycast(start + Vector3.up * 5f, Vector3.down, out g, 15f, GroundMask, QueryTriggerInteraction.Ignore)) start = g.point;
            var body = GameManager.server.CreateEntity("assets/prefabs/player/player.prefab", start, Quaternion.identity) as BasePlayer;
            if (body == null) { PianoEnd(show); return; }
            body.userID = FakeId("pianist" + pianoShows.Count + UnityEngine.Random.Range(0, 99999)); body.UserIDString = body.userID.ToString(); body.displayName = prof.Shown; body.enableSaving = false;
            body.Spawn(); if (body.IsSleeping()) body.EndSleeping(); BasePlayer.bots.Remove(body); body.InitializeHealth(100f, 100f);
            show.Add(body); pianoBy[body] = prof;
            if (prof.Kit.Count > 0)
                foreach (var k in prof.Kit)
                {
                    var f = k.Split(':'); if (f.Length < 4) continue; int amt; ulong skin; int.TryParse(f[2], out amt); ulong.TryParse(f[3], out skin);
                    var it = ItemManager.CreateByName(f[1], Math.Max(1, amt), skin); if (it == null) continue;
                    var c = f[0] == "wear" ? body.inventory.containerWear : f[0] == "belt" ? body.inventory.containerBelt : body.inventory.containerMain;
                    if (!it.MoveToContainer(c)) it.Remove();
                }
            else foreach (var sn in prof.Outfit) { var it = ItemManager.CreateByName(sn); if (it != null && !it.MoveToContainer(body.inventory.containerWear)) it.Remove(); }
            body.SendNetworkUpdate();

            var length = notes == "" ? 60f : notes.Split(';').Where(n => n.Split(':').Length >= 4).Select(n => { var f = n.Split(':'); return Fl(f[0]) + Fl(f[1]); }).DefaultIfEmpty(0f).Max() + 1.5f;   // shortcut: a vocals-only song plays 60 s
            Item tool = null;
            PianoWalk(show, body, at, held ? 0.4f : 1.3f, () =>
            {
                BaseEntity player = piano; InstrumentKeyController keys = piano != null ? piano.KeyController : null;
                if (held)
                {
                    tool = ItemManager.Create(inst);
                    if (tool == null || !tool.MoveToContainer(body.inventory.containerBelt)) { tool?.Remove(); PianoEnd(show); return; }
                    body.UpdateActiveItem(tool.uid); SetYaw(body, yaw); body.SendNetworkUpdate();
                    var te = tool.GetHeldEntity() as InstrumentTool; player = te; keys = te != null ? te.KeyController : null;
                }
                else if (piano == null || piano.IsDestroyed) { PianoEnd(show); return; }
                else piano.MountPlayer(body);
                var lead = 0f;
                if (box != null)
                {
                    box.BoxController.ServerTogglePlay(true);
                    lead = Mathf.Max(0f, song.Lead);   // the mp3 starts with this much silence, so a late stream start only loses silence
                }
                if (notes != "") timer.Once(lead, () => PianoPlay(player, keys, notes));
                timer.Once(lead + length, () =>
                {
                    if (box != null && !box.IsDestroyed) box.BoxController.ServerTogglePlay(false);
                    if (piano != null && !piano.IsDestroyed && body != null && !body.IsDestroyed) piano.DismountPlayer(body);
                    if (tool != null) { tool.RemoveFromContainer(); tool.Remove(); tool = null; }
                    if (body == null || body.IsDestroyed) { PianoEnd(show); return; }
                    PianoWalk(show, body, start, 0.5f, () => PianoEnd(show));
                });
            });
        }
        static float Fl(string s) { return float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture); }

        // walks a body on the ground at 1.6 m/s until it is near the spot
        void PianoWalk(List<BaseEntity> show, BasePlayer b, Vector3 to, float stopAt, Action done)
        {
            Timer t = null; var tries = 0;
            t = timer.Every(0.1f, () =>
            {
                if (b == null || b.IsDestroyed || ++tries > 600) { t.Destroy(); PianoEnd(show); return; }
                var cur = b.transform.position; var flat = new Vector3(to.x - cur.x, 0f, to.z - cur.z); var dist = flat.magnitude;
                if (dist <= stopAt) { t.Destroy(); done(); return; }
                var next = cur + flat / dist * Mathf.Min(0.16f, dist); RaycastHit g;
                if (Physics.Raycast(next + Vector3.up * 0.6f, Vector3.down, out g, 2.6f, GroundMask, QueryTriggerInteraction.Ignore)) next.y = g.point.y;
                SetYaw(b, YawOf(flat.x, flat.z)); b.ServerPosition = next; b.SendNetworkUpdate_Position();
            });
        }

        // each note becomes the piano key with the same MIDI number (moved by octaves into the piano's range), sent like a player's key press
        void PianoPlay(BaseEntity piano, InstrumentKeyController kc, string notes)
        {
            var keys = kc?.Bindings?.BaseBindings; if (piano == null || keys == null || keys.Length == 0) return;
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
            list.Add(new SetItem { Key = "cfg.piano.profiles", Cat = "PIANOMAN", Label = "Pianists", Hint = "Profiles, zones, looks and loot: /pianoman (or the Piano Man card in /bca).", Kind = "text", Def = "",
                Str = () => string.Join(", ", cfg.PianoProfiles.Select(f => f.Name + (f.On ? "" : " (off)")).ToArray()), Put = s => { } });
            list.Add(new SetItem { Key = "cfg.piano.add", Cat = "PIANOMAN", Label = "Add song", Hint = "Type a name (no spaces) and press Enter. Then set its vocals link and notes.", Kind = "text", Str = () => "", Def = "",
                Put = s => { var n = s.Trim().Replace(" ", "_"); if (n != "" && !cfg.PianoSongs.ContainsKey(n)) cfg.PianoSongs[n] = new PianoSong(); } });
            list.Add(new SetItem { Key = "cfg.piano.remove", Cat = "PIANOMAN", Label = "Remove song", Hint = "Type a song's name and press Enter.", Kind = "text", Str = () => "", Def = "",
                Put = s => cfg.PianoSongs.Remove(s.Trim()) });
            foreach (var kv in cfg.PianoSongs.OrderBy(x => x.Key))
            {
                var song = kv.Value; var name = kv.Key;
                list.Add(new SetItem { Key = "cfg.piano." + name + ".vocals", Cat = "PIANOMAN", Label = name + ": vocals link", Hint = "Direct link to an mp3 the boombox plays. Empty = piano only.  Test: PLAY HERE in /pianoman, " + name, Kind = "text", Def = "",
                    Str = () => song.Vocals, Put = s => song.Vocals = s.Trim() });
                list.Add(new SetItem { Key = "cfg.piano." + name + ".lead", Cat = "PIANOMAN", Label = name + ": silence before vocals", Hint = "Seconds of silence at the start of the mp3. The piano starts after this.", Kind = "float", Unit = "s", Def = "3", Max = 30,
                    Num = () => song.Lead, Put = s => song.Lead = float.Parse(s, CultureInfo.InvariantCulture) });
                list.Add(new SetItem { Key = "cfg.piano." + name + ".notes", Cat = "PIANOMAN", Label = name + ": piano notes", Hint = "Paste a note line (start:length:midi:velocity;...) and press Enter. Empty = vocals only.", Kind = "text", Def = "",
                    Str = () => song.Notes == "" ? "" : song.Notes.Split(';').Length + " notes", Put = s => { s = s.Trim(); if (s == "" || s.Contains(":")) song.Notes = s; } });
            }
        }
