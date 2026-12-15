// TESTMenus.cs - made by MENUEshop. Put it in oxide/plugins.
// Players open menus with their chat commands.
// Admins: /testtest lists every menu, /testtest <menu> opens one, /testtest off closes everything.
// Menu new_hud: TEST1DD
// Pictures: copy exports/images into oxide/data/TESTMenus/images
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Oxide.Core;
using Oxide.Game.Rust.Cui;

namespace Oxide.Plugins
{
    [Info("TESTMenus", "MENUEshop", "1.0.0")]
    [Description("Menus made with MENUEshop.")]
    public class TESTMenus : RustPlugin
    {
        const string Prefix = "test";
        class MenuDef { public string Id, Layer, Perm, Json; }
        readonly Dictionary<string, MenuDef> menus = new Dictionary<string, MenuDef>();
        // per player: open = the normal menus as a Back history (the last one is on screen), huds = HUD menus on screen (they stay until closed, Back never touches them)
        readonly Dictionary<ulong, List<string>> open = new Dictionary<ulong, List<string>>();
        readonly Dictionary<ulong, HashSet<string>> huds = new Dictionary<ulong, HashSet<string>>();
        readonly Dictionary<string, string> png = new Dictionary<string, string>();
        readonly Dictionary<string, string> chatCmds = new Dictionary<string, string>();
        static readonly string[] OnJoin = { "new_hud" };
        static readonly string[] Images = { "shape-1731fntlciqdd.png", "shape-b4a7we1kj2llw.png", "shape-wulf7610pnovc.png" };
        static readonly Regex PngRx = new Regex("__PNG_(.+?)__"), ItemRx = new Regex("__ITEM_(.+?)__");

        void Init()
        {
            Def("new_hud", "Hud", "", @"[{""name"":""test.new_hud"",""parent"":""Hud"",""components"":[{""type"":""UnityEngine.UI.Image"",""color"":""0 0 0 0""},{""type"":""RectTransform"",""anchormin"":""0.5 0"",""anchormax"":""0.5 0"",""offsetmin"":""-190 120"",""offsetmax"":""190 180""}]},{""name"":""test.new_hud.lvlhud_ycupky"",""parent"":""test.new_hud"",""components"":[{""type"":""UnityEngine.UI.Image"",""color"":""0 0 0 0"",""fadeIn"":0.15},{""type"":""RectTransform"",""anchormin"":""0 1"",""anchormax"":""0 1"",""offsetmin"":""-446.67 391.33"",""offsetmax"":""-170 479.33""}]},{""name"":""test.new_hud.lvlhudstationary_u6xcvu"",""parent"":""test.new_hud.lvlhud_ycupky"",""components"":[{""type"":""UnityEngine.UI.Image"",""color"":""0 0 0 0"",""fadeIn"":0.15},{""type"":""RectTransform"",""anchormin"":""0 1"",""anchormax"":""0 1"",""offsetmin"":""26.67 -88"",""offsetmax"":""114.67 0""}]},{""name"":""test.new_hud.rectangle_qx2diy"",""parent"":""test.new_hud.lvlhudstationary_u6xcvu"",""components"":[{""type"":""UnityEngine.UI.RawImage"",""color"":""0.827 0.329 0 1"",""fadeIn"":0.15,""png"":""__PNG_shape-wulf7610pnovc.png__""},{""type"":""RectTransform"",""anchormin"":""0.5 0.5"",""anchormax"":""0.5 0.5"",""offsetmin"":""-44 -44"",""offsetmax"":""44 44""}]},{""name"":""test.new_hud.text_q5wqqe"",""parent"":""test.new_hud.lvlhudstationary_u6xcvu"",""components"":[{""type"":""UnityEngine.UI.Text"",""text"":""{L:new_hud.text_q5wqqe}"",""fontSize"":21,""font"":""pressstart2p-regular.ttf"",""align"":""MiddleLeft"",""color"":""0.925 0.925 0.937 1"",""fadeIn"":0.15},{""type"":""RectTransform"",""anchormin"":""0.5 0.5"",""anchormax"":""0.5 0.5"",""offsetmin"":""-24 -44"",""offsetmax"":""44 44""}]},{""name"":""test.new_hud.xpincreseanimationendgoal_ppgr8i"",""parent"":""test.new_hud"",""components"":[{""type"":""UnityEngine.UI.Image"",""color"":""0 0 0 0"",""fadeIn"":0.15},{""type"":""RectTransform"",""anchormin"":""0 1"",""anchormax"":""0 1"",""offsetmin"":""-305.33 391.33"",""offsetmax"":""-28.67 479.33""}]},{""name"":""test.new_hud.rectangle_x5jmx4"",""parent"":""test.new_hud.xpincreseanimationendgoal_ppgr8i"",""components"":[{""type"":""UnityEngine.UI.RawImage"",""color"":""0.957 0.384 0.102 1"",""fadeIn"":0.15,""png"":""__PNG_shape-1731fntlciqdd.png__""},{""type"":""RectTransform"",""anchormin"":""0 1"",""anchormax"":""0 1"",""offsetmin"":""0 -88"",""offsetmax"":""276.67 0""}]},{""name"":""test.new_hud.rectangle_rijj1u"",""parent"":""test.new_hud.rectangle_x5jmx4"",""components"":[{""type"":""UnityEngine.UI.RawImage"",""color"":""0.827 0.329 0 1"",""fadeIn"":0.15,""png"":""__PNG_shape-b4a7we1kj2llw.png__""},{""type"":""RectTransform"",""anchormin"":""0 1"",""anchormax"":""0 1"",""offsetmin"":""4 -88"",""offsetmax"":""190 0""}]},{""name"":""test.new_hud.text_5ri40g"",""parent"":""test.new_hud.rectangle_x5jmx4"",""components"":[{""type"":""UnityEngine.UI.Text"",""text"":""{L:new_hud.text_5ri40g}"",""fontSize"":25,""font"":""pressstart2p-regular.ttf"",""align"":""MiddleLeft"",""color"":""0.925 0.925 0.937 1"",""fadeIn"":0.15},{""type"":""RectTransform"",""anchormin"":""0.5 1"",""anchormax"":""0.5 1"",""offsetmin"":""-117.67 -88"",""offsetmax"":""91 0""}]}]");

            cmd.AddConsoleCommand(Prefix + ".ui", this, nameof(CcUi));
            cmd.AddChatCommand(Prefix + "test", this, nameof(CmdTest));
            foreach (var perm in menus.Values.Select(x => x.Perm).Where(x => x != "").Distinct()) permission.RegisterPermission(perm, this);
        }

