using System;
using System.IO;

namespace CosmicKitchen
{
    public static class ProgressFile
    {
        public static Diner Load(string path, Func<string,Diner> decode, Action<string> report)
        {
            foreach(string source in new[]{path,path+".bak"})
            {
                if(!File.Exists(source))continue;
                string data=File.ReadAllText(source);
                Diner candidate;
                try
                {
                    candidate=decode(data);
                    if(candidate?.menu==null || candidate.level<1 || candidate.roster==null)
                        throw new InvalidDataException("Incomplete restaurant save");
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
