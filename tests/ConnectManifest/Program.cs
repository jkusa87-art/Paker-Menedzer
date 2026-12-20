using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Paker.Assistant.Connect;
int checks = 0;
void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
using var key=RSA.Create(2048);
using var wrong=RSA.Create(2048);
using var publicKey=RSA.Create();
publicKey.ImportSubjectPublicKeyInfo(key.ExportSubjectPublicKeyInfo(),out _);
var now=DateTimeOffset.FromUnixTimeSeconds(1800000000);
var data=Encoding.UTF8.GetBytes("synthetic peer, not an installed executable");
var digest=Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
var fields=new Dictionary<string,object> { ["schema"]=1,["appId"]="cleaner-pro",["platform"]="windows",["version"]="1.2.3",["protocol"]=1,["artifactSha256"]=digest,["artifactBytes"]=data.Length,["issuedAt"]=now.ToUnixTimeSeconds()-1,["expiresAt"]=now.ToUnixTimeSeconds()+3600 };
byte[] Build(string? field=null,object? value=null){var copy=new Dictionary<string,object>(fields);if(field!=null)copy[field]=value!;return JsonSerializer.SerializeToUtf8Bytes(copy);}
byte[] Sign(byte[] b)=>key.SignData(b,HashAlgorithmName.SHA256,RSASignaturePadding.Pss);
bool Verify(byte[] b,byte[]? sig=null,RSA? k=null,byte[]? artifact=null,string app="cleaner-pro",string ver="1.2.3",DateTimeOffset? t=null) {
 using var s=new MemoryStream(artifact??data);return ConnectManifest.Verify(b,sig??Sign(b),k??publicKey,app,ver,s,t??now);
}
var manifest=Build();
Check(Verify(manifest),"valid test publisher and bytes");
Check(!Verify(manifest,k:wrong),"wrong key");
Check(!Verify(manifest,sig:new byte[256]),"invalid signature");
Check(!Verify(Build("version","1.2.4"),sig:Sign(manifest)),"tampered signed metadata");
Check(!Verify(manifest,artifact:data.Concat(new byte[]{1}).ToArray()),"size mismatch");
Check(!Verify(manifest,artifact:Enumerable.Repeat((byte)0,data.Length).ToArray()),"same size substitution");
Check(!Verify(manifest,app:"security"),"wrong application");
Check(!Verify(manifest,app:"unknown"),"unknown application");
Check(!Verify(manifest,ver:"1.2.4"),"wrong version");
Check(!Verify(manifest,t:now.AddHours(1)),"expired");
foreach(var p in new (string,object)[]{("schema",2),("protocol",2),("platform","android"),("artifactBytes",-1),("artifactBytes",600000000),("artifactSha256","abc"),("issuedAt",now.ToUnixTimeSeconds()+1),("expiresAt",now.ToUnixTimeSeconds()+31*86400),("path","C:/test.exe"),("appId","other"),("version","1.2.3-alpha"),("issuedAt","not a number")})
 Check(!Verify(Build(p.Item1,p.Item2)),p.Item1);
var duplicate=Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(manifest)[..^1]+",\"schema\":1}");
Check(!Verify(duplicate),"duplicate key");
Check(!Verify(Encoding.UTF8.GetBytes("{}")),"missing fields");
Check(!Verify(new byte[4097]),"oversized");
using(var s=new MemoryStream(data)){s.Position=1;Check(!ConnectManifest.Verify(manifest,Sign(manifest),publicKey,"cleaner-pro","1.2.3",s,now),"nonzero stream position");}
Console.WriteLine($"PASS: {checks} signed manifest proof checks (ephemeral test key only)");