        void Cmd(string chat, string id) { chatCmds[chat] = id; cmd.AddChatCommand(chat, this, nameof(CmdOpen)); }
        void CmdOpen(BasePlayer p, string command, string[] args) { string id; if (!chatCmds.TryGetValue(command.ToLower(), out id)) return; if (CanOpen(p, id)) Open(p, id); else SendReply(p, "You don't have permission to open that."); }
        // join menus open when the player wakes up after connecting (while loading/asleep the UI can be lost), once per connect
        readonly HashSet<ulong> joining = new HashSet<ulong>();
        void OnPlayerConnected(BasePlayer p) { if (OnJoin.Length > 0) joining.Add(p.userID); }
        void OnPlayerSleepEnded(BasePlayer p) { if (p != null && joining.Remove(p.userID)) OpenJoins(p); }
        void OpenJoins(BasePlayer p) { foreach (var id in OnJoin) if (CanOpen(p, id)) Open(p, id); }

        void Def(string id, string layer, string perm, string json) { menus[id] = new MenuDef { Id = id, Layer = layer, Perm = perm, Json = json }; }
        bool CanOpen(BasePlayer p, string id) { var perm = menus[id].Perm; return perm == "" || permission.UserHasPermission(p.UserIDString, perm); }

        // ---------- values other plugins set, shown in texts as {key}: plugins.Find("TESTMenus")?.Call("SetValue", player, "coins", "120");
        readonly Dictionary<ulong, Dictionary<string, string>> values = new Dictionary<ulong, Dictionary<string, string>>();
        readonly Dictionary<string, string> valuesAll = new Dictionary<string, string>();
        static readonly Regex ValueRx = new Regex(@"\{(\w+)\}");
        public void SetValue(BasePlayer player, string key, string value) { if (player == null || key == null) return; Dictionary<string, string> d; if (!values.TryGetValue(player.userID, out d)) values[player.userID] = d = new Dictionary<string, string>(); d[key] = value; }
        public void SetValueAll(string key, string value) { if (key == null) return; foreach (var d in values.Values) d.Remove(key); valuesAll[key] = value; }
        public void Refresh(BasePlayer player)
        {
            if (player == null) return;
            var top = Top(player); if (top != null) Draw(player, top);
            foreach (var id in Huds(player).ToList()) Draw(player, id);
        }
        string FillValues(string json, BasePlayer p)
        {
            Dictionary<string, string> d; values.TryGetValue(p.userID, out d);
            return ValueRx.Replace(json, x => { string v; return d != null && d.TryGetValue(x.Groups[1].Value, out v) || valuesAll.TryGetValue(x.Groups[1].Value, out v) ? Esc(v) : ""; });
        }

