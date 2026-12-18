// BrickCityPrison.cs - Brick City Prison: one plugin for everything (56 menus + all the logic behind them).
// Made from the MENUEshop project "Brick City Prison" (menus) and the backend design doc. Put it in oxide/plugins (or carbon/plugins).
// Needs: ImageLibrary (pictures). Data: oxide/data/BrickCityPrison/. Admin: grant brickcityprison.admin, then /bca setup.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oxide.Core;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using UnityEngine;

namespace Oxide.Plugins
{
    [Info("BrickCityPrison", "Brick", "1.0.0")]
    [Description("Brick City Prison: apartments, build editor, props, limits, zones, law, NPCs, professions, quests and all their menus in one plugin.")]
    public class BrickCityPrison : RustPlugin
    {
//@@SRC@@

        // ======================================================================== generated from the menu project (do not edit by hand)
        void DefineMenus()
        {
//@@DEFS@@
        }

        static readonly Dictionary<string, string> NamedRaw = new Dictionary<string, string>
        {
//@@NAMED@@
        };

        static readonly string[] Images = { //@@IMAGES@@ };

        protected override void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
//@@LANG@@
            }, this);
        }
    }
}
