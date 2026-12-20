using System.Reflection;
using PakerMenedzer;

var type=typeof(MainForm).GetNestedType("Row",BindingFlags.NonPublic)!;
var row=Activator.CreateInstance(type,nonPublic:true)!;
const string exe="PakerRepairFixture.exe";
type.GetField("App")!.SetValue(row,new AppEntry{Exe=exe});
var probe=typeof(MainForm).GetMethod("ProbeRegisteredExe",BindingFlags.Static|BindingFlags.NonPublic)!;
bool? Probe(string? path)=>(bool?)probe.Invoke(null,new object?[]{row,new Installed(new Version(1,0),path,null)});
int count=0;
void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);Console.WriteLine("PASS: "+label);count++;}
var root=Path.Combine(Path.GetTempPath(),"paker-repair-qa-"+Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try {
  var file=Path.Combine(root,exe);
  File.WriteAllText(file,"fixture only; never executed");
  Check(Probe(file)==true,"registered EXE attributes detected");
  Check(Probe(root)==true,"registered install directory resolves EXE");
  Check(Probe(Path.Combine(root,"other.exe"))==null,"wrong executable name unknown");
  Check(Probe(exe)==null,"relative path rejected");
  Check(Probe(@"\\invalid.example\share\"+exe)==null,"network path rejected without access");
  Check(Probe(file+":stream")==null,"alternate data stream rejected");
  Check(Probe(Path.Combine(root,"..",exe))==null,"parent traversal rejected");
  Check(Probe(Path.Combine(root,"NUL",exe))==null,"reserved device rejected");
  Check(Probe(null)==null,"missing path unknown");
  var link=Path.Combine(root,"link");
  bool created=false;
  try { Directory.CreateSymbolicLink(link,root);created=true; }
  catch(Exception e) when(e is IOException or UnauthorizedAccessException) { Console.WriteLine("SKIP: symlink creation unavailable on runner."); }
  if(created){Check(Probe(Path.Combine(link,exe))==null,"directory reparse point rejected");Directory.Delete(link);}
  File.Delete(file);
  Check(Probe(file)==false,"missing expected EXE detected");
  Check(Probe(root)==false,"missing EXE in registered directory detected");
  Directory.CreateDirectory(file);
  Check(Probe(file)==null,"directory named EXE not treated as executable");
  Directory.Delete(file);
} finally { Directory.Delete(root,true); }
Console.WriteLine($"PASS: {count} Windows filesystem probe checks");
