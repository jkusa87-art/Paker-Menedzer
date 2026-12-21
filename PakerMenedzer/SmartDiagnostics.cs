using Paker.Intelligence;
using System.Runtime.InteropServices;
using System.Text;

namespace PakerMenedzer;
public sealed partial class MainForm
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus { public uint Length,Load; public ulong TotalPhys,AvailPhys,TotalPage,AvailPage,TotalVirtual,AvailVirtual,AvailExtended; }
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    private static SmartHardwareFacts ReadHardwareFacts()
    {
        long ram=-1,free=-1;
        try{var s=new MemoryStatus{Length=(uint)Marshal.SizeOf<MemoryStatus>()};if(GlobalMemoryStatusEx(ref s) && s.TotalPhys<=long.MaxValue)ram=(long)s.TotalPhys;}catch{}
        try{free=new DriveInfo(Path.GetPathRoot(App.DataDir)!).AvailableFreeSpace;}catch{}
        return new(ram,Environment.ProcessorCount,RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),free);
    }
    private static SmartReleaseBuild? BuildFor(Row r) => SmartReleaseRequirements.Find(r.App.Repo,r.Tag,r.App.Asset);
    private static SmartFit HardwareFit(Row r,SmartHardwareFacts facts) => SmartReleaseRequirements.Combine(r.App.SmartRequirements?.Windows,BuildFor(r),facts);
    private static string HardwareLabel(Row r,SmartHardwareFacts facts) => SmartReleaseRequirements.Describe(r.App.SmartRequirements?.Windows,BuildFor(r),facts,SmartPl);
}
