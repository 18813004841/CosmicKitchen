# Run the actual player-side cache routine against in-memory WeChat and HTTP adapters.
param([Parameter(Mandatory)][string]$Stage,[string]$BaselineZip)
$ErrorActionPreference='Stop'
$src=Get-Content -Raw -LiteralPath "$PSScriptRoot/CdnArt.cs.txt"
$stubs=@"
namespace UnityEngine {
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(int t) {} }
    public static class Input { public static bool GetMouseButtonDown(int n)=>true; public static int touchCount=>1; }
    public static class Debug {
        public static void Log(string msg)=>Console.WriteLine(msg);
        public static void LogWarning(string msg)=>Console.WriteLine(msg);
    }
    public static class JsonUtility {
        public static T FromJson<T>(string s)=>System.Text.Json.JsonSerializer.Deserialize<T>(s,
            new System.Text.Json.JsonSerializerOptions { IncludeFields=true });
    }
}
namespace WeChatWASM {
    public class WX {
        public static WX env=new WX();
        public static WX GetFileSystemManager()=>env;
        public string USER_DATA_PATH="mock";
        public Dictionary<string,byte[]> store=new Dictionary<string,byte[]>();
        public bool full;
        public string AccessSync(string path)=>store.ContainsKey(path)?"access:ok":"fail";
        public string ReadFileSync(string path,string encoding)=>System.IO.File.ReadAllText(path);
        public byte[] ReadFileSync(string path)=>store[path];
        public void WriteFileSync(string path,byte[] data,string enc){if(!full)store[path]=data;}
    }
}
namespace UnityEngine.Networking {
    public class UnityWebRequest : IDisposable {
        public static int requests;
        public static long transferred;
        public static bool corrupt;
        public enum Result {Success}
        public Result result=>Result.Success;
        public string error=>"mock";
        public byte[] data;
        public int timeout;
        public float downloadProgress=>1;
        public bool isDone=>true;
        public UnityWebRequest SendWebRequest()=>this;
        public UnityWebRequest downloadHandler=>this;
        public static UnityWebRequest Get(string url){
            requests++;
            byte[] b=System.IO.File.ReadAllBytes("art/"+System.IO.Path.GetFileName(url));
            transferred+=b.Length;
            if(corrupt){b[0]^=1;corrupt=false;}
            return new UnityWebRequest {data=b};
        }
        public void Dispose(){}
    }
}
public static class Probe {
    public static void Run(int expected,string[] keys=null){
        UnityWebRequest.requests=0;
        UnityWebRequest.transferred=0;
        var task=CdnArt.Prepare(keys);
        int frames=0;
        while(task.MoveNext())if(++frames>200)throw new Exception("unbounded retries");
        if(UnityWebRequest.requests!=expected)throw new Exception("expected "+expected+", got "+UnityWebRequest.requests);
    }
    public static void Test(int count){
        Run(count);
        Run(0);
        var fs=WX.env;
        var keys=new List<string>(fs.store.Keys);
        fs.store[keys[0]][1]^=1;
        Run(1);
        fs.store.Remove(keys[1]);
        UnityWebRequest.corrupt=true;
        Run(2);
        fs.store.Remove(keys[2]);
        fs.full=true;
        Run(1);
        Run(0);
        if(CdnArt.Load("ShelterLoading")!=null) throw new Exception("local fallback");
        Console.WriteLine("CDN cache checks passed");
    }
}
"@
$old=[Environment]::CurrentDirectory
try {
    [Environment]::CurrentDirectory=(Resolve-Path $Stage).Path
    Add-Type -TypeDefinition ("#pragma warning disable 0649`n"+$src+"`n"+$stubs) -ReferencedAssemblies System.Text.Json,System.Collections,System.Console,System.Security.Cryptography
    $files=(Get-Content "$Stage/ps-art.json" -Raw|ConvertFrom-Json).files
    if($BaselineZip){
        $archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $BaselineZip).Path)
        try {
            $reader=[IO.StreamReader]::new($archive.GetEntry('minigame/ps-art.json').Open())
            try {$previous=($reader.ReadToEnd()|ConvertFrom-Json).files} finally {$reader.Dispose()}
            $bySlot=@{}
            foreach($item in $previous){
                $bySlot[$item.slot]=$item.hash
                $entry=$archive.GetEntry("wxgame/PatternSanctuary/art/$($item.hash).bin")
                $stream=$entry.Open()
                $buffer=[System.IO.MemoryStream]::new()
                try {
                    $stream.CopyTo($buffer)
                    [WeChatWASM.WX]::env.store["mock/ps-art-$($item.slot)"]=$buffer.ToArray()
                } finally {$stream.Dispose();$buffer.Dispose()}
            }
            foreach($phase in 'startup','remaining'){
                $batch=@($files|Where-Object {($_.phase -in 'home','window') -eq ($phase -eq 'startup')})
                $missing=@($batch|Where-Object {$bySlot[$_.slot] -ne $_.hash})
                [Probe]::Run($missing.Count,[string[]]$batch.key)
                $bytes=[UnityEngine.Networking.UnityWebRequest]::transferred
                if($bytes -ne [long]($missing|Measure-Object bytes -Sum).Sum){throw 'Transfer size mismatch'}
                Write-Host "$phase $($missing.Count) AB downloads, $bytes bytes"
            }
            [Probe]::Run(0)
            [WeChatWASM.WX]::env.store.Clear()
        } finally {$archive.Dispose()}
    }
    [Probe]::Test($files.Count)
} finally {[Environment]::CurrentDirectory=$old}
