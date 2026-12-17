using System.Collections.Generic;
using Sandbox;
using Sandbox.Game.Gui;
using Sandbox.Game.GUI;
using Sandbox.Graphics;
using Sandbox.Graphics.GUI;
using VRage.Input;
using VRage.Utils;
using VRageMath;

namespace HudElementMover
{
    // Edit mode: drag = move, right click = hide/show, R = reset element, Shift+R = reset all,
    // arrow keys = nudge, Esc or the hotkey = save and close.
    public class EditorScreen : MyGuiScreenBase
    {
        private const string Blank = "Textures\\GUI\\Blank.dds";

        private struct Box
        {
            public string Id;
            public string Label;
            public RectangleF Rect;
            public bool IsStat;
        }

        private readonly List<Box> boxes = new List<Box>();
        private string dragId;
        private bool dragIsStat;
        private Vector2 lastMouse;
        private string hoverId;
        private bool hoverIsStat;
        private bool justOpened = true;

        public EditorScreen() : base(null, null, null, false, null, 0f, 0f)
        {
            CanHideOthers = false;
            CanBeHidden = false;
            EnabledBackgroundFade = false;
            DrawMouseCursor = true;
            m_closeOnEsc = true;
        }

        public override string GetFriendlyName() => "HudElementMoverEditor";

        // Time the editor was last closed (Environment.TickCount); the hotkey is ignored briefly after closing
        public static int LastClosedMs = int.MinValue / 2;

        public static bool IsHotkey(IMyInput input)
        {
            return input.IsAnyCtrlKeyPressed() && input.IsAnyShiftKeyPressed() && input.IsNewKeyPressed(Plugin.Config.HotkeyKey);
        }

        public override bool CloseScreen(bool isUnloading = false)
        {
            Plugin.Config.Save();
            HudPatches.RefreshHidden();
            LastClosedMs = System.Environment.TickCount;
            return base.CloseScreen(isUnloading);
        }

        private void BuildBoxes()
        {
            boxes.Clear();
            var hud = MyGuiScreenHudSpace.Static;
            if (hud == null) return;

            // Block info
            var help = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_contextHelp"));
            var info = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_blockInfo"));
            if (help != null)
            {
                RectangleF r;
                if (help.Visible && help.Size.Y > 0.02f)
                {
                    r = help.Rectangle;
                    if (info != null && info.Visible && info.Size.Y > 0.01f) r = Union(r, info.Rectangle);
                }
                else
                {
                    // not aiming at a block: placeholder, anchored top-right like vanilla
                    var size = new Vector2(0.22f, 0.32f);
                    r = new RectangleF(help.Position - new Vector2(size.X, 0f), size);
                }
                Add(Ids.BlockInfo, "Block-Info", r, false);
            }

            // Notifications (centered on Position)
            var n = MyHud.Notifications;
            if (n != null)
            {
                var size = new Vector2(0.36f, 0.07f);
                Add(Ids.Notifications, "Notifications", new RectangleF(n.Position - new Vector2(size.X / 2f, 0.01f), size), false);
            }

            // Chat
            var chat = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_chatControl"));
            if (chat != null)
                Add(Ids.Chat, "Chat", chat.Rectangle, false);

            // Hints
            var qp = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_questlogsAreaPanel"));
            if (qp != null)
            {
                var q = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_questlogControl"));
                RectangleF r = new RectangleF(qp.Position, new Vector2(0.4f, 0.22f));
                if (q != null && q.Size.X > 0.01f) r = new RectangleF(qp.Position, new Vector2(q.Size.X, System.Math.Max(q.Size.Y, 0.1f)));
                Add(Ids.Hints, "Hints", r, false);
            }

            // Blocks left
            var bl = HudPatches.Get<MyGuiControlBase>(hud, AccessField("m_blocksLeft"));
            if (bl != null)
            {
                var r = bl.Rectangle;
                if (r.Width < 0.08f) r.Width = 0.08f;
                if (r.Height < 0.025f) r.Height = 0.025f;
                Add(Ids.BlocksLeft, "Blocks left", r, false);
            }

            // Stat controls
            for (int i = 0; i < HudPatches.Stats.Count; i++)
            {
                Vector2 min, max;
                if (!HudPatches.GetStatBoundsPx(HudPatches.Stats[i], out min, out max)) continue;
                var tl = MyGuiManager.GetNormalizedCoordinateFromScreenCoordinate(min);
                var br = MyGuiManager.GetNormalizedCoordinateFromScreenCoordinate(max);
                var size = br - tl;
                if (size.X < 0.01f || size.Y < 0.01f) continue;
                Add(HudPatches.StatKey(i), "Stats " + (i + 1), new RectangleF(tl, size), true);
            }
        }

        private static readonly Dictionary<string, System.Reflection.FieldInfo> fieldCache = new Dictionary<string, System.Reflection.FieldInfo>();
        private static System.Reflection.FieldInfo AccessField(string name)
        {
            System.Reflection.FieldInfo f;
            if (!fieldCache.TryGetValue(name, out f))
            {
                f = HarmonyLib.AccessTools.Field(typeof(MyGuiScreenHudSpace), name);
                fieldCache[name] = f;
            }
            return f;
        }

        private static RectangleF Union(RectangleF a, RectangleF b)
        {
            var min = Vector2.Min(a.Position, b.Position);
            var max = Vector2.Max(a.Position + a.Size, b.Position + b.Size);
            return new RectangleF(min, max - min);
        }

