// Sauvegardes chiffrees : quotidienne + a la fermeture, rotation 7 jours /
// 4 semaines / 12 mois, restauration verifiee en un clic. Les archives sont
// chiffrees avec la cle maitresse du coffre.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace ToothVibe
{
    public class BackupInfo
    {
        public string Path = "";
        public string Kind = "";
        public DateTime Date = DateTime.MinValue;
        public long Size = 0;
    }

    public static class BackupEngine
    {
        public const string Ext = ".tvbak";

        public static string TargetFolder()
        {
            string f = Store.Data.Settings.BackupFolder;
            if (string.IsNullOrEmpty(f)) f = Store.BackupDir;
            return f;
        }

        // Cree une sauvegarde chiffree et retourne son chemin.
        public static string CreateBackup(string folder, string kind)
        {
            if (Store.ReadOnlyMode) throw new Exception("Mode lecture seule : sauvegarde impossible.");
            Directory.CreateDirectory(folder);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string name = kind + "-" + stamp + Ext;
            string path = Path.Combine(folder, name);
            int dup = 2;
            while (File.Exists(path))
            {
                path = Path.Combine(folder, kind + "-" + stamp + "-" + dup + Ext);
                dup++;
            }

            MemoryStream plain = new MemoryStream();
            using (BinaryWriter w = new BinaryWriter(plain))
            {
                w.Write(new byte[] { (byte)'T', (byte)'V', (byte)'A', (byte)'R', (byte)'C', (byte)'H', (byte)'1' });
                int count = 1 + (Store.Data.Files != null ? Store.Data.Files.Count : 0);
                w.Write(count);
                WriteEntry(w, "data", File.ReadAllBytes(Store.ContainerPath));
                foreach (ToothVibe.PFile f in Store.Data.Files)
                {
                    string fp = Store.FilePath(f);
                    if (File.Exists(fp)) WriteEntry(w, "files/" + f.StorageKey, File.ReadAllBytes(fp));
                }
            }
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, plain.ToArray());
            Store.AtomicWrite(path, boxed);
            return path;
        }

        private static void WriteEntry(BinaryWriter w, string name, byte[] data)
        {
            byte[] nameBytes = Encoding.UTF8.GetBytes(name);
            w.Write((ushort)nameBytes.Length);
            w.Write(nameBytes);
            w.Write(data.Length);
            w.Write(data);
        }

        public static void Rotate(string folder)
        {
            if (!Directory.Exists(folder)) return;
            RotateKind(folder, "daily", 7);
            RotateKind(folder, "weekly", 4);
            RotateKind(folder, "monthly", 12);
        }

        private static void RotateKind(string folder, string kind, int keep)
        {
            List<string> files = Directory.GetFiles(folder, kind + "-*" + Ext).OrderByDescending(f => f).ToList();
            for (int i = keep; i < files.Count; i++)
            {
                try { File.Delete(files[i]); } catch { }
            }
        }

        public static List<BackupInfo> ListBackups(string folder)
        {
            List<BackupInfo> list = new List<BackupInfo>();
            if (!Directory.Exists(folder)) return list;
            foreach (string path in Directory.GetFiles(folder, "*" + Ext).OrderByDescending(f => f))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                BackupInfo b = new BackupInfo();
                b.Path = path;
                b.Kind = name.Contains("-") ? name.Substring(0, name.IndexOf('-')) : "manuel";
                b.Size = new FileInfo(path).Length;
                try { b.Date = DateTime.ParseExact(name.Substring(name.LastIndexOf('-') + 1), "yyyyMMdd-HHmmss", null); }
                catch { b.Date = File.GetLastWriteTime(path); }
                list.Add(b);
            }
            return list;
        }

        // Sauvegarde de securite pre-restauration, puis restauration verifiee.
        public static void Restore(string backupPath)
        {
            byte[] boxed = File.ReadAllBytes(backupPath);
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("Cette sauvegarde ne peut pas etre ouverte (cle inconnue ou archive alteree).");
            Dictionary<string, byte[]> entries = ReadArchive(plain);

            // verification d'integrite avant tout remplacement
            if (!entries.ContainsKey("data")) throw new Exception("Archive de sauvegarde incomplete.");
            byte[] containerBytes = entries["data"];
            byte[] check;
            if (!AesBox.TryDecrypt(Vault.MasterKey, containerBytes, out check))
                throw new Exception("La verification d'integrite de la sauvegarde a echoue.");

            // securite : snapshot de l'etat actuel
            try { CreateBackup(TargetFolder(), "manual"); } catch { }

            // remplacement atomique du conteneur
            Store.AtomicWrite(Store.ContainerPath, containerBytes);
            Directory.CreateDirectory(Store.FilesDir);
            foreach (KeyValuePair<string, byte[]> kv in entries)
            {
                if (!kv.Key.StartsWith("files/")) continue;
                Store.AtomicWrite(Path.Combine(Store.FilesDir, kv.Key.Substring(6)), kv.Value);
            }
            Store.SweepOrphanFiles();
        }

        private static Dictionary<string, byte[]> ReadArchive(byte[] plain)
        {
            Dictionary<string, byte[]> entries = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (BinaryReader r = new BinaryReader(new MemoryStream(plain)))
            {
                byte[] magic = r.ReadBytes(7);
                if (magic.Length != 7 || magic[0] != 'T' || magic[1] != 'V' || magic[2] != 'A' || magic[3] != 'R' || magic[4] != 'C' || magic[5] != 'H' || magic[6] != '1')
                    throw new Exception("Format d'archive inconnu.");
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    ushort nameLen = r.ReadUInt16();
                    string name = Encoding.UTF8.GetString(r.ReadBytes(nameLen));
                    int len = r.ReadInt32();
                    entries[name] = r.ReadBytes(len);
                }
            }
            return entries;
        }

        // Sauvegarde quotidienne (une seule par jour, appelee au demarrage).
        public static void MaybeDaily()
        {
            try
            {
                if (Store.ReadOnlyMode || !Vault.Unlocked) return;
                string today = DateTime.Now.ToString("yyyy-MM-dd");
                if (Store.Data.Settings.LastDailyBackup == today) return;
                string folder = TargetFolder();
                CreateBackup(folder, "daily");
                Rotate(folder);
                Store.Data.Settings.LastDailyBackup = today;
                Store.Save();
            }
            catch { }
        }

        public static void OnExit()
        {
            try
            {
                if (!Store.Data.Settings.BackupOnExit) return;
                if (Store.ReadOnlyMode || !Vault.Unlocked) return;
                MaybeDaily();
            }
            catch { }
        }
    }
}
