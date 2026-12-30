using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using SoulsFormats;

namespace MapCompat;

internal record Rules(string[] RegT, string[] Shared, Dictionary<string,string[]> Replace,
                      Dictionary<string,int[]> Messages, long[][] Talk, string[] Overlap, string[] Merge, Dictionary<string,string> Relocate, Dictionary<int,int> Rewards, int[][] Icons, Dictionary<string,string> Previous, Dictionary<string,string> BeforeIcons, string BeforePriestess);

internal sealed partial class Merge(Rules rules, string game)
{
    static string Leaf(string n) => Path.GetFileName(n.Replace('\\','/'));
    static string Hash(ReadOnlySpan<byte> v) => Convert.ToHexString(SHA256.HashData(v));
    static void Require(bool ok, string reason) { if(!ok) throw new InvalidDataException(reason); }

    // Use an opaque, fixed-width definition. A row group can be a weighted list
    // with repeated IDs. Preserve its order, length, padding and unknown fields.
    static PARAM Parse(BinderFile file) {
        var p=PARAM.Read(file.Bytes);
        int size=checked((int)p.DetectedSize);
        Require(size>0 && size<65536, file.Name);
        var def=new PARAMDEF{ParamType=p.ParamType, DataVersion=p.ParamdefDataVersion};
        def.Fields.Add(new PARAMDEF.Field(def,PARAMDEF.DefType.dummy8,"data"){ArrayLength=size});
        p.ApplyParamdef(def);
        return p;
    }
    static byte[] Data(PARAM.Row row)=>(byte[])row["data"].Value;
    static Dictionary<int,PARAM.Row[]> Groups(PARAM p)=>p.Rows.GroupBy(x=>x.ID).ToDictionary(g=>g.Key,g=>g.ToArray());
    static bool Equal(PARAM.Row[]? a,PARAM.Row[]? b)=>a!=null && b!=null && a.Length==b.Length &&
        a.Zip(b).All(p=>Data(p.First).AsSpan().SequenceEqual(Data(p.Second)));

