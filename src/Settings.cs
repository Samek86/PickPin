using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace PickPin
{
    public enum ThemeMode { Auto, Light, Dark }

    public class Settings
    {
        public string Theme { get; set; } = "Auto"; // Auto / Light / Dark
        public bool ShowBorder { get; set; } = true;
        public bool Sound { get; set; } = true;
        public bool Toast { get; set; } = true;
        public bool AutoStart { get; set; } = false;
        /// <summary>タスクスケジューラ経由で管理者権限で自動開始する。</summary>
        public bool ElevatedAutoStart { get; set; } = false;
        public bool StartInTray { get; set; } = false;
        public List<string> AutoPinProcesses { get; set; } = new List<string>();
        public List<string> ExcludeProcesses { get; set; } = new List<string>();

        [ScriptIgnore]
        public ThemeMode ThemeModeValue
        {
            get
            {
                ThemeMode m;
                return Enum.TryParse(Theme, out m) ? m : ThemeMode.Auto;
            }
        }

        private static string Dir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "PickPin");
            }
        }

        private static string FilePath { get { return Path.Combine(Dir, "settings.json"); } }

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = File.ReadAllText(FilePath);
                    var s = new JavaScriptSerializer().Deserialize<Settings>(json);
                    if (s != null)
                    {
                        if (s.AutoPinProcesses == null) s.AutoPinProcesses = new List<string>();
                        if (s.ExcludeProcesses == null) s.ExcludeProcesses = new List<string>();
                        return s;
                    }
                }
            }
            catch { }
            return new Settings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var json = new JavaScriptSerializer().Serialize(this);
                File.WriteAllText(FilePath, json);
            }
            catch { }
        }

        public bool IsAutoPin(string processName)
        {
            return Contains(AutoPinProcesses, processName);
        }

        public bool IsExcluded(string processName)
        {
            return Contains(ExcludeProcesses, processName);
        }

        private static bool Contains(List<string> list, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (var s in list)
                if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public bool AddAutoPin(string processName)
        {
            if (string.IsNullOrEmpty(processName) || IsAutoPin(processName)) return false;
            AutoPinProcesses.Add(processName);
            Save();
            return true;
        }

        public bool AddExclude(string processName)
        {
            if (string.IsNullOrEmpty(processName) || IsExcluded(processName)) return false;
            ExcludeProcesses.Add(processName);
            Save();
            return true;
        }

        /// <summary>自動起動をレジストリ Run キーへ反映する。
        /// 管理者自動開始(タスクスケジューラ)が有効な間はそちらが優先で、
        /// Run キーは消して二重起動を防ぐ。無効に戻したら通常の
        /// 自動開始設定どおりに Run キーを復元する。</summary>
        public void ApplyAutoStart()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (AutoStart && !ElevatedAutoStart)
                    {
                        string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue("PickPin", "\"" + exe + "\" --tray");
                    }
                    else
                    {
                        key.DeleteValue("PickPin", false);
                    }
                }
            }
            catch { }
        }
    }
}
