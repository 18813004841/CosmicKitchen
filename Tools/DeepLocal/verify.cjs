const fs=require("fs"),crypto=require("crypto"),path=require("path")
const preview=process.argv[2]==="--preview"
const cache="../../Library/LosslessPreview"
const expected=preview?JSON.parse(fs.readFileSync("decoded.json")):{}
const settings=new Map()
const entries=[]
if(preview){
 const source=fs.readFileSync("Game/Assets/Scripts/ReleaseArt.cs","utf8")
 for(const [,key,args] of source.matchAll(/case "([^"]+)": return Decode\(path, ([\d, -]+)\);/g))
  settings.set(key,args.split(",").map(Number))
}
const mod=new WebAssembly.Module(fs.readFileSync("check.wasm"))
const fail=()=>{throw Error("unexpected WASM import")}
const {memory,malloc,free,WebPDecodeRGBAInto}=new WebAssembly.Instance(mod,{
 wasi_snapshot_preview1:{fd_close:fail,fd_seek:fail,fd_write:fail,proc_exit:fail},env:{__assert_fail:fail,emscripten_resize_heap:fail,emscripten_memcpy_big(d,s,n){new Uint8Array(memory.buffer).copyWithin(d,s,s+n);return d}}
}).exports
const hashes={}
for(const {key,method,size:[w,h],sha256,source} of JSON.parse(fs.readFileSync("report.json")).files){
 if(method!=="webp-exact" && (!preview || method==="native"))continue
 if(!/^[\w/-]+$/.test(key) || key.startsWith("/"))throw Error(key)
 const data=fs.readFileSync("Game/Assets/Art/Resources/"+key+".bytes")
 const target=path.join(cache,key+".bin")
 if(preview){
  const [mip,filter,u,v,aniso,width,height]=settings.get(key)
  const webp=method==="webp-exact"
  if(webp && (width!==w || height!==h))throw Error(key)
  const original=source?"Resources/"+source:"Home/"+path.basename(key)+".png"
  const local=fs.readFileSync("../../Assets/Art/"+original)
  if(sha256 ? crypto.createHash("sha256").update(local).digest("hex")!==sha256 :
     !local.equals(fs.readFileSync("Game/Assets/Art/"+original)))throw Error("Source changed: "+key)
  entries.push({key,w,h,mip,filter,u,v,aniso,webp})
  fs.mkdirSync(path.dirname(target),{recursive:true})
  if(!webp){
   if(!local.equals(data))throw Error(key)
   fs.writeFileSync(target,data)
   continue
  }
 }
 const p=malloc(data.length),n=w*h*4,q=malloc(n)
 if(!p||!q)throw Error(key)
 new Uint8Array(memory.buffer,p,data.length).set(data)
 if(WebPDecodeRGBAInto(p,data.length,q,n,w*4)!==q)throw Error(key)
 hashes[key]=crypto.createHash("sha256").update(new Uint8Array(memory.buffer,q,n)).digest("hex")
 if(preview){
  if(hashes[key]!==expected[key])throw Error("Decode mismatch: "+key)
  fs.writeFileSync(target,new Uint8Array(memory.buffer,q,n))
 }
 free(q);free(p)
}
if(preview){
 if(!entries.length || entries.length!==settings.size)throw Error("Incomplete preview")
 fs.writeFileSync(path.join(cache,"index.json"),JSON.stringify({entries}))
}else fs.writeFileSync("decoded.json", JSON.stringify(hashes,null,2))

