namespace MapCompat;
internal static partial class Install {
    // Accept only the exact v4 input or verified v5 result for each actor.
    // A power loss between two renames can be resumed without the original ZIP.
    static void RepairRigs(string tree,string stage) {
        var prepared=new List<(string path,string tmp,string original,string expected)>();
        foreach(var rig in EnemyRigs.All) {
            string path=Safe(tree,rig.Key), donor=Safe(tree,rig.Template);
            Plain(path);Plain(donor);
            var fp=Pins.output[rig.Key];
            string before=Hash(path);
            if(before==fp.sha256)continue;
            Need(before==rig.Input,"Changed NPC file, kept your edits: "+rig.Key);
            Verify(donor,Pins.output[rig.Template]);
            Verify(Safe(tree,$"chr/{rig.Actor}.anibnd.dcx"),Pins.output[$"chr/{rig.Actor}.anibnd.dcx"]);
            var tmp=Safe(stage,$"repair-{rig.Actor}.behbnd.dcx");
            EnemyRigs.Write(rig,path,donor,tmp);
            Verify(tmp,fp);
            prepared.Add((path,tmp,before,fp.sha256));
        }
        if(prepared.Count==0)return;
        Console.WriteLine($"Repairing {prepared.Count} Daybreak enemy rigs...");
        var moved=new List<(string path,string backup,string hash)>();
        try {
            Closed();
            foreach(var item in prepared) {
                var backup=item.tmp+".bak";
                Verify(item.path,item.original);
                File.Copy(item.path,backup);
                Verify(backup,item.original);
                moved.Add((item.path,backup,item.original));
                File.Move(item.tmp,item.path,true);
                Verify(item.path,item.expected);
            }
        } catch {
            foreach(var old in moved.AsEnumerable().Reverse()) {
                Verify(old.backup,old.hash);
                File.Move(old.backup,old.path,true);
                Verify(old.path,old.hash);
            }
            throw;
        }
    }
    static void UpgradeRigs() {
        PlainTree(Combined);
        var stage=Safe(State,".rigs-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        RepairRigs(Combined,stage);
        // Only files created by this operation are eligible for cleanup.
        foreach(var r in EnemyRigs.All) {
            var backup=Safe(stage,$"repair-{r.Actor}.behbnd.dcx.bak");
            if(File.Exists(backup)){Verify(backup,r.Input);File.Delete(backup);}
        }
        Directory.Delete(stage);
    }
}
