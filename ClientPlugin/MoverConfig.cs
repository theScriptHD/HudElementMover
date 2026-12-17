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
        // Default OemPipe = the backslash / pipe key on US layouts, the "^" key on German layouts.
        // Pick a key without a game binding: F1-F12 are all taken by the game.
        public string Hotkey = "OemPipe";

        public List<ElementSetting> Elements = new List<ElementSetting>();

        [XmlIgnore] private MyKeys? hotkeyParsed;
        [XmlIgnore] public MyKeys HotkeyKey
        {
            get
            {
                if (hotkeyParsed == null)
                {
                    MyKeys k;
                    hotkeyParsed = Enum.TryParse(Hotkey, true, out k) && k != MyKeys.None ? k : MyKeys.OemPipe;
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

        public static MoverConfig Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    using (var r = File.OpenRead(FilePath))
                        return (MoverConfig)new XmlSerializer(typeof(MoverConfig)).Deserialize(r) ?? new MoverConfig();
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("HudElementMover: config load failed " + e.Message);
            }
            return new MoverConfig();
        }

        public void Save()
        {
            try
            {
                Elements.RemoveAll(e => e == null || (e.X == 0 && e.Y == 0 && !e.Hidden));
                lookup = null;
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var w = File.Create(FilePath))
                    new XmlSerializer(typeof(MoverConfig)).Serialize(w, this);
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("HudElementMover: config save failed " + e.Message);
            }
        }
    }
}