        // ---------- your logic: fill these in (MENUEshop's "brief for Claude" says what they should do)
        void MenuOpened(BasePlayer p, string menu) { }
        void MenuInput(BasePlayer p, string part, string text) { SendReply(p, "Text box " + part + ": " + text); }

        void OnServerInitialized()
        {
            var dir = Path.Combine(Path.Combine(Interface.Oxide.DataDirectory, "TESTMenus"), "images");
            foreach (var name in Images)
            {
                var file = Path.Combine(dir, name);
                if (!File.Exists(file)) { PrintWarning("Missing picture: " + file); continue; }
                png[name] = FileStorage.server.Store(data: File.ReadAllBytes(file), type: FileStorage.Type.png, entityID: CommunityEntity.ServerInstance.net.ID, numID: 0u).ToString(); // named: Rust's Dec 2026 update changed the order
            }
            // plugin (re)loaded: players already awake get the join menus now, sleeping ones when they wake
            foreach (var p in BasePlayer.activePlayerList) if (p.IsSleeping()) joining.Add(p.userID); else OpenJoins(p);
        }

        void Unload() { foreach (var p in BasePlayer.activePlayerList) foreach (var id in menus.Keys) CuiHelper.DestroyUi(p, Prefix + "." + id); }
        void OnPlayerDisconnected(BasePlayer p) { if (p != null) { open.Remove(p.userID); huds.Remove(p.userID); joining.Remove(p.userID); } }

        void CmdTest(BasePlayer p, string command, string[] args)
        {
            if (!p.IsAdmin) { SendReply(p, "Admins only."); return; }
            if (args.Length == 0) { SendReply(p, "Menus: " + string.Join(", ", menus.Keys.ToArray()) + ". Use /" + Prefix + "test <menu> or /" + Prefix + "test off"); return; }
            if (args[0] == "off") { CloseAll(p); return; }
            if (!menus.ContainsKey(args[0])) { SendReply(p, "No menu called " + args[0]); return; }
            Open(p, args[0]);
        }

        // buttons in the menus send "test.ui open|back|close|hide|input ..."
        void CcUi(ConsoleSystem.Arg arg)
        {
            // Rust (Dec 2026): Arg has no Player() and Args are StringView[]; Connection and GetString work on old and new builds
            var p = arg.Connection == null ? null : arg.Connection.player as BasePlayer; if (p == null) return;
            var a = new string[arg.Args == null ? 0 : arg.Args.Length]; for (var i = 0; i < a.Length; i++) a[i] = arg.GetString(i); if (a.Length == 0) return;
            if (a[0] == "open" && a.Length > 1 && menus.ContainsKey(a[1]) && (p.IsAdmin || CanOpen(p, a[1]))) Open(p, a[1]);
            else if (a[0] == "back") Back(p);
            else if (a[0] == "close") CloseTop(p);
            else if (a[0] == "hide" && a.Length > 1 && menus.ContainsKey(a[1])) Close(p, a[1]);
            else if (a[0] == "say" && a.Length > 1) p.SendConsoleCommand("chat.say", "/" + string.Join(" ", a.Skip(1).ToArray()));
            else if (a[0] == "input" && a.Length > 1) MenuInput(p, a[1], string.Join(" ", a.Skip(2).ToArray()));
        }

