using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Diagnostics;
using SoulsFormats;

namespace MapCompat;
internal record Fingerprint(long size,string sha256);
internal record Catalog(Dictionary<string,Fingerprint> game,Dictionary<string,Fingerprint> @base,Dictionary<string,Fingerprint> output);
internal static partial class Install {
    const string Original="c4031742508854596eeb2fdc11865edf73ac3509f2569dbcd21f2b88512e115a";
    const string Active="28fc50f5edce2ece4c968d5fc4b4224d0c868261362179235a238fba2783cedd";
    const string V1="8e97cdc4e268597728424731800e464666741437311c8d2b9a86a6c659be2147";
    const string Launcher="e4a35bac929d02b55af52f5ca4cdcfeab30493a914e6a8e9252893ebe8f2e734";
    const string Script="946266e3066c5d6bb624a8b729ada4b5d2f3e5f49b516237c9efb27e64dbf137";
    static readonly string Tools=AppContext.BaseDirectory;
    static readonly string Root=Path.GetFullPath(Path.Combine(Tools,"../.."));
    static readonly string Profile=Safe(Root,"chr-preview.me3"), Combined=Safe(Root,"MMV-Combined"),
        State=Safe(Root,"MMV Patch"), Backup=Safe(State,"original.me3.bak"), Index=Safe(State,"installed.json"),
        Cache=Safe(State,"ready-v2.json"), Regulation=Safe(Combined,"regulation.bin");
    static readonly JsonSerializerOptions Format=new(){PropertyNameCaseInsensitive=true};
    static readonly Catalog Pins=JsonSerializer.Deserialize<Catalog>(File.ReadAllText(Safe(Tools,"checks.json")),Format)!;
    static readonly Rules Recipe=JsonSerializer.Deserialize<Rules>(File.ReadAllText(Safe(Tools,"rules.json")),Format)!;
    static string Game="";
    static void Closed() {
        var ps=Process.GetProcessesByName("nightreign");
        try { Need(ps.Length==0,"Close Nightreign and try again."); }
        finally {foreach(var p in ps)p.Dispose();}
    }
    static void Plain(string path) {
        for(string? p=Path.GetFullPath(path);p!=null;p=Path.GetDirectoryName(p)) {
            if(Path.Exists(p))Need((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,"Linked file or directory: "+p);
        }
    }
    static void PlainTree(string path) {
        Plain(path);
        foreach(var p in Directory.EnumerateFileSystemEntries(path)) {
            var flags=File.GetAttributes(p);
            Need((flags&FileAttributes.ReparsePoint)==0,"Linked file or directory: "+p);
            if((flags&FileAttributes.Directory)!=0)PlainTree(p);
        }
    }
    static void Verify(string path,string expected) {
        Need(File.Exists(path)&&Hash(path)==expected,"Missing or changed file: "+path);
    }
    static void Verify(string path,Fingerprint fp) {
        Need(new FileInfo(path).Length==fp.size,"Wrong file size: "+path);
        Verify(path,fp.sha256);
    }
    static void Init(bool remove) {
        Closed();
        foreach(var f in new[]{Root,State,Backup,Index,Cache,Combined,Profile,Regulation,Safe(Root,"Launch.cmd"),
                Safe(Root,"Launch.ps1"),Safe(Root,"install-receipt.json"),Safe(Root,"mod/regulation.bin")})Plain(f);
        Need(File.Exists(Profile)&&File.Exists(Safe(Root,"install-receipt.json")),"Extract this patch beside Launch.cmd in your installed Tarnished 0.3.8 folder.");
        Verify(Safe(Root,"Launch.ps1"),Script);
        Need(Pins.output.Count==4808 && Pins.@base.Count==2150,"Re-extract the patch. Validation data is incomplete.");
        if(remove)return;
        using var rec=JsonDocument.Parse(File.ReadAllText(Safe(Root,"install-receipt.json")));
        var install=rec.RootElement;
        Need(install.GetProperty("version").GetString()=="0.3.8" && install.GetProperty("catalog").GetString()=="armor004-loadout015","Requires Tarnished version 0.3.8.");
        Game=Path.GetFullPath(install.GetProperty("nightreign").GetProperty("path").GetString()!);
        foreach(var (k,fp) in Pins.game){var file=Safe(Game,k);Plain(file);Verify(file,fp);}
        Verify(Safe(Root,"mod/regulation.bin"),Pins.@base["regulation.bin"]);
        NativeLibrary.SetDllImportResolver(typeof(SFUtil).Assembly,(n,_,_)=>n.StartsWith("oo2core_")?
            NativeLibrary.Load(Safe(Game,"oo2core_9_win64.dll")):IntPtr.Zero);
        Directory.SetCurrentDirectory(Game);
    }
    static string? FindArchive() {
        var candidates=Directory.GetFiles(Root,"*.zip").Where(p=>new FileInfo(p).Length==4080168762L).ToArray();
        if(candidates.Length==0)return null;
        foreach(string f in candidates) {
            Plain(f);
            if(candidates.Length==1 || Hash(f)==MmvSha)return f;
        }
        return null;
    }
    static void CheckOutput(string dir,bool old=false,bool quick=false,bool missingOk=false) {
        PlainTree(dir);
        foreach(var (k,fp) in Pins.output) {
            string file=Safe(dir,k);
            if(missingOk&&!File.Exists(file))continue;
            if(old&&k=="regulation.bin"){Verify(file,V1);continue;}
            if(quick&&!Recipe.Overlap.Contains(k)) {
                Need(new FileInfo(file).Length==fp.size,"Missing or changed file: "+file);
            } else Verify(file,fp);
        }
    }
    static void Build(string stage,string zip) {
        var dest=Safe(stage,"combined");var incoming=Safe(stage,"incoming");
        Console.WriteLine("1/5  Checking your More Map Variations ZIP...");
        using var source=File.OpenRead(zip);
        Need(source.Length==4080168762L && Digest(source)==MmvSha,"Use the original More Map Variations 2.1.8 hotfix 3 ZIP.");
        source.Position=0;
        using var archive=new ZipArchive(source,ZipArchiveMode.Read);
        var assets=archive.Entries.Where(x=>x.FullName.StartsWith(MmvRoot)&&x.Name.Length>0&&Select(x.FullName[MmvRoot.Length..].ToLowerInvariant()))
            .ToDictionary(x=>x.FullName[MmvRoot.Length..],StringComparer.OrdinalIgnoreCase);
        var inputs=Pins.@base;
        var overlap=assets.Keys.Where(inputs.ContainsKey).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Need(assets.Count==2670 && overlap.SetEquals(Recipe.Overlap),"Unexpected archive contents.");
        var names=Recipe.Overlap.Where(k=>!k.StartsWith("chr/")&&!k.StartsWith("action/")).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Need(names.Count==8,"Bad merge list.");
        Console.WriteLine("2/5  Preparing the separate offline package...");
        PlainTree(Safe(Root,"mod"));
        foreach(var (k,fp) in inputs) {
            var src=Safe(Root,"mod/"+k);
            if(names.Contains(k)){Verify(src,fp);continue;}
            using var input=File.OpenRead(src);
            Copy(input,Safe(dest,k),fp.size);
        }
        Console.WriteLine("3/5  Reading maps and encounters...");
        int count=0;
        foreach(var (k,entry) in assets) {
            if(overlap.Contains(k)&&!names.Contains(k))continue;
            using var stream=entry.Open();
            Copy(stream,Safe(overlap.Contains(k)?incoming:dest,k),entry.Length);
            if(++count%500==0)Console.WriteLine($"     {count} of 2666 files");
        }
        Console.WriteLine("4/5  Combining game data. Textures and shaders can take several minutes.");
        var merge=new Merge(Recipe,Game);
        foreach(var k in names.OrderBy(k=>k=="regulation.bin"?"":k)) {
            var path=Safe(dest,k);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            merge.Create(k,Safe(Root,"mod/"+k),Safe(incoming,k),path);
            GC.Collect();
        }
        Console.WriteLine("5/5  Checking all 4,808 output files...");
        CheckOutput(dest);
        Need(Directory.GetFiles(dest,"*",SearchOption.AllDirectories).Length==Pins.output.Count,"Unexpected files in output.");
    }
    static void WriteAtomic(string target,string text) {
        var tmp=Safe(State,".write-"+Guid.NewGuid().ToString("N"));
        try { File.WriteAllText(tmp,text); File.Move(tmp,target,true); }
        finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
    static void CopyAtomic(string src,string target,string expected) {
        Verify(src,expected);
        var tmp=Safe(State,".copy-"+Guid.NewGuid().ToString("N"));
        try { File.Copy(src,tmp); Verify(tmp,expected); Closed(); File.Move(tmp,target,true); Verify(target,expected); }
        finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
    static void MarkReady() {
        WriteAtomic(Index,JsonSerializer.Serialize(Pins.output.ToDictionary(x=>x.Key,x=>x.Value.sha256)));
        WriteAtomic(Cache,JsonSerializer.Serialize(new {version=2,regulation=Pins.output["regulation.bin"].sha256,index=Hash(Index)}));
    }
    static bool Ready() {
        if(!File.Exists(Cache)||!File.Exists(Index))return false;
        using var doc=JsonDocument.Parse(File.ReadAllText(Cache));
        return doc.RootElement.GetProperty("regulation").GetString()==Pins.output["regulation.bin"].sha256 &&
               doc.RootElement.GetProperty("index").GetString()==Hash(Index);
    }
    static void Activate(string stage) {
        Closed();Verify(Profile,Original);
        if(!File.Exists(Backup))File.Copy(Profile,Backup);
        Verify(Backup,Original);
        var next=Safe(stage,"profile.me3");
        File.WriteAllText(next,File.ReadAllText(Backup).Replace("path = \"mod\"","path = \"MMV-Combined\""));
        Verify(next,Active);
        MarkReady();
        Directory.Move(Safe(stage,"combined"),Combined);
        CopyAtomic(next,Profile,Active);
    }
    static void Upgrade() {
        Console.WriteLine("Updating the existing MMV installation for Ancient Dragon-Man...");
        CheckOutput(Combined,old:true);
        var rollback=Safe(State,"pre-dragon.bin.bak");Plain(rollback);
        if(!File.Exists(rollback))File.Copy(Regulation,rollback);
        Verify(rollback,V1);
        var tmp=Safe(State,".dragon-"+Guid.NewGuid().ToString("N"));
        try {
            Merge.UpgradeDragon(rollback,tmp);
            Verify(tmp,Pins.output["regulation.bin"]);
            CopyAtomic(tmp,Regulation,Pins.output["regulation.bin"].sha256);
            MarkReady();
        } catch {
            if(Hash(Regulation)==Pins.output["regulation.bin"].sha256)CopyAtomic(rollback,Regulation,V1);
            throw;
        } finally { if(File.Exists(tmp))File.Delete(tmp); }
    }
    static void Prepare(bool full) {
        Directory.CreateDirectory(State);
        var current=Hash(Profile);
        Need(current==Original || current==Active,"Your profile was customized. Restore the version 0.3.8 offline profile before enabling MMV.");
        if(Directory.Exists(Combined)) {
            Verify(Backup,Original);
            Need(File.Exists(Index),"Unrecognized MMV-Combined folder. Kept all files.");
            if(Hash(Regulation)==V1)Upgrade();
            else {
                bool cached=Ready();
                CheckOutput(Combined,quick:cached&&!full);
                if(!cached)MarkReady();
            }
            if(current==Original) {
                var temp=Safe(State,".resume-"+Guid.NewGuid().ToString("N"));
                try {
                    File.WriteAllText(temp,File.ReadAllText(Backup).Replace("path = \"mod\"","path = \"MMV-Combined\""));
                    CopyAtomic(temp,Profile,Active);
                } finally {if(File.Exists(temp))File.Delete(temp);}
            }
        } else {
            Need(current==Original,"Missing combined package. Run Remove MMV.cmd to restore the original profile.");
            var zip=FindArchive();
            Need(zip!=null,"Place the original More Map Variations 2.1.8 hotfix 3 ZIP beside Launch.cmd, then launch again.");
            Need(new DriveInfo(Path.GetPathRoot(Root)!).AvailableFreeSpace>=14L<<30,"Allow 14 GiB free on the mod drive for the first launch.");
            var stage=Safe(Root,".mmv-build-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try {Build(stage,zip!);Activate(stage);}
            finally {
                if(Directory.Exists(stage)) {
                    PlainTree(stage);
                    Need(Path.GetDirectoryName(stage)==Root&&Path.GetFileName(stage).StartsWith(".mmv-build-"),"Unexpected working directory.");
                    Directory.Delete(stage,true);
                }
            }
        }
        Verify(Profile,Active);Verify(Backup,Original);Verify(Regulation,Pins.output["regulation.bin"]);
        Console.WriteLine("More Map Variations is ready. Offline mode and the Tarnished save are active.");
    }
}