        private void Add(string id, string label, RectangleF r, bool isStat)
        {
            boxes.Add(new Box { Id = id, Label = label, Rect = r, IsStat = isStat });
        }

        private bool Pick(Vector2 mouse, out Box picked)
        {
            picked = default(Box);
            float best = float.MaxValue;
            bool found = false;
            foreach (var b in boxes)
            {
                var r = b.Rect;
                if (mouse.X < r.X || mouse.Y < r.Y || mouse.X > r.X + r.Width || mouse.Y > r.Y + r.Height) continue;
                float area = r.Width * r.Height;
                if (area < best) { best = area; picked = b; found = true; }
            }
            return found;
        }

        // Moves an element by a delta in normalized GUI coordinates
        private static void Move(string id, bool isStat, Vector2 delta)
        {
            var s = Plugin.Config.Get(id);
            if (isStat)
            {
                var px = MyGuiManager.GetScreenSizeFromNormalizedSize(delta);
                s.X += px.X / MySandboxGame.ScreenSize.X;
                s.Y += px.Y / MySandboxGame.ScreenSize.Y;
            }
            else
            {
                s.X += delta.X;
                s.Y += delta.Y;
            }
        }

        public override void HandleInput(bool receivedFocusInThisUpdate)
        {
            base.HandleInput(receivedFocusInThisUpdate);
            if (State != MyGuiScreenState.OPENED && State != MyGuiScreenState.OPENING) return;
            var input = MyInput.Static;
            if (!justOpened && IsHotkey(input)) { CloseScreen(); return; }
            justOpened = false;

            BuildBoxes();
            var mouse = MyGuiManager.MouseCursorPosition;
            Box hover;
            bool hasHover = Pick(mouse, out hover);
            hoverId = hasHover ? hover.Id : null;
            hoverIsStat = hasHover && hover.IsStat;

            if (input.IsNewLeftMousePressed() && hasHover)
            {
                dragId = hover.Id;
                dragIsStat = hover.IsStat;
                lastMouse = mouse;
            }
            if (dragId != null)
            {
                if (input.IsLeftMousePressed())
                {
                    var d = mouse - lastMouse;
                    if (d != Vector2.Zero) Move(dragId, dragIsStat, d);
                    lastMouse = mouse;
                }
                else dragId = null;
            }

            if (input.IsNewRightMousePressed() && hasHover)
            {
                var s = Plugin.Config.Get(hover.Id);
                s.Hidden = !s.Hidden;
                HudPatches.RefreshHidden();
            }

            if (input.IsNewKeyPressed(MyKeys.R))
            {
                if (input.IsAnyShiftKeyPressed()) Plugin.Config.ResetAll();
                else if (hasHover) { var s = Plugin.Config.Get(hover.Id); s.X = 0; s.Y = 0; s.Hidden = false; }
                HudPatches.RefreshHidden();
            }

            if (hasHover)
            {
                var px = MyGuiManager.GetNormalizedSizeFromScreenSize(new Vector2(1f, 1f));
                var step = input.IsAnyShiftKeyPressed() ? px * 10f : px;
                if (input.IsNewKeyPressed(MyKeys.Left)) Move(hover.Id, hover.IsStat, new Vector2(-step.X, 0));
                if (input.IsNewKeyPressed(MyKeys.Right)) Move(hover.Id, hover.IsStat, new Vector2(step.X, 0));
                if (input.IsNewKeyPressed(MyKeys.Up)) Move(hover.Id, hover.IsStat, new Vector2(0, -step.Y));
                if (input.IsNewKeyPressed(MyKeys.Down)) Move(hover.Id, hover.IsStat, new Vector2(0, step.Y));
            }
        }

        public override bool Draw()
        {
            if (!base.Draw()) return false;

            foreach (var b in boxes)
            {
                bool hidden = Plugin.Config.Get(b.Id).Hidden;
                bool hot = b.Id == hoverId || b.Id == dragId;
                Color fill = hidden ? new Color(160, 40, 40, 70) : (hot ? new Color(255, 160, 40, 70) : new Color(40, 140, 255, 45));
                Color edge = hidden ? new Color(255, 80, 80) : (hot ? new Color(255, 190, 60) : new Color(90, 180, 255));
                MyGuiManager.DrawSpriteBatch(Blank, b.Rect.Position, b.Rect.Size, fill, MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP);
                MyGuiManager.DrawBorders(b.Rect.Position, b.Rect.Size, edge, 2);
                MyGuiManager.DrawString("White", hidden ? b.Label + " (hidden)" : b.Label, b.Rect.Position + new Vector2(0.004f, 0.004f), 0.6f, edge, MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP);
            }

            string help = "HUD EDITOR   Drag = move   Right click = hide/show   Arrows = 1 px (Shift 10 px)   R = reset element   Shift+R = reset all   Esc / Ctrl+Shift+" + Plugin.Config.HotkeyKey + " = save and close";
            var size = MyGuiManager.MeasureString("White", help, 0.7f);
            var pos = new Vector2(0.5f, 0.03f);
            MyGuiManager.DrawSpriteBatch(Blank, pos - new Vector2(size.X / 2f + 0.01f, 0.005f), size + new Vector2(0.02f, 0.01f), new Color(0, 0, 0, 170), MyGuiDrawAlignEnum.HORISONTAL_LEFT_AND_VERTICAL_TOP);
            MyGuiManager.DrawString("White", help, pos, 0.7f, Color.White, MyGuiDrawAlignEnum.HORISONTAL_CENTER_AND_VERTICAL_TOP);
            return true;
        }
    }
}
