using SoulsFormats;
using System.Text;

namespace MapCompat;
internal sealed partial class Merge {
    internal const string WeaponLayout="menu/21_common_dlc01_h.sblytbnd.dcx";
    // The common pack already uses 12263-5 for the three perfume bottles.
    // Give the swords their own names in Daybreak's DLC sheet. Keep every
    // texture and rectangle in place, including the separate 522xx entries.
    static readonly (int weapon,ushort before,ushort after)[] SwordImages=[
        (4120000,12263,12380), (3560000,12264,12381), (2160000,12265,12382)
    ];
    internal static void FinishPlayerData(string key,string src,string dest,bool iconsApplied=false){
        if(key==ActionFile){Followups(src,dest);return;}
        if(key==WeaponLayout){
            var binder=BND4.Read(src);
            var sheet=binder.Files.Single(f=>Leaf(f.Name)=="MoreWeapons.layout");
            var bytes=sheet.Bytes.ToArray();
            foreach(var (_,before,after) in SwordImages){
                var from=Encoding.ASCII.GetBytes("MENU_ItemIcon_"+before+".png");
                var to=Encoding.ASCII.GetBytes("MENU_ItemIcon_"+after+".png");
                int pos=bytes.AsSpan().IndexOf(from);
                Require(pos>=0 && bytes.AsSpan().LastIndexOf(from)==pos &&
                    from.Length==to.Length && bytes.AsSpan().IndexOf(to)<0,"Unexpected sword atlas "+before);
                to.CopyTo(bytes,pos);
            }
            sheet.Bytes=bytes;
            binder.Write(dest);
            Check(binder,BND4.Read(dest),key);
            return;
        }
        Require(key=="regulation.bin","Unexpected icon target "+key);
        var raw=File.ReadAllBytes(src);
        var reg=SFUtil.DecryptNightreignRegulation(raw);
        void Patch(string name,int offset,int length,(int id,ushort original,ushort replacement)[] changes){
            var file=reg.Files.Single(f=>Leaf(f.Name)==name);
            var param=Parse(file);
            Require(param.DetectedSize==length,"Icon row size "+name);
            foreach(var (id,original,replacement) in changes){
                var data=Data(param.Rows.Single(r=>r.ID==id));
                Require(BitConverter.ToUInt16(data,offset)==original,"Unexpected icon for "+id);
                BitConverter.TryWriteBytes(data.AsSpan(offset),replacement);
            }
            file.Bytes=param.Write();
        }
        if(!iconsApplied){
            Patch("EquipParamWeapon.param",190,680,SwordImages);
            // Neither mod includes 29800 or 29801. Use native Spinning Slash
            // and Night-and-Flame Stance, leaving both skill actions intact.
            Patch("SwordArtsParam.param",26,60,[(137,29800,8303),(139,29801,8519)]);
        }
        // Apply here to keep v6 and v7 valid as local upgrade sources.
        var armor=reg.Files.Single(f=>Leaf(f.Name)=="EquipParamProtector.param");
        var parts=Parse(armor);
        HideDragonSkin(parts.Rows,5081000,7190);
        armor.Bytes=parts.Write();
        File.WriteAllBytes(dest,SFUtil.EncryptNightreignRegulation(reg,raw[..16],DCX.Type.DCX_ZSTD));
        Check(reg,SFUtil.DecryptNightreignRegulation(dest),key);
    }
}
