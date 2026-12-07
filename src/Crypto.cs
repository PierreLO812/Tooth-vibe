// Crypto : chiffrement au repos, gestion de cle, mots de passe.
// AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC), PBKDF2-HMAC-SHA256 (310 000 iterations),
// DPAPI (CurrentUser) pour la cle maitresse + phrase de recuperation admin.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // PBKDF2-HMAC-SHA256 implemente manuellement (Rfc2898DeriveBytes de
    // .NET 4 ne propose que SHA-1). Format de stockage : pbkdf2s$310000$salt$hash.
    // Les anciens hashs "pbkdf2$..." (SHA-1) restent verifies et sont
    // re-haches au login suivant.
    // ------------------------------------------------------------------
    public static class Pbkdf2
    {
        public const int Iterations = 310000;
        public const int SaltLen = 16;
        public const int HashLen = 32;

        public static byte[] Derive(string password, byte[] salt, int iterations, int dkLen)
        {
            if (string.IsNullOrEmpty(password)) throw new ArgumentException("Mot de passe vide.");
            if (salt == null || salt.Length == 0) throw new ArgumentException("Sel vide.");
            if (iterations < 1) throw new ArgumentException("Iterations invalides.");
            using (HMACSHA256 hmac = new HMACSHA256(Encoding.UTF8.GetBytes(password)))
            {
                int hLen = hmac.HashSize / 8;
                int blocks = (dkLen + hLen - 1) / hLen;
                byte[] outBuf = new byte[blocks * hLen];
                byte[] u = new byte[hLen];
                byte[] blockBase = new byte[salt.Length + 4];
                Buffer.BlockCopy(salt, 0, blockBase, 0, salt.Length);
                for (int block = 1; block <= blocks; block++)
                {
                    blockBase[salt.Length] = (byte)(block >> 24);
                    blockBase[salt.Length + 1] = (byte)(block >> 16);
                    blockBase[salt.Length + 2] = (byte)(block >> 8);
                    blockBase[salt.Length + 3] = (byte)block;
                    byte[] t = hmac.ComputeHash(blockBase);
                    Buffer.BlockCopy(t, 0, u, 0, hLen);
                    for (int i = 1; i < iterations; i++)
                    {
                        t = hmac.ComputeHash(t);
                        for (int j = 0; j < hLen; j++) u[j] ^= t[j];
                    }
                    Buffer.BlockCopy(u, 0, outBuf, (block - 1) * hLen, hLen);
                }
                byte[] result = new byte[dkLen];
                Buffer.BlockCopy(outBuf, 0, result, 0, dkLen);
                Array.Clear(outBuf, 0, outBuf.Length);
                return result;
            }
        }

        public static string HashPassword(string password)
        {
            byte[] salt = new byte[SaltLen];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            byte[] hash = Derive(password, salt, Iterations, HashLen);
            return "pbkdf2s$" + Iterations + "$" + Hex(salt) + "$" + Hex(hash);
        }

        // Vérifié un mot de passe. Si le stockage est un ancien format SHA-1
        // et que le mot de passe est bon, upgraded recoit le nouveau hash.
        public static bool CheckPassword(string password, string stored, out string upgraded)
        {
            upgraded = null;
            if (string.IsNullOrEmpty(stored)) return false;
            try
            {
                string[] parts = stored.Split('$');
                if (parts.Length != 4) return false;
                int iterations = int.Parse(parts[1]);
                byte[] salt = UnHex(parts[2]);
                byte[] expected = UnHex(parts[3]);
                byte[] got;
                if (parts[0] == "pbkdf2s")
                {
                    if (iterations < 1) return false;
                    got = Derive(password, salt, iterations, expected.Length);
                }
                else if (parts[0] == "pbkdf2")
                {
                    // ancien format SHA-1 (Rfc2898DeriveBytes)
                    using (var rfc = new Rfc2898DeriveBytes(password, salt, iterations))
                    {
                        got = rfc.GetBytes(expected.Length);
                    }
                }
                else return false;
                bool ok = FixedTimeEquals(got, expected);
                if (ok && parts[0] == "pbkdf2s" && iterations != Iterations)
                {
                    upgraded = HashPassword(password);
                }
                else if (ok && parts[0] == "pbkdf2")
                {
                    upgraded = HashPassword(password);
                }
                return ok;
            }
            catch { return false; }
        }

        public static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        public static byte[] UnHex(string s)
        {
            if (s == null || s.Length % 2 != 0) throw new FormatException("Hex invalide.");
            byte[] r = new byte[s.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return r;
        }
    }

    // ------------------------------------------------------------------
    // Boite chiffrée AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC).
    // Format : "TV1" (3) + version (1) + IV (16) + chiffre + HMAC (32).
    // Le HMAC couvre l'en-tete, l'IV et le chiffre : toute alteration
    // est detectee avant tout decryptage.
    // ------------------------------------------------------------------
    public static class AesBox
    {
        private const int Overhead = 3 + 1 + 16 + 32;
        private static readonly byte[] Magic = new byte[] { (byte)'T', (byte)'V', (byte)'1' };

        public static byte[] Encrypt(byte[] key, byte[] plaintext)
        {
            if (key == null || key.Length != 32) throw new ArgumentException("Cle 32 octets requise.");
            if (plaintext == null) plaintext = new byte[0];
            byte[] iv = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(iv);
            byte[] ct;
            using (var aes = new AesCryptoServiceProvider())
            {
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.Key = key;
                aes.IV = iv;
                using (ICryptoTransform enc = aes.CreateEncryptor())
                    ct = enc.TransformFinalBlock(plaintext, 0, plaintext.Length);
            }
            byte[] boxed = new byte[Overhead + ct.Length];
            Buffer.BlockCopy(Magic, 0, boxed, 0, 3);
            boxed[3] = 1;
            Buffer.BlockCopy(iv, 0, boxed, 4, 16);
            Buffer.BlockCopy(ct, 0, boxed, 20, ct.Length);
            using (HMACSHA256 mac = new HMACSHA256(key))
            {
                byte[] h = mac.ComputeHash(boxed, 0, 20 + ct.Length);
                Buffer.BlockCopy(h, 0, boxed, 20 + ct.Length, 32);
            }
            Array.Clear(ct, 0, ct.Length);
            return boxed;
        }

        public static bool TryDecrypt(byte[] key, byte[] boxed, out byte[] plaintext)
        {
            plaintext = null;
            if (key == null || key.Length != 32) return false;
            if (boxed == null || boxed.Length < Overhead) return false;
            if (boxed[0] != Magic[0] || boxed[1] != Magic[1] || boxed[2] != Magic[2] || boxed[3] != 1) return false;
            int ctLen = boxed.Length - Overhead;
            using (HMACSHA256 mac = new HMACSHA256(key))
            {
                byte[] expected = mac.ComputeHash(boxed, 0, 20 + ctLen);
                if (!Pbkdf2.FixedTimeEquals(expected, Sub(boxed, 20 + ctLen, 32))) return false;
            }
            byte[] iv = Sub(boxed, 4, 16);
            try
            {
                using (var aes = new AesCryptoServiceProvider())
                {
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    aes.Key = key;
                    aes.IV = iv;
                    using (ICryptoTransform dec = aes.CreateDecryptor())
                        plaintext = dec.TransformFinalBlock(boxed, 20, ctLen);
                }
                return true;
            }
            catch { return false; }
        }

        public static byte[] Decrypt(byte[] key, byte[] boxed)
        {
            byte[] plain;
            if (!TryDecrypt(key, boxed, out plain))
                throw new CryptographicException("Données chiffrées invalides ou alterees.");
            return plain;
        }

        private static byte[] Sub(byte[] src, int start, int len)
        {
            byte[] r = new byte[len];
            Buffer.BlockCopy(src, start, r, 0, len);
            return r;
        }
    }

    // ------------------------------------------------------------------
    // Coffre de cle : cle maitresse aléatoire protégée par DPAPI
    // (CurrentUser, compte Windows) ET par une phrase de recuperation
    // admin (PBKDF2-SHA256). Le fichier key.tvk vit dans le dossier de
    // données (local ou NAS) : sur un autre poste, la phrase de
    // recuperation ouvre les données.
    // ------------------------------------------------------------------
    public static class Vault
    {
        public const string KeyFileName = "key.tvk";
        private const int FileMinLen = 5 + 1 + 16 + 4 + 16 + 4 + 4 + 4 + 4 + 4;

        public static byte[] MasterKey;      // 32 octets, en memoire seulement
        public static bool Unlocked;         // une cle est disponible
        public static bool UnlockedWithPassphrase; // true = DPAPI indisponible
        public static string KeyFilePath;

        private static byte[] _entropy;     // entropy DPAPI du cabinet

        public static string KeyPathFor(string dataDir)
        {
            return Path.Combine(dataDir, KeyFileName);
        }

        // Nouveau coffre (première utilisation) : retourne la phrase de
        // recuperation généré, a montrer une seule fois.
        public static string CreateNew(string dataDir)
        {
            byte[] master = new byte[32];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(master);
            string passphrase = GeneratePassphrase();
            WriteKeyFile(dataDir, master, passphrase);
            MasterKey = master;
            Unlocked = true;
            UnlockedWithPassphrase = false;
            return passphrase;
        }

        private static void WriteKeyFile(string dataDir, byte[] master, string passphrase)
        {
            _entropy = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(_entropy);
            byte[] dpapi = ProtectedData.Protect(master, _entropy, DataProtectionScope.CurrentUser);
            byte[] passSalt = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(passSalt);
            byte[] passKey = Pbkdf2.Derive(passphrase, passSalt, Pbkdf2.Iterations, 32);
            byte[] passBlob = AesBox.Encrypt(passKey, master);
            byte[] checkBlob = AesBox.Encrypt(master, Encoding.UTF8.GetBytes("TV-KEY-CHECK"));
            KeyFilePath = KeyPathFor(dataDir);

            using (FileStream fs = new FileStream(KeyFilePath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write(new byte[] { (byte)'T', (byte)'V', (byte)'K', (byte)'E', (byte)'Y' });
                w.Write((byte)1);
                w.Write(_entropy);
                w.Write(dpapi.Length); w.Write(dpapi);
                w.Write(passSalt);
                w.Write(Pbkdf2.Iterations);
                w.Write(passBlob.Length); w.Write(passBlob);
                w.Write(checkBlob.Length); w.Write(checkBlob);
            }
            Array.Clear(passKey, 0, passKey.Length);
        }

        // Essai DPAPI (poste/ compte habituel).
        public static bool UnlockWithDpapi(string dataDir)
        {
            KeyFilePath = KeyPathFor(dataDir);
            if (!File.Exists(KeyFilePath)) return false;
            try
            {
                using (FileStream fs = new FileStream(KeyFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5 || magic[0] != 'T' || magic[1] != 'V' || magic[2] != 'K' || magic[3] != 'E' || magic[4] != 'Y') return false;
                    byte ver = r.ReadByte();
                    if (ver != 1) return false;
                    byte[] entropy = r.ReadBytes(16);
                    int dpapiLen = r.ReadInt32();
                    byte[] dpapi = r.ReadBytes(dpapiLen);
                    byte[] passSalt = r.ReadBytes(16);
                    int passIter = r.ReadInt32();
                    int passBlobLen = r.ReadInt32();
                    byte[] passBlob = r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    byte[] checkBlob = r.ReadBytes(checkBlobLen);
                    if (passBlob.Length != passBlobLen || checkBlob.Length != checkBlobLen) return false;
                    byte[] master = ProtectedData.Unprotect(dpapi, entropy, DataProtectionScope.CurrentUser);
                    if (!MasterCheckOk(master, checkBlob)) { Array.Clear(master, 0, master.Length); return false; }
                    _entropy = entropy;
                    MasterKey = master;
                    Unlocked = true;
                    UnlockedWithPassphrase = false;
                    return true;
                }
            }
            catch { return false; }
        }

        // Phrase de recuperation (autre poste, ou DPAPI indisponible).
        public static bool UnlockWithPassphrase(string dataDir, string passphrase)
        {
            KeyFilePath = KeyPathFor(dataDir);
            if (!File.Exists(KeyFilePath) || string.IsNullOrEmpty(passphrase)) return false;
            try
            {
                using (FileStream fs = new FileStream(KeyFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (BinaryReader r = new BinaryReader(fs))
                {
                    byte[] magic = r.ReadBytes(5);
                    if (magic.Length != 5) return false;
                    byte ver = r.ReadByte();
                    if (ver != 1) return false;
                    byte[] entropy = r.ReadBytes(16);
                    int dpapiLen = r.ReadInt32();
                    byte[] dpapi = r.ReadBytes(dpapiLen);
                    byte[] passSalt = r.ReadBytes(16);
                    int passIter = r.ReadInt32();
                    int passBlobLen = r.ReadInt32();
                    byte[] passBlob = r.ReadBytes(passBlobLen);
                    int checkBlobLen = r.ReadInt32();
                    byte[] checkBlob = r.ReadBytes(checkBlobLen);
                    if (passBlob.Length != passBlobLen || checkBlob.Length != checkBlobLen) return false;
                    byte[] passKey = Pbkdf2.Derive(passphrase, passSalt, passIter, 32);
                    byte[] master;
                    if (!AesBox.TryDecrypt(passKey, passBlob, out master) || !MasterCheckOk(master, checkBlob))
                    {
                        Array.Clear(passKey, 0, passKey.Length);
                        return false;
                    }
                    _entropy = entropy;
                    MasterKey = master;
                    Unlocked = true;
                    UnlockedWithPassphrase = true;
                    // re-protecte la cle pour ce poste (DPAPI local) si possible
                    try
                    {
                        byte[] localDpapi = ProtectedData.Protect(master, entropy, DataProtectionScope.CurrentUser);
                        RewriteDpapiBlob(KeyFilePath, localDpapi);
                    }
                    catch { }
                    return true;
                }
            }
            catch { return false; }
        }

        private static bool MasterCheckOk(byte[] master, byte[] checkBlob)
        {
            byte[] check;
            return AesBox.TryDecrypt(master, checkBlob, out check)
                && check != null && check.Length == 12 && Encoding.UTF8.GetString(check) == "TV-KEY-CHECK";
        }

        private static void RewriteDpapiBlob(string path, byte[] newDpapi)
        {
            byte[] all = File.ReadAllBytes(path);
            // layout : 5 + 1 + 16 + 4 + dpapi ...
            int pos = 5 + 1 + 16;
            int oldLen = BitConverter.ToInt32(all, pos);
            byte[] rebuilt = new byte[all.Length - oldLen + newDpapi.Length];
            Buffer.BlockCopy(all, 0, rebuilt, 0, pos + 4);
            Buffer.BlockCopy(BitConverter.GetBytes(newDpapi.Length), 0, rebuilt, pos, 4);
            Buffer.BlockCopy(newDpapi, 0, rebuilt, pos + 4, newDpapi.Length);
            Buffer.BlockCopy(all, pos + 4 + oldLen, rebuilt, pos + 4 + newDpapi.Length, all.Length - pos - 4 - oldLen);
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, rebuilt);
            File.Replace(tmp, path, null);
        }

        // Changement de phrase de recuperation (paramètres, role admin).
        // Meme regle qu'a la création : 24 caractères minimum (le code
        // généré en fait 24, 120 bits d'entropie).
        public static void ChangeRecoveryPassphrase(string dataDir, string newPassphrase)
        {
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            if (string.IsNullOrEmpty(newPassphrase) || newPassphrase.Replace("-", "").Length < 24)
                throw new Exception("La phrase de recuperation doit contenir au moins 24 caractères (comme le code généré a l'installation).");
            WriteKeyFile(dataDir, (byte[])MasterKey.Clone(), newPassphrase);
            UnlockedWithPassphrase = false;
        }

        // Code de recuperation a haute entropie : 15 octets aleatoires
        // (120 bits) encodes en base32 lisible (alphabet Crockford, sans
        // caractères ambigus I L O U), en 6 groupes de 4 separes par des
        // tirets. Exemple : 7X4K-M2PQ-A9ZR-3WDH-V6JT-E0B5
        public static string GeneratePassphrase()
        {
            const string alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
            byte[] rnd = new byte[15];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(rnd);
            StringBuilder sb = new StringBuilder();
            int bitBuf = 0, bitCount = 0;
            foreach (byte b in rnd)
            {
                bitBuf = (bitBuf << 8) | b;
                bitCount += 8;
                while (bitCount >= 5)
                {
                    sb.Append(alphabet[(bitBuf >> (bitCount - 5)) & 0x1F]);
                    bitCount -= 5;
                }
            }
            if (bitCount > 0) sb.Append(alphabet[(bitBuf << (5 - bitCount)) & 0x1F]);
            string code = sb.ToString();   // 24 caractères = 120 bits
            StringBuilder grouped = new StringBuilder();
            for (int i = 0; i < code.Length; i++)
            {
                if (i > 0 && i % 4 == 0) grouped.Append('-');
                grouped.Append(code[i]);
            }
            return grouped.ToString();
        }

        // Petit coffre pour secrets applicatifs (cle IA, accès fournisseurs) :
        // chiffre avec la cle maitresse, stockable en base64 dans les données.
        public static string EncryptString(string plain)
        {
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            return Convert.ToBase64String(AesBox.Encrypt(MasterKey, Encoding.UTF8.GetBytes(plain ?? "")));
        }

        public static string DecryptString(string blob)
        {
            if (string.IsNullOrEmpty(blob)) return "";
            if (!Unlocked || MasterKey == null) throw new InvalidOperationException("Coffre ferme.");
            byte[] plain;
            if (!AesBox.TryDecrypt(MasterKey, Convert.FromBase64String(blob), out plain)) return "";
            return Encoding.UTF8.GetString(plain);
        }
    }
}
