using System.IO;

namespace PublicSkirmish
{
    /// <summary>
    /// v4.0.0 öncesinde modülün adı FlorenceSkirmishTR idi. Eski klasördeki ayarlar ve oyuncu
    /// istatistikleri ilk açılışta yeni klasöre KOPYALANIR; eski dosyalar silinmez, var olan
    /// yeni dosyaların üzerine yazılmaz.
    /// </summary>
    public static class LegacyData
    {
        public const string OldModuleId = "FlorenceSkirmishTR";

        /// <returns>Kopyalanan bir şey olduysa true.</returns>
        public static bool Import(string moduleRoot)
        {
            var oldRoot = Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(moduleRoot))) ?? "", OldModuleId);
            if (!Directory.Exists(oldRoot)) return false;
            var imported = false;

            var oldData = Path.Combine(oldRoot, "Data");
            var newData = Path.Combine(moduleRoot, "Data");
            if (Directory.Exists(oldData) && !Directory.Exists(newData))
            {
                // Önce geçici klasöre: yarıda kesilirse sonraki açılış baştan dener.
                var temp = newData + ".import";
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
                CopyFolder(oldData, temp);
                Directory.Move(temp, newData);
                imported = true;
            }

            var oldConfig = Path.Combine(oldRoot, "fsk_config.json");
            var newConfig = Path.Combine(moduleRoot, "fsk_config.json");
            if (File.Exists(oldConfig) && !File.Exists(newConfig))
            {
                File.Copy(oldConfig, newConfig);
                imported = true;
            }
            return imported;
        }

        private static void CopyFolder(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from))
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            foreach (var folder in Directory.GetDirectories(from))
                CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }
}
