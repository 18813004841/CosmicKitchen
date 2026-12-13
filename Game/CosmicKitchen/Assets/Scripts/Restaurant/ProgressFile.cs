using System;
using System.IO;

namespace CosmicKitchen
{
    // Both runtimes keep their own serializer and save location.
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
                    if(candidate?.lift==null || candidate.menu==null || candidate.stock==null ||
                        candidate.level<1 || candidate.staff==null || candidate.guests==null)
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
                if(!data.Contains("\"upstairsSales\"") && !File.Exists(path+".before-upgrade"))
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
