using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;
using SoulsFormats;

namespace MapCompat;
internal static partial class Install {
    const string ArchiveRoot="Daybreak 2.1.9 Hotfix-1/mod/";
    const string ArchiveSha="37b91af80ffe952ff5077dea699dc7a0d0aa7bb1d5be8c7ae3797059d23e70b5";
    static string Digest(Stream s)=>Convert.ToHexStringLower(SHA256.HashData(s));
    static string Hash(string p) { using var f=File.OpenRead(p); return Digest(f); }
    static void Need(bool ok,string reason) { if(!ok) throw new InvalidDataException(reason); }
    static string Safe(string parent,string rel) {
        Need(!Path.IsPathRooted(rel) && !rel.Contains(':') && !rel.Contains('\\') &&
            rel.Split('/').All(s=>s.Length>0 && !s.EndsWith(' ') && !s.EndsWith('.')), "Invalid path "+rel);
        string p=Path.GetFullPath(rel,parent);
        Need(p.StartsWith(Path.TrimEndingDirectorySeparator(parent)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),rel);
        return p;
    }
    static bool Select(string n) {
        if(n=="regulation.bin" || n is "action/eventnameid.txt" or "action/statenameid.txt" or "action/variablenameid.txt")return true;
        if(n is "action/script/common_define.hks" or "menu/05_000_title.gfx" or "menu/05_001_title_logo.gfx" or "menu/02_200_matching.gfx" || n.Contains("/new folder/"))return false;
        if(n.Split('/')[0] is not ("asset" or "event" or "action" or "sd" or "shader" or "parts" or "script" or "map" or "msg" or "menu" or "material" or "chr" or "sfx" or "param" or "cutscene"))return false;
        return Path.GetExtension(n) is ".dcx" or ".bnk" or ".wem" or ".hks" or ".flver" or ".hkxbdt" or ".hkxbhd" or ".gfx";
    }
    static void Copy(Stream input,string dst,long len) {
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
        using var output=new FileStream(dst,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        input.CopyTo(output,1024*1024);
        Need(output.Length==len,"Incomplete copy "+dst);
    }
}
