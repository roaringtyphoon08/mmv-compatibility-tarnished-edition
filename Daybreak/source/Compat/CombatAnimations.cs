using SoulsFormats;
using HKLib.hk2018;
using HKLib.Reflection.hk2018;
using HKLib.Serialization.hk2018.Binary;

namespace MapCompat;
internal sealed partial class Merge {
    // Physical clips, timed actions, and behavior selectors are different resources.
    // Import only private banks used by Daybreak's players. Never replace player
    // skeletons, variables, events, state machines, or any Tarnished action.
    static bool PrivateBank(int b) => b is 70 or 71 or 72 or 80 or 282 or 283 or 284 or 290 or 291
        or >=461 and <=465 or 576 or >=626 and <=649 or >=677 and <=687 or >=720 and <=723
        or 745 or >=761 and <=764 or 890 or >=980 and <=989;
    static int TargetBank(int b)=>b==576?583:b;
    static int ClipBank(string? name) => name?.Length>=11 && name[0]=='a' && name[4]=='_' &&
        int.TryParse(name.AsSpan(1,3),out int b)?b:-1;
    static string Key(int bank,long id)=>$"a{bank:D3}_{id:D6}";
    static void CombatAnimations(string key,string tar,string mm,string dest){
        var t=BND4.Read(tar);var m=BND4.Read(mm);
        var used=t.Files.Select(f=>f.ID).ToHashSet();
        var names=t.Files.Select(f=>Leaf(f.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        void Add(BinderFile f){
            Require(used.Add(f.ID)&&names.Add(Leaf(f.Name)),"Player bank collision "+f.Name);
            t.Files.Add(f);
        }
        if(key=="chr/c0000.anibnd.dcx"){
            foreach(var f in m.Files.Where(f=>f.Name.EndsWith(".tae"))){
                int bank=f.ID-5000000;
                if(!PrivateBank(bank))continue;
                var a=TAE.Read(f.Bytes);
                Require(a.Animations.Count>0 && a.Animations.Select(z=>z.ID).Distinct().Count()==a.Animations.Count,f.Name);
                if(bank==576){
                    Require(a.Animations.All(z=>z.MiniHeader is TAE.Animation.AnimMiniHeader.Standard h &&
                        h.ImportsHKX && h.ImportHKXSourceAnimID/1000000==402),"Soul Dregs physical source");
                    f.ID=5000583; f.Name=f.Name.Replace("a576.tae","a583.tae");
                    a.ID=583;f.Bytes=a.Write();
                    Require(TAE.Read(f.Bytes).ID==583,"Soul Dregs relocation");
                }
                Add(f);
            }
            foreach(int b in new[]{461,462,463,464,465,583,647,648})Require(used.Contains(5000000+b),"Missing action "+b);
        } else if(key=="chr/c0000_a6x.anibnd.dcx"){
            static BinderFile Comp(BND4 b)=>b.Files.Single(z=>z.Name.EndsWith(".compendium"));
            Require(Comp(t).Bytes.Span.SequenceEqual(Comp(m).Bytes.Span),"Player clip compendium");
            foreach(var f in m.Files.Where(z=>z.Name.EndsWith(".hkx"))){
                int bank=ClipBank(Leaf(f.Name));
                if(bank!=576&&PrivateBank(bank))Add(f);
            }
            foreach(string clip in new[]{"a648_040000","a647_034000","a647_034010","a647_034020","a647_040050","a647_040060","a647_040070"})
                Require(names.Contains(clip+".hkx"),"Missing paired clip "+clip);
        } else {
            Require(key=="chr/c0000.behbnd.dcx",key);
            AddRoutes(t.Files.Single(f=>f.ID==7000500),m.Files.Single(f=>f.ID==7000500),Path.Combine(Path.GetDirectoryName(mm)!,"c0000.anibnd.dcx"));
        }
        if(!key.EndsWith(".behbnd.dcx"))t.Files.Sort((a,b)=>a.ID.CompareTo(b.ID));
        t.Write(dest);Check(t,BND4.Read(dest),key);
    }
    static void AddRoutes(BinderFile target,BinderFile donor,string dayActions){
        var keys=new HashSet<string>();
        foreach(var f in BND4.Read(dayActions).Files.Where(z=>z.Name.EndsWith(".tae")&&PrivateBank(z.ID-5000000)))
            foreach(var a in TAE.Read(f.Bytes).Animations)keys.Add(Key(f.ID-5000000,a.ID));
        var ser=new HavokBinarySerializer(HavokTypeRegistry.Load(Path.Combine(AppContext.BaseDirectory,"Res/HavokTypeRegistryNightreign.xml")));
        IHavokObject[] Decode(BinderFile b)=>ser.ReadAllObjects(new MemoryStream(b.Bytes.ToArray())).ToArray();
        byte[] Encode(IHavokObject obj){using var mem=new MemoryStream();ser.Write(obj,mem);return mem.ToArray();}
        var ours=Decode(target);var theirs=Decode(donor);var canonical=Encode(ours[0]);
        var ns=ours.OfType<hkbBehaviorGraphStringData>().Single();
        var ds=theirs.OfType<hkbBehaviorGraphStringData>().Single();
        var start=ns.m_animationNames.Count;
        string prefix=ns.m_animationNames.First(p=>p!=null&&p.Contains("hkx\\"))!;
        prefix=prefix[..(prefix.IndexOf("hkx\\",StringComparison.Ordinal)+4)];
        var selectors=ours.OfType<CustomManualSelectorGenerator>().ToLookup(s=>(s.m_name,s.m_animId));
        var before=new Dictionary<CustomManualSelectorGenerator,int>();
        var renamed=new Dictionary<hkbClipGenerator,string?>();
        var imports=new List<(string?,int,string)>();
        var bindings=new HashSet<hkbVariableBindingSet>();
        foreach(var s in theirs.OfType<CustomManualSelectorGenerator>()){
            var matches=selectors[(s.m_name,s.m_animId)].ToArray();
            if(matches.Length!=1)continue;
            var dst=matches[0];
            foreach(var c in s.m_generators.OfType<hkbClipGenerator>()){
                var name=c.m_animationName;
                // The donor reuses clip objects across whole-body and upper-body selectors.
                if(name==null||!(keys.Contains(name)||ClipBank(name)==583&&keys.Contains("a576"+name[4..])))continue;
                if(ClipBank(name)==576)name="a583"+name[4..];
                var old=dst.m_generators.OfType<hkbClipGenerator>().FirstOrDefault(o=>o.m_animationName==name);
                if(old!=null){
                    // Unused base-game spell selectors may already have a placeholder.
                    if(!renamed.ContainsKey(old))renamed.Add(old,old.m_name);
                    old.m_name=name+".hkx";
                    continue;
                }
                Require((c.m_triggers?.m_triggers.Count??0)==0,"Player clip triggers "+name);
                if(c.m_variableBindingSet!=null && bindings.Add(c.m_variableBindingSet))
                    foreach(var bind in c.m_variableBindingSet.m_bindings){
                        Require(bind.m_bindingType==hkbVariableBindingSet.Binding.BindingType.BINDING_TYPE_VARIABLE,"Player clip binding");
                        string variable=ds.m_variableNames[bind.m_variableIndex]!;
                        int idx=ns.m_variableNames.IndexOf(variable);
                        Require(idx>=0,"Missing player variable "+variable);
                        bind.m_variableIndex=idx;
                    }
                string path=prefix+name[..4]+"\\"+name+".hkx";
                int id=ns.m_animationNames.IndexOf(path);
                if(id<0){id=ns.m_animationNames.Count;ns.m_animationNames.Add(path);}
                c.m_name=name+".hkx"; c.m_animationName=name; c.m_animationInternalId=checked((short)id);
                before.TryAdd(dst,dst.m_generators.Count);
                dst.m_generators.Add(c);imports.Add((dst.m_name,(int)dst.m_animId,name));
            }
        }
        target.Bytes=Encode(ours[0]);
        foreach(var (dst,num) in before)dst.m_generators.RemoveRange(num,dst.m_generators.Count-num);
        foreach(var (clip,name)in renamed)clip.m_name=name;
        ns.m_animationNames.RemoveRange(start,ns.m_animationNames.Count-start);
        Require(Encode(ours[0]).AsSpan().SequenceEqual(canonical),"Player graph undo");
        var check=Decode(target);
        var strings=check.OfType<hkbBehaviorGraphStringData>().Single().m_animationNames;
        var actual=new HashSet<(string?,int,string)>();
        foreach(var s in check.OfType<CustomManualSelectorGenerator>())
            foreach(var c in s.m_generators.OfType<hkbClipGenerator>()){
                var n=c.m_animationName;
                if(n==null||c.m_name!=n+".hkx"||c.m_animationInternalId<0||c.m_animationInternalId>=strings.Count)continue;
                if(strings[c.m_animationInternalId]?.EndsWith("\\"+n+".hkx")==true)actual.Add((s.m_name,(int)s.m_animId,n));
            }
        Require(imports.All(actual.Contains),"Player graph readback");
        foreach(string n in new[]{"a647_034000","a647_034010","a647_034020","a647_040050","a647_040060","a647_040070","a648_040000","a648_040005"})
            Require(actual.Any(k=>k.Item3==n),"Missing paired selector "+n);
        foreach(int b in new[]{461,462,463,464,465,583})foreach(int code in new[]{45000,45010,45100,45110})
            Require(actual.Any(k=>k.Item3==Key(b,code)&&k.Item1!.EndsWith("_Upper")) &&
                    actual.Any(k=>k.Item3==Key(b,code)&&!k.Item1!.EndsWith("_Upper")),"Missing cast selector "+Key(b,code));
        Console.WriteLine($"  {imports.Count} player routes, {renamed.Count} selector names checked, original graph restored for comparison.");
    }
}
