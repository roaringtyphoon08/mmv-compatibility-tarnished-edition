using System.Text.Json;
namespace MapCompat;
internal static partial class Install {
    static void Remove() {
        Closed();
        string launcher=Safe(Root,"Launch.cmd");
        var installedLauncher=File.ReadAllText(Safe(Tools,"wrapper.sha256")).Trim();
        Need(Hash(launcher)==installedLauncher||Hash(launcher)==Launcher,"Your launcher was edited. Keep your changes before removing MMV.");
        var active=Hash(Profile);
        if(active==Active) CopyAtomic(Backup,Profile,Original);
        Verify(Profile,Original);
        if(Directory.Exists(Combined)) {
            Verify(Backup,Original);
            Need(File.Exists(Index),"Unknown combined folder. The original profile has been restored and combined data kept.");
            Console.WriteLine("Original profile restored. Verifying the files to remove...");
            CheckOutput(Combined,old:File.Exists(Regulation)&&Hash(Regulation)==V1,missingOk:true);
            Closed();
            foreach(string k in Pins.output.Keys)File.Delete(Safe(Combined,k));
            foreach(var dir in Directory.EnumerateDirectories(Combined,"*",SearchOption.AllDirectories).OrderByDescending(d=>d.Length).ToArray())
                if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);
            if(!Directory.EnumerateFileSystemEntries(Combined).Any())Directory.Delete(Combined);
            else Console.WriteLine("Additional files in MMV-Combined have been kept.");
        }
        if(File.Exists(Backup))Verify(Backup,Original);
        // Reconstruct the exact 0.3.8 batch entry point and check it against the release digest.
        Directory.CreateDirectory(State);
        var temp=Safe(State,".launch-"+Guid.NewGuid().ToString("N"));
        try {
            File.WriteAllText(temp,"@echo off\nsetlocal\npowershell.exe -NoProfile -ExecutionPolicy Bypass -File \"%~dp0Launch.ps1\"\nif errorlevel 1 pause\nendlocal\n");
            CopyAtomic(temp,launcher,Launcher);
        } finally {if(File.Exists(temp))File.Delete(temp);}
        foreach(var file in new[]{Backup,Index,Cache})if(File.Exists(file))File.Delete(file);
        var previous=Safe(State,"pre-dragon.bin.bak");Plain(previous);
        if(File.Exists(previous)&&Hash(previous)==V1)File.Delete(previous);
        Console.WriteLine("Tarnished 0.3.8 restored. Your original ZIP and saves have been kept.");
    }
    public static void Run(string mode) {
        Need(mode is "prepare" or "verify" or "remove","Unknown patch operation");
        Init(mode=="remove");
        using var gate=new Mutex(false,@"Local\Tarnished037MMV_"+Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Root.ToUpperInvariant())))[..24]);
        bool held=false;
        try {
            try {held=gate.WaitOne(0);} catch(AbandonedMutexException){held=true;}
            Need(held,"Preparation is already running. Wait for the first window to finish.");
            if(mode=="remove")Remove();else Prepare(mode=="verify");
        } finally {if(held)gate.ReleaseMutex();}
    }
}
