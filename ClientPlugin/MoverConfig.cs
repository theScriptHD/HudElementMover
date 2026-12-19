using System;
using System.Collections.Generic;
using System.IO;
using System.Xml.Serialization;
using VRage.FileSystem;
using VRage.Input;
using VRage.Utils;

namespace HudElementMover
{
    public class ElementSetting
    {
        [XmlAttribute] public string Id;
        [XmlAttribute] public float X;
        [XmlAttribute] public float Y;
        [XmlAttribute] public bool Hidden;
    }

    // Saved in %AppData%\SpaceEngineers\Storage\HudElementMover.xml
    public class MoverConfig
    {
        // Editor hotkey: Ctrl+Shift+<Hotkey>. Any name of the VRage.Input.MyKeys enum.
        // Default OemPlus = the "+" key next to the main keys (no default binding in the game).
        // F1-F12, Insert, Home, End, Delete, PageUp/PageDown, Pause and ScrollLock are all used by the game.
        // Other plugins may use Ctrl+Shift+<key> too: change this entry if you see a clash.
        public string Hotkey = "OemPlus";

        public List<ElementSetting> Elements = new List<ElementSetting>();

        [XmlIgnore] private MyKeys? hotkeyParsed;
        [XmlIgnore] public MyKeys HotkeyKey
        {
            get
            {
                if (hotkeyParsed == null)
                {
                    MyKeys k;
                    if (Enum.TryParse(Hotkey, true, out k) && k != MyKeys.None)
                        hotkeyParsed = k;
                    else
                    {
                        MyLog.Default.WriteLine("HudElementMover: unknown hotkey '" + Hotkey + "', using OemPlus");
                        hotkeyParsed = MyKeys.OemPlus;
                    }
                }
                return hotkeyParsed.Value;
            }
        }

        [XmlIgnore] private Dictionary<string, ElementSetting> lookup;

        private static string FilePath => Path.Combine(MyFileSystem.UserDataPath, "Storage", "HudElementMover.xml");

        public ElementSetting Get(string id)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, ElementSetting>();
                foreach (var e in Elements)
                    if (e != null && e.Id != null) lookup[e.Id] = e;
            }
            ElementSetting s;
            if (!lookup.TryGetValue(id, out s))
            {
                s = new ElementSetting { Id = id };
                Elements.Add(s);
                lookup[id] = s;
            }
            return s;
        }

        public void ResetAll()
        {
            foreach (var e in Elements) { e.X = 0; e.Y = 0; e.Hidden = false; }
        }

        // True when the file did not exist or could not be read (a new file is written for the first case only)
        [XmlIgnore] public bool IsNew;

        public static MoverConfig Load()
        {
            string path = FilePath;
            try
            {
                if (File.Exists(path))
                {
                    MoverConfig cfg;
                    try
                    {
                        using (var r = File.OpenRead(path))
                            cfg = (MoverConfig)new XmlSerializer(typeof(MoverConfig)).Deserialize(r);
                    }
                    catch (Exception e)
                    {
                        // keep an unreadable file instead of overwriting it with an empty layout
                        string bad = path + ".broken";
                        try { if (File.Exists(bad)) File.Delete(bad); File.Move(path, bad); } catch { }
                        MyLog.Default.WriteLine("HudElementMover: config could not be read (" + e.Message + "), moved to " + bad);
                        return new MoverConfig { IsNew = true };
                    }
                    if (cfg == null) return new MoverConfig { IsNew = true };
                    // OemPipe was the default for a short time before it clashed with other plugins
                    if (string.Equals(cfg.Hotkey, "OemPipe", StringComparison.OrdinalIgnoreCase)) cfg.Hotkey = "OemPlus";
                    return cfg;
                }
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("HudElementMover: config load failed " + e.Message);
            }
            return new MoverConfig { IsNew = true };
        }

        public void Save()
        {
            try
            {
                Elements.RemoveAll(e => e == null || (e.X == 0 && e.Y == 0 && !e.Hidden));
                lookup = null;
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // write to a temp file first so a failed write cannot destroy the existing layout
                string tmp = path + ".tmp";
                using (var w = File.Create(tmp))
                    new XmlSerializer(typeof(MoverConfig)).Serialize(w, this);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("HudElementMover: config save failed " + e.Message);
            }
        }
    }
}
