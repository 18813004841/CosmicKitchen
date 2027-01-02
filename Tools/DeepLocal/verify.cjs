const fs=require("fs"),crypto=require("crypto")
const mod=new WebAssembly.Module(fs.readFileSync("check.wasm"))
const fail=()=>{throw Error("unexpected WASM import")}
const {memory,malloc,free,WebPDecodeRGBAInto}=new WebAssembly.Instance(mod,{
 wasi_snapshot_preview1:{fd_close:fail,fd_seek:fail,fd_write:fail,proc_exit:fail},env:{__assert_fail:fail,emscripten_resize_heap:fail,emscripten_memcpy_big(d,s,n){new Uint8Array(memory.buffer).copyWithin(d,s,s+n);return d}}
}).exports
const hashes={}
for(const {key,method,size:[w,h]} of JSON.parse(fs.readFileSync("report.json")).files){
 if(method!=="webp-exact")continue
 const data=fs.readFileSync("Game/Assets/Art/Resources/"+key+".bytes")
 const p=malloc(data.length),n=w*h*4,q=malloc(n)
 if(!p||!q)throw Error(key)
 new Uint8Array(memory.buffer,p,data.length).set(data)
 if(WebPDecodeRGBAInto(p,data.length,q,n,w*4)!==q)throw Error(key)
 hashes[key]=crypto.createHash("sha256").update(new Uint8Array(memory.buffer,q,n)).digest("hex")
 free(q);free(p)
}
fs.writeFileSync("decoded.json", JSON.stringify(hashes,null,2))

