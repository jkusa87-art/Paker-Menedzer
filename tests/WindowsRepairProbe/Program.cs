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

var shortcutRoot=Path.Combine(Path.GetTempPath(),"paker-shortcuts-qa-"+Guid.NewGuid().ToString("N"));
var desktop=Path.Combine(shortcutRoot,"desktop");
var common=Path.Combine(shortcutRoot,"common");
Directory.CreateDirectory(desktop);
Directory.CreateDirectory(common);
try {
  var target=Path.Combine(shortcutRoot,"one.exe");
  var next=Path.Combine(shortcutRoot,"two.exe");
  File.WriteAllText(target,"fixture never executed");
  File.WriteAllText(next,"fixture never executed");
  DesktopShortcuts.Ensure("fixture","Test Paker",target,null,desktop,common);
  Check(File.Exists(Path.Combine(desktop,"Test Paker.lnk")),"desktop shortcut created");
  DesktopShortcuts.Ensure("fixture","Test Paker",target,null,desktop,common);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==1,"repeated install does not duplicate");
  DesktopShortcuts.Ensure("fixture","Test Paker",next,target,desktop,common);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==1,"portable update reuses owned shortcut");
  DesktopShortcuts.RemoveOwned("fixture",next,desktop);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==0,"updated target confirmed and owned link removed");
  DesktopShortcuts.Ensure("fixture","Test Paker",next,target,desktop,common,create:false);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==0,"update does not bring back a deleted shortcut");
  DesktopShortcuts.Ensure("fixture","Test Paker",target,null,desktop,common);
  DesktopShortcuts.Ensure("fixture","Test Paker",next,target,desktop,common,create:false);
  DesktopShortcuts.RemoveOwned("fixture",next,desktop);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==0,"update still moves an existing shortcut to the new path");
  DesktopShortcuts.Ensure("other","Test Paker",target,null,common,desktop);
  DesktopShortcuts.Ensure("fixture","Test Paker",target,null,desktop,common);
  Check(Directory.GetFiles(desktop,"*.lnk").Length==0,"existing public desktop link reused");
  DesktopShortcuts.Ensure("fixture","Test Paker",next,null,desktop,common);
  Check(File.Exists(Path.Combine(desktop,"Test Paker (fixture).lnk")),"unrelated name collision preserved");
  DesktopShortcuts.RemoveOwned("fixture",target,common);
  Check(Directory.GetFiles(common,"*.lnk").Length==1,"foreign owned link preserved");
  File.Delete(Path.Combine(desktop,"Test Paker (fixture).lnk"));
  var gone=Path.Combine(shortcutRoot,"gone.exe");
  File.WriteAllText(gone,"fixture never executed");
  var before=Directory.GetFiles(desktop,"*.lnk").Length;
  DesktopShortcuts.Ensure("removed","Removed Paker",gone,null,desktop,common);
  Check(DesktopShortcuts.RemoveDead(desktop)==0,"live shortcut kept");
  File.Delete(gone);
  Check(DesktopShortcuts.RemoveDead(desktop)==1 && Directory.GetFiles(desktop,"*.lnk").Length==before,"dead owned shortcut removed");
  DesktopShortcuts.Ensure("renamed","Old Paker",next,null,desktop,common);
  Check(!DesktopShortcuts.RenameOwned("other","New Paker",new[]{"Old Paker"},desktop),"foreign link keeps its name");
  Check(!DesktopShortcuts.RenameOwned("renamed","New Paker",new[]{"Older Paker"},desktop),"unknown name kept");
  Check(DesktopShortcuts.RenameOwned("renamed","New Paker",new[]{"Old Paker"},desktop) && File.Exists(Path.Combine(desktop,"New Paker.lnk")) && !File.Exists(Path.Combine(desktop,"Old Paker.lnk")),"owned link renamed");
  DesktopShortcuts.RemoveOwned("renamed",next,desktop);
  Check(!File.Exists(Path.Combine(desktop,"New Paker.lnk")),"renamed link still owned");
  bool rejected=false;
  try { DesktopShortcuts.Ensure("fixture","Missing",Path.Combine(shortcutRoot,"missing.exe"),null,desktop,common); }
  catch(IOException) { rejected=true; }
  Check(rejected,"missing EXE rejected");
} finally { Directory.Delete(shortcutRoot,true); }
