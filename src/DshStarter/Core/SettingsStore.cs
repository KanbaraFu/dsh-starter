using System;
using System.IO;
using System.Text;

namespace DshStarter.Core
{
    public sealed class SettingsStore
    {
        private readonly string _filePath;

        public SettingsStore(string filePath)
        {
            _filePath = filePath;
        }

        public string FilePath
        {
            get { return _filePath; }
        }

        public AppSettings Load(out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(_filePath)) return new AppSettings();
                string json = File.ReadAllText(_filePath, Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return new AppSettings();
                AppSettings settings = JsonCompat.Deserialize<AppSettings>(json);
                return settings ?? new AppSettings();
            }
            catch (Exception ex)
            {
                error = "读取设置失败，已使用默认设置: " + ex.Message;
                return new AppSettings();
            }
        }

        public void Save(AppSettings settings)
        {
            if (settings == null) throw new ArgumentNullException("settings");
            string directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string json = JsonCompat.Serialize(settings, true);
            File.WriteAllText(_filePath, json, new UTF8Encoding(false));
        }
    }
}
