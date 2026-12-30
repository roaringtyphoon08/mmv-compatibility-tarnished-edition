using System.IO.Compression;
namespace MapCompat;
internal static partial class Install {
    // v4/v5 deliberately skipped the player archives. Rebuild just these
    // five files from verified input, never from a save or an old merged file.
    static void UpgradeCombat(){
        Need(Recipe.Previous.Count==5 && Recipe.Previous.Keys.All(Recipe.Merge.Contains),"Invalid combat recipe.");
        var changed=new List<string>();
        foreach(var (key,old) in Recipe.Previous){
            var file=Safe(Combined,key);Plain(file);
            var hash=Hash(file);
            if(hash==Pins.output[key].sha256 || hash==Recipe.BeforeIcons.GetValueOrDefault(key) || IsV7(key,hash))continue;
            Need(hash==old,"Modified player data. Kept your edits to "+key);
            changed.Add(key);
        }
        if(changed.Count==0)return;
        var zip=FindArchive();
        Need(zip!=null,"To update a pre-v6 installation put the original Daybreak 2.1.9 Hotfix 1 ZIP beside Launch.cmd and try again.");
        Console.WriteLine("Updating Daybreak weapons, spell casts and player actions...");
        using var source=File.OpenRead(zip!);
        Need(source.Length==6669734031L && Digest(source)==ArchiveSha,"Use the original Daybreak 2.1.9 Hotfix 1 ZIP.");
        source.Position=0;
        using var archive=new ZipArchive(source,ZipArchiveMode.Read);
        string stage=Safe(State,".combat-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var moved=new List<string>();
        bool cleanup=true;
        try{
            foreach(string key in Recipe.Previous.Keys){
                var entry=archive.GetEntry(ArchiveRoot+key);
                Need(entry!=null,"Missing Daybreak input "+key);
                using var stream=entry!.Open();
                Copy(stream,Safe(stage,"incoming/"+key),entry.Length);
            }
            var merge=new Merge(Recipe,Game);
            foreach(string key in changed){
                var prepared=Safe(stage,"new/"+key);
                Directory.CreateDirectory(Path.GetDirectoryName(prepared)!);
                var tar=Safe(Root,"mod/"+key);Plain(tar);Verify(tar,Pins.@base[key]);
                merge.Create(key,tar,Safe(stage,"incoming/"+key),prepared);
                Verify(prepared,Recipe.BeforeIcons.GetValueOrDefault(key,Pins.output[key].sha256));
                string old=Safe(stage,"old/"+key);
                Directory.CreateDirectory(Path.GetDirectoryName(old)!);
                File.Copy(Safe(Combined,key),old);Verify(old,Recipe.Previous[key]);
                GC.Collect();
            }
            try{
                foreach(string key in changed){
                    var path=Safe(Combined,key);
                    Closed();Verify(path,Recipe.Previous[key]);
                    File.Move(Safe(stage,"new/"+key),path,true);
                    moved.Add(key);Verify(path,Recipe.BeforeIcons.GetValueOrDefault(key,Pins.output[key].sha256));
                }
            }catch{
                cleanup=false;
                foreach(string key in moved){
                    var old=Safe(stage,"old/"+key);
                    Verify(old,Recipe.Previous[key]);
                    CopyAtomic(old,Safe(Combined,key),Recipe.Previous[key]);
                }
                cleanup=true;
                throw;
            }
        }finally{
            if(cleanup&&Directory.Exists(stage)){
                PlainTree(stage);
                Need(Path.GetDirectoryName(stage)==State&&Path.GetFileName(stage).StartsWith(".combat-"),"Unexpected combat folder");
                Directory.Delete(stage,true);
            }
        }
    }
}
