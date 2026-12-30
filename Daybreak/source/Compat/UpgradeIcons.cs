namespace MapCompat;
internal static partial class Install {
    // Fresh installs and v4/v5 upgrades produce the same verified v6 input.
    // v6 through v8 share the same combat script. Only v6 needs the icon changes.
    static void FinishPlayerFiles(string tree){
        Need(Recipe.BeforeIcons.Count==3 && Recipe.BeforeIcons.ContainsKey(Merge.ActionFile) && Recipe.BeforeIcons.ContainsKey(Merge.WeaponLayout)
             && Recipe.BeforeIcons.ContainsKey("regulation.bin"),"Invalid player data recipe.");
        var before=new Dictionary<string,string>();
        foreach(var (key,old) in Recipe.BeforeIcons){
            var path=Safe(tree,key);
            Plain(path);
            var hash=Hash(path);
            if(hash==Pins.output[key].sha256)continue;
            Need(hash==old || IsV7(key,hash),"Unrecognized file. Kept your edits to "+key);
            before.Add(key,hash);
        }
        var pending=before.Keys;
        if(pending.Count==0)return;
        Console.WriteLine("Checking Daybreak skill inputs, character visibility and item icons...");
        var stage=Safe(State,".icons-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        var moved=new List<string>();
        bool cleanup=true;
        try{
            foreach(var key in pending){
                var path=Safe(tree,key);
                var old=Safe(stage,"old/"+key);
                var prepared=Safe(stage,"new/"+key);
                Directory.CreateDirectory(Path.GetDirectoryName(old)!);
                Directory.CreateDirectory(Path.GetDirectoryName(prepared)!);
                File.Copy(path,old);
                Verify(old,before[key]);
                Merge.FinishPlayerData(key,old,prepared,IsV7(key,before[key]));
                Verify(prepared,Pins.output[key]);
            }
            try {
                foreach(var key in pending){
                    var path=Safe(tree,key);
                    Closed();Verify(path,before[key]);
                    File.Move(Safe(stage,"new/"+key),path,true);
                    moved.Add(key);
                    Verify(path,Pins.output[key]);
                }
            }catch{
                cleanup=false;
                foreach(var key in moved)
                    CopyAtomic(Safe(stage,"old/"+key),Safe(tree,key),before[key]);
                cleanup=true;
                throw;
            }
        }finally{
            if(cleanup){
                PlainTree(stage);
                foreach(var key in pending){
                    File.Delete(Safe(stage,"new/"+key));
                    File.Delete(Safe(stage,"old/"+key));
                }
                foreach(var dir in new[]{"new/menu","old/menu","new/action/script","old/action/script","new/action","old/action","new","old"})
                    if(Directory.Exists(Safe(stage,dir)))Directory.Delete(Safe(stage,dir));
                Directory.Delete(stage);
            }
        }
    }
    static bool IsV7(string key,string hash)=>key=="regulation.bin" && hash==Recipe.BeforePriestess;
}
