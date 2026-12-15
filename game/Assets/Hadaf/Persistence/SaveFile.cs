using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hadaf.Sim.Data;

namespace Hadaf.Persistence
{
    public enum SaveSource { None, Main, Backup }

    /// What a file held. Body is null when neither the file nor its backup could be used; Error then says why the file
    /// was refused (null when there was no file at all). With Source Backup, Error says what was wrong with the file.
    public sealed class SaveData
    {
        public SaveSource Source; public int Version; public string Body, Error;
    }

    /// One saved document (TDD §8): {"format", "version", "sha256", "body"}, where the checksum is of the body's text.
    /// It is written under a temporary name and then put in place in one step; the file before it stays as .bak, so a
    /// crash or a damaged file costs one save at most.
    public static class SaveFile
    {
        const string BodyMark = ",\"body\":";

        public static string Pack(string format, int version, string body) =>
            "{\"format\":\"" + format + "\",\"version\":" + version + ",\"sha256\":\"" + Hash(body) + "\"" + BodyMark + body + "}\n";

        public static void Write(string path, string format, int version, string body)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string tmp = path + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(Pack(format, version, body));
                f.Write(bytes, 0, bytes.Length);
                f.Flush(true);                              // on the disk before it takes the place of the old one
            }
            if (!File.Exists(path)) File.Move(tmp, path);
            else if (Unpack(File.ReadAllText(path), format, out _, out _) != null) { File.Delete(path); File.Move(tmp, path); }   // never put a damaged file over a good backup
            else File.Replace(tmp, path, path + ".bak");
        }

        public static SaveData Read(string path, string format)
        {
            string error = null;
            foreach (bool backup in new[] { false, true })
            {
                string p = backup ? path + ".bak" : path, why;
                if (!File.Exists(p)) { if (!backup && File.Exists(path + ".bak")) error = "missing"; continue; }
                int version = 0; string body = null;
                try { why = Unpack(File.ReadAllText(p), format, out version, out body); } catch (IOException e) { why = e.Message; } catch (UnauthorizedAccessException e) { why = e.Message; }
                if (why == null) return new SaveData { Source = backup ? SaveSource.Backup : SaveSource.Main, Version = version, Body = body, Error = error };
                error = error == null ? why : error + "; backup: " + why;
            }
            return new SaveData { Error = error };
        }

        /// Null when the text is a whole, unchanged document of this format; else what is wrong with it.
        static string Unpack(string text, string format, out int version, out string body)
        {
            version = 0; body = null;
            text = text.TrimEnd();
            int at = text.IndexOf(BodyMark, StringComparison.Ordinal);
            if (at < 0 || !text.EndsWith("}", StringComparison.Ordinal)) return "truncated";
            try
            {
                var head = MiniJson.Parse(text.Substring(0, at) + "}");
                if (JsonRead.S(head, "format") != format) return "another format";
                version = JsonRead.I(head, "version");
                string b = text.Substring(at + BodyMark.Length, text.Length - at - BodyMark.Length - 1);
                if (JsonRead.S(head, "sha256") != Hash(b)) return "wrong checksum";
                body = b;
                return null;
            }
            catch (Exception) { return "unreadable"; }
        }

        static string Hash(string body)
        {
            using (var sha = SHA256.Create())
            {
                var sb = new StringBuilder(64);
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(body))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
