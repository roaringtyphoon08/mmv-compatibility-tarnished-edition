using System.Text.Json;
namespace MapCompat;
internal static partial class Install {
    static void Remove() {
        Closed();
        string launcher=Safe(Root,"Launch.cmd");
        var installedLauncher=File.ReadAllText(Safe(Tools,"wrapper.sha256")).Trim();
        Need(Hash(launcher)==installedLauncher||Hash(launcher)==Launcher,"Your launcher was edited. Keep your changes before removing Daybreak.");
        Verify(Safe(Tools,"standalone.cmd"),Launcher);
        var active=Hash(Profile);
        if(active==Active) CopyAtomic(Backup,Profile,Original);
        Verify(Profile,Original);
        if(Directory.Exists(Combined)) {
            Verify(Backup,Original);
            Need(File.Exists(Index),"Unknown combined folder. The original profile has been restored and combined data kept.");
            Console.WriteLine("Original profile restored. Verifying the files to remove...");
            CheckOutput(Combined,missingOk:true);
            Closed();
            foreach(string k in Pins.output.Keys) {
                string leaf=Safe(Combined,k);
                if(File.Exists(leaf))File.Delete(leaf);
            }
            foreach(var dir in Directory.EnumerateDirectories(Combined,"*",SearchOption.AllDirectories).OrderByDescending(d=>d.Length).ToArray())
                if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
            if(!Directory.EnumerateFileSystemEntries(Combined).Any())Directory.Delete(Combined);
            else Console.WriteLine("Additional files in Daybreak-Combined have been kept.");
        }
        if(File.Exists(Backup))Verify(Backup,Original);
        // Reconstruct only the checked standalone command file.
        Directory.CreateDirectory(State);
        var temp=Safe(State,".launch-"+Guid.NewGuid().ToString("N"));
        try {
            File.Copy(Safe(Tools,"standalone.cmd"),temp);
            CopyAtomic(temp,launcher,Launcher);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        foreach(var file in new[]{Backup,Index,Cache})if(File.Exists(file))File.Delete(file);
        Console.WriteLine($"Tarnished {Version} restored. Your original ZIP and saves have been kept.");
    }
    public static void Run(string mode) {
        Need(mode is "prepare" or "verify" or "remove","Unknown patch operation");
        Init(mode=="remove");
        using var gate=new Mutex(false,@"Local\TarnishedDaybreak_"+Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Root.ToUpperInvariant())))[..24]);
        bool held=false;
        try {
            try {held=gate.WaitOne(0);} catch(AbandonedMutexException){held=true;}
            Need(held,"Preparation is already running. Wait for the first window to finish.");
            if(mode=="remove")Remove();else Prepare(mode=="verify");
        } finally {if(held)gate.ReleaseMutex();}
    }
}
