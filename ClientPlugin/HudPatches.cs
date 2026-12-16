using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Sandbox;
using Sandbox.Game.Gui;
using Sandbox.Game.GUI;
using Sandbox.Graphics.GUI;
using VRage.Utils;
using VRageMath;

namespace HudElementMover
{
    // Element ids
    public static class Ids
    {
        public const string BlockInfo = "BlockInfo";
        public const string Notifications = "Notifications";
        public const string Chat = "Chat";
        public const string Hints = "Hints";
        public const string BlocksLeft = "BlocksLeft";
        public const string StatPrefix = "Stats_";
    }

    public static class HudPatches
    {
        private static readonly Type HudType = typeof(MyGuiScreenHudSpace);
        private static readonly FieldInfo fContextHelp = AccessTools.Field(HudType, "m_contextHelp");
        private static readonly FieldInfo fBlockInfo = AccessTools.Field(HudType, "m_blockInfo");
        private static readonly FieldInfo fChat = AccessTools.Field(HudType, "m_chatControl");
        private static readonly FieldInfo fQuestPanel = AccessTools.Field(HudType, "m_questlogsAreaPanel");
        private static readonly FieldInfo fQuestlog = AccessTools.Field(HudType, "m_questlogControl");
        private static readonly FieldInfo fBuffInfo = AccessTools.Field(HudType, "m_buffInfoControl");
        private static readonly FieldInfo fBlocksLeft = AccessTools.Field(HudType, "m_blocksLeft");
        private static readonly FieldInfo fStatControls = AccessTools.Field(HudType, "m_statControls");
        private static readonly AccessTools.FieldRef<MyGuiScreenBase, float> TransitionAlpha =
            AccessTools.FieldRefAccess<MyGuiScreenBase, float>("m_transitionAlpha");
        private static readonly FieldInfo fBindings = AccessTools.Field(typeof(MyStatControls), "m_bindings");
        private static FieldInfo fBindingControl;

        // Vanilla base positions captured after RecreateControls
        private static Vector2 blocksLeftBase;
        private static Vector2 questPanelBase;
        public static readonly List<MyStatControls> Stats = new List<MyStatControls>();
        private static readonly List<Vector2> statBasePx = new List<Vector2>();
        private static MyHudNotifications notifOwner;
        private static Vector2 notifBase;

        // Replaced as a whole (never mutated) because stat controls may draw on a worker thread
        private static volatile HashSet<MyStatControls> hiddenStats = new HashSet<MyStatControls>();
        private static bool notificationsHidden;

        private static readonly PropertyInfo pHudDefinition = AccessTools.Property(typeof(MyHud), "HudDefinition");

        // Stat groups are saved per HUD definition, so HUD mods that swap the definition keep their own offsets.
        // The key strings are cached and only rebuilt when the HUD definition object changes (no per-frame allocations).
        private static object cachedDef;
        private static string cachedPrefix = Ids.StatPrefix;
        private static readonly List<string> keyCache = new List<string>();

        private static void CheckDefinition()
        {
            object def = null;
            try { def = pHudDefinition?.GetValue(null, null); } catch { }
            if (ReferenceEquals(def, cachedDef) && keyCache.Count > 0) return;
            bool changed = !ReferenceEquals(def, cachedDef);
            cachedDef = def;
            string sub = null;
            try { sub = (def as VRage.Game.MyDefinitionBase)?.Id.SubtypeName; } catch { }
            cachedPrefix = string.IsNullOrEmpty(sub) ? Ids.StatPrefix : Ids.StatPrefix + sub + "_";
            keyCache.Clear();
            if (changed && Plugin.Config != null && Stats.Count > 0) RefreshHidden();
        }

        public static string StatKey(int index)
        {
            CheckDefinition();
            while (keyCache.Count <= index) keyCache.Add(cachedPrefix + keyCache.Count);
            return keyCache[index];
        }

        public static void Apply(Harmony h)
        {
            h.Patch(AccessTools.Method(HudType, "RecreateControls"), postfix: new HarmonyMethod(typeof(HudPatches), nameof(RecreatePostfix)));
            h.Patch(AccessTools.Method(HudType, "PrepareDraw"), postfix: new HarmonyMethod(typeof(HudPatches), nameof(PrepareDrawPostfix)));
            h.Patch(AccessTools.Method(HudType, "Draw"), postfix: new HarmonyMethod(typeof(HudPatches), nameof(DrawPostfix)));
            h.Patch(AccessTools.Method(typeof(MyStatControls), "Draw"), prefix: new HarmonyMethod(typeof(HudPatches), nameof(StatDrawPrefix)));
            h.Patch(AccessTools.Method(typeof(MyHudNotifications), "Draw"), prefix: new HarmonyMethod(typeof(HudPatches), nameof(NotificationsDrawPrefix)));
        }

        public static T Get<T>(MyGuiScreenHudSpace hud, FieldInfo f) where T : class
        {
            return f == null || hud == null ? null : f.GetValue(hud) as T;
        }

        public static void RefreshHidden()
        {
            var cfg = Plugin.Config;
            var set = new HashSet<MyStatControls>();
            for (int i = 0; i < Stats.Count; i++)
                if (cfg.Get(StatKey(i)).Hidden) set.Add(Stats[i]);
            hiddenStats = set;
            notificationsHidden = cfg.Get(Ids.Notifications).Hidden;
        }

