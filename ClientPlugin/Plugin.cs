using System;
using HarmonyLib;
using Sandbox.Game.Gui;
using Sandbox.Game.World;
using Sandbox.Graphics.GUI;
using VRage.Input;
using VRage.Plugins;
using VRage.Utils;

namespace HudElementMover
{
    // HUD Element Mover: move or hide vanilla HUD elements (client side only).
    // Ctrl+Shift+<hotkey> (default OemPlus, configurable in Storage\HudElementMover.xml) opens the editor.
    public class Plugin : IPlugin
    {
        public static MoverConfig Config;
        private Harmony harmony;

        public void Init(object gameInstance)
        {
            Config = MoverConfig.Load();
            if (Config.IsNew) Config.Save(); // writes the file once so the Hotkey setting is visible; an existing file is never rewritten at startup
            harmony = new Harmony("theScriptHD.HudElementMover");
            HudPatches.Apply(harmony);
            HudPatches.RefreshHidden();
            MyLog.Default.WriteLine("HudElementMover: loaded");
        }

        public void Update()
        {
            try
            {
                if (MySession.Static == null || MyGuiScreenHudSpace.Static == null)
                    return;
                var input = MyInput.Static;
                if (input == null || !EditorScreen.IsHotkey(input))
                    return;
                // Ignore the key press that just closed the editor, and never open a second editor
                if (Environment.TickCount - EditorScreen.LastClosedMs < 300)
                    return;
                if (MyScreenManager.GetFirstScreenOfType<EditorScreen>() != null)
                    return;
                if (MyScreenManager.GetScreenWithFocus() is MyGuiScreenGamePlay)
                    MyGuiSandbox.AddScreen(new EditorScreen());
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("HudElementMover: Update error " + e);
            }
        }

        public void Dispose()
        {
            harmony?.UnpatchAll(harmony.Id);
        }
    }
}
