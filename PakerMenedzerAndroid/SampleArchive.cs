namespace PakerMenedzer.Droid;

/// <summary>Fixed, locally generated stored ZIP and RAR4 archives.
/// Each contains only paker-sample.txt (22 ASCII bytes, no paths, scripts,
/// metadata payloads, encryption, or external data). Never extract these in Manager.
/// </summary>
internal static class SampleArchive
{
    internal static byte[] Zip() => Convert.FromBase64String(
        "UEsDBBQAAAAAAAAAIVzjbsshFgAAABYAAAAQAAAAcGFrZXItc2FtcGxlLnR4dFBha2VyIGFyY2hpdmUgZXhhbXBsZQpQSwECFAMUAAAAAAAAACFc427LIRYAAAAWAAAAEAAAAAAAAAAAAAAAgAEAAAAAcGFrZXItc2FtcGxlLnR4dFBLBQYAAAAAAQABAD4AAABEAAAAAAA=");
    internal static byte[] Rar() => Convert.FromBase64String(
        "UmFyIRoHAM+QcwAADQAAAAAAAADg23QAgDAAFgAAABYAAAAD427LIQAAAAAUMBAApIEAAHBha2VyLXNhbXBsZS50eHRQYWtlciBhcmNoaXZlIGV4YW1wbGUKBLB7AAAHAA==");
}