        List<string> Stack(BasePlayer p) { List<string> s; if (!open.TryGetValue(p.userID, out s)) open[p.userID] = s = new List<string>(); return s; }
        HashSet<string> Huds(BasePlayer p) { HashSet<string> h; if (!huds.TryGetValue(p.userID, out h)) huds[p.userID] = h = new HashSet<string>(); return h; }
        string Top(BasePlayer p) { var s = Stack(p); return s.Count > 0 ? s[s.Count - 1] : null; }
        void Draw(BasePlayer p, string id) { CuiHelper.DestroyUi(p, Prefix + "." + id); CuiHelper.AddUi(p, Fill(menus[id].Json, p)); }

        const int MaxBack = 20; // Back remembers this many menus (as Play)
        // a HUD just shows; a normal menu hides the one on screen, which waits for Back (as in MENUEshop's Play).
        // Opening the menu already on screen redraws it (a fresh copy with new values) without a new Back step.
        void Open(BasePlayer p, string id)
        {
            if (menus[id].Layer == "Hud") Huds(p).Add(id);
            else { var top = Top(p); if (top != id) { if (top != null) CuiHelper.DestroyUi(p, Prefix + "." + top); var s = Stack(p); s.Add(id); if (s.Count > MaxBack + 1) s.RemoveAt(0); } }
            Draw(p, id);
            MenuOpened(p, id);
        }

        // Back: the normal menu on screen goes and the one before it comes back; HUDs stay
        void Back(BasePlayer p)
        {
            var s = Stack(p); if (s.Count == 0) return;
            CuiHelper.DestroyUi(p, Prefix + "." + s[s.Count - 1]); s.RemoveAt(s.Count - 1);
            if (s.Count > 0) { Draw(p, s[s.Count - 1]); MenuOpened(p, s[s.Count - 1]); }
        }

        // close ends the normal menus: the one on screen goes and the Back history is forgotten (as in Play); HUDs stay
        void CloseTop(BasePlayer p) { var top = Top(p); if (top != null) CuiHelper.DestroyUi(p, Prefix + "." + top); Stack(p).Clear(); }
        void Close(BasePlayer p, string id)
        {
            if (menus[id].Layer == "Hud") { Huds(p).Remove(id); CuiHelper.DestroyUi(p, Prefix + "." + id); }
            else if (Top(p) == id) CloseTop(p);
            else Stack(p).RemoveAll(x => x == id);
        }
        void CloseAll(BasePlayer p) { CloseTop(p); foreach (var id in Huds(p)) CuiHelper.DestroyUi(p, Prefix + "." + id); open.Remove(p.userID); huds.Remove(p.userID); }

        // texts: translate by copying oxide/lang/en/TESTMenus.json to oxide/lang/<language>/
        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                ["new_hud.text_5ri40g"] = "x/xxx",
                ["new_hud.text_q5wqqe"] = "xx",
            }, this);
        }

        static readonly Regex LangRx = new Regex("\\{L:([^{}\"]+)\\}");
        string Translate(string json, BasePlayer p) { return LangRx.Replace(json, x => Esc(lang.GetMessage(x.Groups[1].Value, this, p.UserIDString)).Replace("\n", "\\n").Replace("\r", "")); }

        string Fill(string json, BasePlayer p)
        {
            json = Translate(json, p);
            json = PngRx.Replace(json, x => { string id; return png.TryGetValue(x.Groups[1].Value, out id) ? id : "0"; });
            // __ITEM_name|default__: an empty config item falls back to the editor's item
            json = ItemRx.Replace(json, x => { var def = ItemManager.FindItemDefinition(x.Groups[1].Value.Split('|').FirstOrDefault(s => s != "") ?? ""); return def != null ? def.itemid.ToString() : "0"; });
            return FillValues(json.Replace("{player}", Esc(p.displayName)).Replace("{steamid}", p.UserIDString)
                .Replace("{online}", BasePlayer.activePlayerList.Count.ToString()).Replace("{max}", ConVar.Server.maxplayers.ToString())
                .Replace("{time}", System.DateTime.Now.ToString("HH:mm")).Replace("{date}", System.DateTime.Now.ToString("yyyy-MM-dd"))
                .Replace("{hp}", ((int)p.health).ToString()).Replace("{server}", Esc(ConVar.Server.hostname)), p);
        }

        static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t"); }
    }
}
