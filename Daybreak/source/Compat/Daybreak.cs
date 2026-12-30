using SoulsFormats;
namespace MapCompat;
internal sealed partial class Merge {
    // Distinct player assets also supplied by Daybreak. Keep Tarnished's conversions.
    static readonly HashSet<string> PlayerMaterials = new(StringComparer.Ordinal) {
        "P[HR_A_0116]_PCHair.matbin",
        "P[HR_A_0116]_PCHair_alpha.matbin",
        "P[HR_A_0117]_Hair_Buzzcut.matbin",
        "P[HR_A_0117]_PCHair.matbin",
        "P[HR_A_0117]_PCHair_Short.matbin",
        "P[HR_A_0118]_PCHair.matbin",
        "P[HR_A_0118]_PCHair_alpha.matbin",
        "P[HR_A_0119]_PCHair.matbin",
        "P[HR_A_0119]_PCHair_02.matbin",
        "P[HR_A_0119]_PCHair_alpha.matbin",
        "P[HR_A_0121]_PCHair.matbin",
        "P[HR_A_0121]_PCHair_alpha.matbin",
        "P[FG_A_5010]_Fabric.matbin"
    };
    void MergePool(string table, PARAM.Row[] vanilla, PARAM.Row[] player, PARAM.Row[] maps, List<PARAM.Row> output) {
        // This build appends entries to an unchanged stock prefix. Daybreak reweights
        // that prefix and adds entries at arbitrary positions. Preserve its order.
        Require(player.Length>=vanilla.Length && Equal(vanilla,player[..vanilla.Length]),"Unexpected weighted list "+table);
        var added=player.Skip(vanilla.Length).ToArray();
        var items=table=="ItemTableParam.param";
        string Key(PARAM.Row r){
            var data=Data(r);
            // Nested item routes may intentionally repeat for different discovery classes.
            if(!items)return BitConverter.ToInt32(data,4).ToString();
            int category=BitConverter.ToInt32(data,4), id=BitConverter.ToInt32(data,8);
            if(category==6)id=rules.Rewards.GetValueOrDefault(id,id);
            return category+"/"+id+"/"+Convert.ToHexString(data.AsSpan(14));
        }
        var existing=maps.Select(Key).ToHashSet();
        output.AddRange(maps);
        foreach(var row in added) if(existing.Add(Key(row)))output.Add(row);
    }
    void PreserveAbilityIcons(byte[] original,byte[] updated){
        // BC7 blocks are 4x4 pixels, 16 bytes. Both layouts have identical
        // bounds for the 24 base icons. The six DLC icons are already identical.
        foreach(var bytes in new[]{original,updated})
            Require(bytes.Length==148+4096*4096 && BitConverter.ToInt32(bytes,128)==98 &&
                BitConverter.ToInt32(bytes,12)==4096 && BitConverter.ToInt32(bytes,16)==4096,"Unexpected BC7 sheet");
        Require(rules.Icons.Length==24,"Ability list mismatch");
        foreach(var box in rules.Icons){
            int x=box[0], y=box[1], w=box[2], h=box[3];
            Require(x>=0 && y>=0 && x%4==0 && y%4==0 && w==h && (w==160||w==210) &&
                x<=4096-w && y<=4096-h,"Invalid ability bounds");
            for(int row=y/4;row<(y+h+3)/4;row++){
                int start=148+(row*1024+x/4)*16;
                Array.Copy(original,start,updated,start,(w+3)/4*16);
            }
        }
    }
    static void RelocateFirelink(string src,string dest){
        var b=BND4.Read(src);
        Require(b.Files.Count==2,"Unexpected Firelink parts");
        foreach(var f in b.Files) {
            Require(f.Name.Contains("WP_A_0636"),"Unexpected Firelink internal name");
            f.Name=f.Name.Replace("WP_A_0636","WP_A_9636");
        }
        b.Write(dest);
        Check(b,BND4.Read(dest),"Firelink model");
    }
}