    void Table(string name,BinderFile vanilla,BinderFile tarnished,BinderFile maps) {
        var v=Parse(vanilla); var t=Parse(tarnished); var m=Parse(maps);
        Require(v.DetectedSize==t.DetectedSize && v.DetectedSize==m.DetectedSize && v.ParamType==m.ParamType && v.ParamType==t.ParamType,name);
        var orig=Groups(v); var ours=Groups(t); var theirs=Groups(m);
        var output=new List<PARAM.Row>();
        int shared=0, mixed=0;
        foreach(int id in ours.Keys.Union(theirs.Keys).Order()) {
            var a=orig.GetValueOrDefault(id); var b=ours.GetValueOrDefault(id); var c=theirs.GetValueOrDefault(id);
            if(b!=null && name is "Magic.param" or "SwordArtsParam.param" or "EquipParamWeapon.param"
                or "EquipParamCustomWeapon.param" or "BehaviorParam_PC.param" or "AtkParam_Pc.param") {
                output.AddRange(b);continue;
            }
            // Player projectiles and their child shots. Leave map/NPC projectile changes in place.
            if(b!=null && name=="Bullet.param" && id>=10000000 && id<30000000) {
                output.AddRange(b);continue;
            }
            if(name=="Magic.param" && id==1604000) {
                Require(b==null && c?.Length==1 && Data(c[0])[41]==176,"Great Soul Dregs cast");
                Data(c![0])[41]=183;
            }
            if(name is "MagicTableParam.param" or "SwordArtsTableParam.param"){
                // Start with the complete Tarnished group, including repeated weighted entries.
                // Retain new Daybreak choices and use native IDs for duplicate ports.
                if(b!=null)output.AddRange(b);
                var seen=(b??[]).Select(z=>BitConverter.ToInt32(Data(z),4)).ToHashSet();
                foreach(var row in c??[]){
                    var data=Data(row);var value=BitConverter.ToInt32(data,4);
                    int replacement=(name,value) switch {
                        ("MagicTableParam.param",7540)=>2006650,
                        ("MagicTableParam.param",7550)=>2006660,
                        ("SwordArtsTableParam.param",3000)=>110,
                        ("SwordArtsTableParam.param",2002)=>2001,
                        _=>value
                    };
                    if(seen.Contains(replacement))continue;
                    if(replacement!=value){
                        if(c!.Any(other=>BitConverter.ToInt32(Data(other),4)==replacement))continue;
                        BitConverter.TryWriteBytes(data.AsSpan(4),replacement);
                    }
                    output.Add(row);
                }
                continue;
            }
            // Keep the Daybreak reward ID and weapon level. Use Tarnished's supported
            // weapon, skill and casting tables for equivalent imports.
            if(name=="EquipParamCustomWeapon.param" && rules.Rewards.TryGetValue(id,out var target)){
                Require(a==null && b==null && c?.Length==1 && ours[target].Length==1,"Unexpected custom weapon "+id);
                var src=Data(ours[target][0]);var dst=Data(c![0]);
                foreach(int offset in new[]{4,8,28,32})Array.Copy(src,offset,dst,offset,4);
            }
            if(name=="EquipParamWeapon.param" && id==3120000) {
                Require(a==null && b==null && c?.Length==1 && BitConverter.ToUInt16(Data(c[0]),188)==636,"Firelink model mismatch");
                BitConverter.TryWriteBytes(Data(c![0]).AsSpan(188,2),(ushort)9636);
            }
            // Keep referenced base custom weapons even where Daybreak prunes rows.
            if(b==null || Equal(a,b) && c!=null) { output.AddRange(c!); continue; }
            if(c==null || Equal(a,c) || Equal(b,c)) { output.AddRange(b); continue; }
            if(a==null) {
                // Both imports use the same ID. Retain the player-side port.
                shared++; output.AddRange(b); continue;
            }
            if(name=="ItemTableParam.param"){
                MergePool(name,a,b,c,output);mixed++;continue;
            }
            Require(name is "AttachEffectParam.param" or "EquipParamProtector.param", "Unexpected overlap "+name+" "+id);
            Require(a.Length==b.Length && b.Length==c.Length,name);
            for(int j=0;j<a.Length;j++) {
                var x=Data(a[j]); var y=Data(b[j]); var z=Data(c[j]);
                for(int i=0;i<x.Length;i++) {
                    if(y[i]==x[i]) y[i]=z[i];
                    else if(z[i]!=x[i] && y[i]!=z[i]) {
                        int tbits=x[i]^y[i], mbits=x[i]^z[i];
                        Require((tbits&mbits)==0,"Field conflict "+name+" "+id);
                        y[i]=(byte)(x[i]^tbits^mbits);
                    }
                }
            }
            mixed++; output.AddRange(b);
        }
        if(name=="EquipParamProtector.param") HideDragonSkin(output,5080000,6030);
        if(name=="BehaviorParam_PC.param"){
            // Onikiri's custom 908 set has holes for its third left slash,
            // dash, evasion and jump. Fill only those with the 900 katana hits.
            foreach(int judge in new[]{835,860,870,880,890,895}){
                int id=100908000+judge;
                Require(!output.Any(r=>r.ID==id),"Onikiri fallback "+id);
                var original=ours[100900000+judge].Single();
                var row=new PARAM.Row(original){ID=id};
                row["data"].Value=Data(original).ToArray();
                BitConverter.TryWriteBytes(Data(row),908);
                output.Add(row);
            }
            output=output.OrderBy(r=>r.ID).ToList();
        }
        if(name=="AtkParam_Pc.param"){
            // Daybreak links the low-FP version to absent attacks. Use the
            // same blades at half strength like the paired Hold fallback.
            foreach(int i in new[]{932,933,935,936}){
                int id=300908000+i;
                Require(!output.Any(r=>r.ID==id),"Onislayer fallback "+id);
                var original=theirs[300908930+(i is 933 or 936?1:0)].Single();
                var row=new PARAM.Row(original){ID=id};
                var data=Data(original).ToArray();row["data"].Value=data;
                Require(data.Length==464 && BitConverter.ToInt16(data,62)==170,"Onislayer corrections");
                foreach(int pos in new[]{62,64,66,68,70,390})
                    BitConverter.TryWriteBytes(data.AsSpan(pos),(short)(BitConverter.ToInt16(data,pos)/2));
                BitConverter.TryWriteBytes(data.AsSpan(24),6902);
                output.Add(row);
            }
            output=output.OrderBy(r=>r.ID).ToList();
        }
        Require(output.Count<=ushort.MaxValue,name+" exceeds table limit");
        t.Rows.Clear(); t.Rows.AddRange(output);
        maps.Bytes=t.Write();
        var check=Parse(maps);
        Require(output.Count==check.Rows.Count && output.Zip(check.Rows).All(p=>p.First.ID==p.Second.ID &&
                    Data(p.First).AsSpan().SequenceEqual(Data(p.Second))),"Row write mismatch "+name);
        Console.WriteLine($"  {name}  {output.Count} rows, {mixed} field merges, {shared} shared imports");
    }
    // Dragonblade-Man 50970/50975 uses hd_m_6030. Dragon Priestess 50976
    // uses bd_m_7190. Both detail levels of each use masks 19 and 22.
    // Only hide the underlying human sections, never the dragon materials.
    static void HideDragonSkin(IEnumerable<PARAM.Row> output,int first,int model) {
        int[] skin=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,60,61,62,63,64,65,66,67,68,69,73,78,79,80];
        for(int id=first;id<=first+300;id+=100) {
            var data=Data(output.Single(row=>row.ID==id));
            Require(data.Length==416 && BitConverter.ToUInt16(data,164)==model &&
                !data.AsSpan(306,96).ContainsAnyExcept((byte)0),"Unexpected dragon armor "+id);
            foreach(int mask in skin) data[306+mask]=1;
        }
    }
    static void Check(BND4 wanted,BND4 actual,string name) {
        Require(wanted.Files.Count==actual.Files.Count && wanted.Files.Zip(actual.Files).All(p=>
            p.First.Name==p.Second.Name && p.First.ID==p.Second.ID &&
            p.First.Bytes.Span.SequenceEqual(p.Second.Bytes.Span)), "Reopen failed for "+name);
    }
    void Regulation(string tar,string mm,string dest) {
        var original=SFUtil.DecryptNightreignRegulation(Path.Combine(game,"regulation.bin"));
        var raw=File.ReadAllBytes(tar);
        var t=SFUtil.DecryptNightreignRegulation(raw);
        var m=SFUtil.DecryptNightreignRegulation(mm);
        Require(t.Version==original.Version && m.Version==original.Version && t.Version=="10350000","Regulation version mismatch");
        var van=original.Files.ToDictionary(f=>Leaf(f.Name));
        var ours=t.Files.ToDictionary(f=>Leaf(f.Name));
        var combined=m.Files.ToDictionary(f=>Leaf(f.Name));
        foreach(string n in rules.RegT) combined[n].Bytes=ours[n].Bytes;
        foreach(string n in rules.Shared) Table(n,van[n],ours[n],combined[n]);
        var bytes=SFUtil.EncryptNightreignRegulation(m,raw[..16],DCX.Type.DCX_ZSTD);
        File.WriteAllBytes(dest,bytes);
        Check(m,SFUtil.DecryptNightreignRegulation(dest),"regulation");
    }

    void Messages(BinderFile tar,BinderFile mm,int[] ids) {
        var t=FMG.Read(tar.Bytes); var m=FMG.Read(mm.Bytes);
        var keep=ids.ToHashSet();
        var take=m.Entries.Where(e=>keep.Contains(e.ID)).ToArray();
        Require(take.Select(e=>e.ID).Distinct().Count()==keep.Count,tar.Name);
        var entries=t.Entries.Where(e=>!keep.Contains(e.ID)).Concat(take).OrderBy(e=>e.ID).ToList();
        t.Entries.Clear(); t.Entries.AddRange(entries);
        tar.Bytes=t.Write();
        Require(FMG.Read(tar.Bytes).Entries.Select(e=>(e.ID,e.Text)).SequenceEqual(entries.Select(e=>(e.ID,e.Text))),"Text mismatch "+tar.Name);
    }
    void Talk(BinderFile tar,BinderFile mm) {
        var t=ESD.Read(tar.Bytes); var m=ESD.Read(mm.Bytes);
        foreach(var change in rules.Talk) {
            long g=change[0], id=change[1];
            if(!t.StateGroups.ContainsKey(g)) t.StateGroups[g]=new();
            t.StateGroups[g][id]=m.StateGroups[g][id];
        }
        tar.Bytes=t.Write();
        var check=ESD.Read(tar.Bytes);
        var opt=new JsonSerializerOptions{IncludeFields=true};
        foreach(var (g,states) in t.StateGroups)
            foreach(var (id,state) in states)
                Require(JsonSerializer.Serialize(check.StateGroups[g][id],opt)==JsonSerializer.Serialize(state,opt),"Roundtable state mismatch "+g+"/"+id);
        Console.WriteLine($"  Roundtable {check.StateGroups.Values.Sum(x=>x.Count)} states checked");
    }
    static BND4 ReadMM(string mm,bool shader) {
        if(!shader) return BND4.Read(mm);
        // Daybreak's shader uses a 76-byte DCX wrapper and a zlib stream.
        using var file=File.OpenRead(mm); file.Position=76;
        using var def=new ZLibStream(file,CompressionMode.Decompress);
        var data=new byte[0x3b444e92]; def.ReadExactly(data);
        Require(def.ReadByte()==-1,"Unexpected shader size");
        return BND4.Read(data);
    }
    void Bundle(string k,string tar,string mm,string dest) {
        var t=BND4.Read(tar);
        bool mat=k.StartsWith("material/"),shader=k.StartsWith("shader/");
        var m=ReadMM(mm,shader);
        var replace=rules.Replace.GetValueOrDefault(Leaf(k),[]).ToHashSet();
        string Key(BinderFile f)=>mat?f.Name:Leaf(f.Name);
        var byName=t.Files.ToDictionary(Key);
        var ids=t.Files.Select(f=>f.ID).ToHashSet();
        int next=ids.Max()+1,added=0;
        foreach(var f in m.Files) {
            string name=Leaf(f.Name);
            if(!byName.TryGetValue(Key(f),out var target)) {
                if(!ids.Add(f.ID)) {while(!ids.Add(next)) next++; f.ID=next++; }
                t.Files.Add(f);byName.Add(Key(f),f);added++;continue;
            }
            if(mat) {
                if(!PlayerMaterials.Contains(name)) target.Bytes=f.Bytes;
            } else if(replace.Contains(name)) target.Bytes=f.Bytes;
            else if(k.StartsWith("msg/") && rules.Messages.TryGetValue(name,out var textIDs) && textIDs.Length>0)
                Messages(target,f,textIDs);
            else if(name=="t600001000.esd") Talk(target,f);
        }
        if(shader) Require(added==12,"Shader count");
        if(mat) Require(added==1002,"Material count");
        if(k.StartsWith("script/")) Require(added==34,"Roundtable count");
        Console.WriteLine($"  {t.Files.Count} files, {added} additions");
        // Match the installed compression. The combined shader is the largest file.
        t.Write(dest);
        Check(t,BND4.Read(dest),k);
    }
    void Texture(string k,string tar,string mm,string dest) {
        var t=TPF.Read(tar); var m=TPF.Read(mm);
        foreach(string n in rules.Replace[Leaf(k)]) {
            var index=t.Textures.FindIndex(x=>x.Name==n);
            Require(index>=0,"Missing texture "+n);
            var src=m.Textures.Single(x=>x.Name==n);
            if(n=="SB_MenuIcon_1") PreserveAbilityIcons(t.Textures[index].Bytes,src.Bytes);
            t.Textures[index]=src;
        }
        foreach(var extra in m.Textures.Where(x=>!t.Textures.Any(y=>y.Name==x.Name)).ToArray())
            t.Textures.Add(extra);
        t.Write(dest);
        var check=TPF.Read(dest);
        Require(t.Textures.Select(x=>(x.Name,Hash(x.Bytes))).SequenceEqual(check.Textures.Select(x=>(x.Name,Hash(x.Bytes)))),"Texture mismatch");
    }
    public void Create(string k,string tar,string mm,string dest) {
        Console.WriteLine("Combining "+k);
        if(rules.Relocate.ContainsKey(k)) RelocateFirelink(mm,dest);
        else if(k=="regulation.bin") Regulation(tar,mm,dest);
        else if(k=="action/script/c0000.hks") CombatInput(tar,mm,dest);
        else if(k.StartsWith("chr/c0000")) CombatAnimations(k,tar,mm,dest);
        else if(k.EndsWith(".tpf.dcx")) Texture(k,tar,mm,dest);
        else Bundle(k,tar,mm,dest);
    }
}
