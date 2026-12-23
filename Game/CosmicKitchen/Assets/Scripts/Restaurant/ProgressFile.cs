using System;
using System.IO;

namespace CosmicKitchen
{
    internal sealed class WeChatProgress
    {
        const string Key = "ck.orbit-v2";
        readonly Func<string,string> get;
        readonly Func<string,string,int> put;
        string previous;

        internal WeChatProgress(Func<string,string> get, Func<string,string,int> put)
        {
            this.get = get;
            this.put = put;
        }

        internal Diner Load(string legacyPath, Func<string,Diner> decode, Action<string> report)
        {
            bool damaged = false;
            foreach (string key in new[] { Key, Key + ".bak" })
            {
                string data = get(key);
                if (data == null) throw new IOException("Cannot read " + key);
                if (data.Length == 0) continue;
                try
                {
                    var candidate = ProgressFile.Decode(data, decode);
                    // Only rotate a verified primary. Keep a recovered backup intact.
                    if (key == Key) previous = data;
                    return candidate;
                }
                catch (Exception error)
                {
                    damaged = true;
                    report?.Invoke(key + ": " + error.Message);
                }
            }
            if (damaged) throw new InvalidDataException("No valid WeChat save");
            return ProgressFile.Load(legacyPath, decode, report);
        }

        internal void Write(string data)
        {
            if (data == previous) return;
            if (previous != null && put(Key + ".bak", previous) != 1)
                throw new IOException("Cannot back up WeChat save");
            if (put(Key, data) != 1) throw new IOException("Cannot write WeChat save");
            previous = data;
        }
    }

    public static class ProgressFile
    {
        internal static Diner Decode(string data, Func<string,Diner> decode)
        {
            var candidate = decode(data);
            if(candidate?.menu==null || candidate.roster==null)
                throw new InvalidDataException("Incomplete restaurant save");
            return candidate;
        }

        public static Diner Load(string path, Func<string,Diner> decode, Action<string> report)
        {
            foreach(string source in new[]{path,path+".bak"})
            {
                if(!File.Exists(source))continue;
                string data=File.ReadAllText(source);
                Diner candidate;
                try
                {
                    candidate=Decode(data,decode);
                }
                catch(Exception error)
                {
                    report?.Invoke(error.Message);
                    // Never rotate a damaged primary over a healthy fallback.
                    string damaged=source+".damaged-"+Guid.NewGuid().ToString("N");
                    File.Move(source,damaged);
                    continue;
                }
                if(data.Contains("\"lift\"") && !File.Exists(path+".before-upgrade"))
                    File.Copy(source,path+".before-upgrade");
                return candidate;
            }
            return null;
        }

        public static void Write(string path,string data)
        {
            File.WriteAllText(path+".tmp",data);
            if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");
            else File.Move(path+".tmp",path);
        }
    }
}