        private static void RecreatePostfix(MyGuiScreenHudSpace __instance)
        {
            try
            {
                var bl = Get<MyGuiControlBase>(__instance, fBlocksLeft);
                if (bl != null) blocksLeftBase = bl.Position;
                var qp = Get<MyGuiControlBase>(__instance, fQuestPanel);
                if (qp != null) questPanelBase = qp.Position;
                Stats.Clear();
                statBasePx.Clear();
                var list = Get<List<MyStatControls>>(__instance, fStatControls);
                if (list != null)
                    foreach (var s in list) { Stats.Add(s); statBasePx.Add(s.Position); }
                RefreshHidden();
            }
            catch (Exception e) { MyLog.Default.WriteLine("HudElementMover: Recreate " + e); }
        }

        private static void PrepareDrawPostfix(MyGuiScreenHudSpace __instance)
        {
            if (TransitionAlpha(__instance) < 1f || !MyHud.IsVisible)
                return;
            try
            {
                var cfg = Plugin.Config;

                // Block info (title/description + components), vanilla re-sets these every frame
                var s = cfg.Get(Ids.BlockInfo);
                var help = Get<MyGuiControlBase>(__instance, fContextHelp);
                var info = Get<MyGuiControlBase>(__instance, fBlockInfo);
                var off = new Vector2(s.X, s.Y);
                if (help != null)
                {
                    help.Position += off;
                    if (s.Hidden) help.Visible = false;
                }
                if (info != null)
                {
                    info.Position += off;
                    if (s.Hidden) info.Visible = false;
                }

                // Notifications
                var n = MyHud.Notifications;
                if (n != null)
                {
                    if (!ReferenceEquals(n, notifOwner)) { notifOwner = n; notifBase = n.Position; }
                    s = cfg.Get(Ids.Notifications);
                    n.Position = notifBase + new Vector2(s.X, s.Y);
                }

                // Hints (questlog + buff info)
                s = cfg.Get(Ids.Hints);
                var qp = Get<MyGuiControlBase>(__instance, fQuestPanel);
                if (qp != null)
                {
                    var target = questPanelBase + new Vector2(s.X, s.Y);
                    if (qp.Position != target) { qp.Position = target; qp.UpdateArrange(); }
                }
                if (s.Hidden)
                {
                    var q = Get<MyGuiControlBase>(__instance, fQuestlog);
                    var b = Get<MyGuiControlBase>(__instance, fBuffInfo);
                    if (q != null) q.Visible = false;
                    if (b != null) b.Visible = false;
                }

                // Blocks left label
                s = cfg.Get(Ids.BlocksLeft);
                var bl = Get<MyGuiControlBase>(__instance, fBlocksLeft);
                if (bl != null) bl.Position = blocksLeftBase + new Vector2(s.X, s.Y);

                // Chat visibility (position is set in Draw)
                s = cfg.Get(Ids.Chat);
                if (s.Hidden)
                {
                    var chat = Get<MyGuiControlBase>(__instance, fChat);
                    if (chat != null && !chat.HasFocus) chat.Visible = false;
                }

                // Stat controls (positions in pixels, offsets stored as screen fraction)
                var screen = new Vector2(MySandboxGame.ScreenSize.X, MySandboxGame.ScreenSize.Y);
                for (int i = 0; i < Stats.Count; i++)
                {
                    s = cfg.Get(StatKey(i));
                    var target = statBasePx[i] + new Vector2(s.X, s.Y) * screen;
                    if (Stats[i].Position != target) Stats[i].Position = target;
                }
            }
            catch (Exception e) { MyLog.Default.WriteLine("HudElementMover: PrepareDraw " + e); }
        }

        private static void DrawPostfix(MyGuiScreenHudSpace __instance, bool __result)
        {
            if (!__result)
                return;
            try
            {
                var cfg = Plugin.Config;
                // vanilla sets the chat position after drawing the controls; offset it for the next frame
                var s = cfg.Get(Ids.Chat);
                var chat = Get<MyGuiControlBase>(__instance, fChat);
                if (chat != null) chat.Position += new Vector2(s.X, s.Y);

                s = cfg.Get(Ids.BlocksLeft);
                if (s.Hidden)
                {
                    var bl = Get<MyGuiControlBase>(__instance, fBlocksLeft);
                    if (bl != null) bl.Visible = false;
                }
            }
            catch (Exception e) { MyLog.Default.WriteLine("HudElementMover: Draw " + e); }
        }

        private static bool StatDrawPrefix(MyStatControls __instance)
        {
            return !hiddenStats.Contains(__instance);
        }

        private static bool NotificationsDrawPrefix()
        {
            return !notificationsHidden;
        }

        // Bounding box of a stat group in pixels (editor only)
        public static bool GetStatBoundsPx(MyStatControls sc, out Vector2 min, out Vector2 max)
        {
            min = new Vector2(float.MaxValue);
            max = new Vector2(float.MinValue);
            var list = fBindings?.GetValue(sc) as IList;
            if (list == null) return false;
            bool any = false;
            foreach (var b in list)
            {
                if (b == null) continue;
                if (fBindingControl == null) fBindingControl = AccessTools.Field(b.GetType(), "Control");
                var c = fBindingControl?.GetValue(b) as IMyStatControl;
                if (c == null) continue;
                var p = c.Position;
                var sz = c.Size;
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p + sz);
                any = true;
            }
            return any;
        }
    }
}
