using SoulsFormats;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace MapCompat;

// Daybreak 2.1.9.1. Read all HKX data from the local combined tree.
// The fall controller in these bipeds tries to follow bones from a four-legged rig.
// Keep the project, animation graph, events and every clip from the original actor.
// Replace just the character setup and outer controller with a biped pair.
internal static class EnemyRigs {
    internal record Rig(string Actor, string Source, int Bones, int Neck, int Head, int Root, int Spine,
                        int RightThigh, int RightCalf, int RightFoot, int LeftThigh, int LeftCalf, int LeftFoot,
                        string Input) {
        public string Key => $"chr/{Actor}.behbnd.dcx";
        public string Template => $"chr/{Source}.behbnd.dcx";
    }
    // IDs below are indices in the matching animation skeleton, not the mesh.
    internal static readonly Rig[] All = [
        new("c1310","c6200",165,69,71,7,31,18,19,22,9,10,13,"01f239359cb036550f0d2d806dfa49f2eb7c087d899d30025023df9d220c2a2e"),
        new("c2250","c6200",150,89,91,7,61,28,29,32,9,10,13,"ccf8b9430c71a936c8f2dc0e7d1d69275675cfcbe09257f73aa90a5e03218885"),
        new("c3110","c6200",183,126,127,7,99,33,34,37,9,10,13,"965a7fcf70b02fe196c20ac3c1fb3b7db261b4f3355831fc4841f1473ccb7a46"),
        new("c3120","c6231",83,55,57,7,33,18,19,22,9,10,13,"29410612dc129f23c3a6670aceaeeea7b0e152e88fc632647e02c5dd6479d57f"),
        new("c4540","c8531",131,53,82,1,50,25,26,27,2,3,4,"8bd4c81766616c80f9fcbadaaa19ce46c776c28cfa20ee95111436cd80d48151"),
        new("c6210","c6200",115,72,73,7,39,24,25,29,10,11,15,"2b97f4b5905e19ecbb973fe0178056d1f89245fac0179a104edb5ec771f71821"),
        new("c6220","c6200",124,90,91,7,58,28,29,32,9,10,13,"02b8f1edde0c2462cbee7e4c47e6174930b468e07e2b596c04970619c6894365"),
        new("c6260","c6200",107,68,69,7,39,24,25,29,10,11,15,"02ca7ac9de1cdef93c5b3b1e5ef29b2236424b128f908106546dbf6660c26b78"),
        new("c8330","c6200",126,90,91,7,56,28,29,32,9,10,13,"bb402c6d815692822037cc1e3b2f16f18850d9822c073f88fb2fde28f0d96e52"),
        new("c8410","c6200",88,56,57,7,29,18,19,22,9,10,13,"c96620a2ae8472c7798a2b0f80544edfd199b86726c467987d2b3840fb3b828b"),
        new("c8640","c6200",126,77,78,37,39,24,25,29,10,11,15,"82037252d9cb04c64b285a7d6ef99c6afeacf3125ba1e5d92fbd86a7efeaf1d2"),
    ];
    static void Need(bool ok,string message) {
        if(!ok)throw new InvalidDataException(message);
    }
    static byte[] Rename(byte[] bytes,string from,string to,int count) {
        byte[] a=Encoding.ASCII.GetBytes(from), b=Encoding.ASCII.GetBytes(to);
        Need(a.Length==5 && b.Length==5,"Unexpected character name");
        int pos=0, hits=0;
        while(true) {
            int next=bytes.AsSpan(pos).IndexOf(a);
            if(next<0)break;
            pos+=next;
            b.CopyTo(bytes,pos);
            hits++;
            pos+=a.Length;
        }
        Need(hits==count,"Incorrect number of character references");
        return bytes;
    }
    public static void Write(Rig r,string input,string donor,string output) {
        var source=File.ReadAllBytes(input);
        Need(Convert.ToHexStringLower(SHA256.HashData(source))==r.Input,"Unexpected Daybreak actor "+r.Actor);
        var actor=BND4.Read(source);
        var other=BND4.Read(donor);
        BinderFile Get(BND4 archive,int id)=>archive.Files.Single(f=>f.ID==id);
        var setup=Get(actor,7000400);
        var outer=Get(actor,7000500);
        Need(actor.Files.Count==4 && outer.Bytes.Span.IndexOf("Fall_Twist_Neck"u8)>=0 &&
             outer.Bytes.Span.IndexOf("Fall_Twist_Head"u8)>=0,"Missing fall controller");
        var data=Rename(Get(other,7000400).Bytes.ToArray(),r.Source,r.Actor,4);
        var graph=Rename(Get(other,7000500).Bytes.ToArray(),r.Source,r.Actor,2);
        Need(graph.AsSpan().IndexOf("Behaviors\\c9997"u8)>=0 && graph.AsSpan().IndexOf("Fall_Twist"u8)<0,
             "Unexpected biped controller");
        void Property(int at,int old,int value) {
            Need(BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at))==old && value>=0 && value<r.Bones,
                 "Unexpected twist property "+r.Actor);
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(at),value);
        }
        void Leg(int at,int[] expected,int[] values) {
            for(int i=0;i<3;i++) {
                Span<byte> field=data.AsSpan(at+4*i,2);
                Need(BinaryPrimitives.ReadInt16LittleEndian(field)==expected[i] &&
                     values[i]>=0 && values[i]<r.Bones,"Unexpected IK limb "+r.Actor);
                BinaryPrimitives.WriteInt16LittleEndian(field,checked((short)values[i]));
            }
        }
        if(r.Source=="c8531") {
            // c4540 has no foot targets. Use the matching no-IK graph.
            Need(r.Actor=="c4540" && data.Length==8776 && graph.Length==11124,"Unexpected no-IK setup");
            Property(0x210,-1,r.Neck);Property(0x214,-1,r.Head);
            Property(0x218,-1,r.Root);Property(0x21c,-1,r.Spine);
        } else {
            bool er=r.Source=="c6231";
            Need((er || r.Source=="c6200") && data.Length==(er?11316:11304) &&
                 graph.Length==(er?21776:21628),"Unexpected biped layout");
            int p=er?0x230:0x310;
            Property(p,er?84:92,r.Neck); Property(p+4,er?85:93,r.Head);
            Property(p+8,7,r.Root); Property(p+12,er?50:39,r.Spine);
            // The two targets use bones 4/5/6 and 1/2/3 in every selected rig.
            // The hand IK driver supplies their corresponding actual leg chains.
            Leg(er?0x8a8:0x968,er?[33,34,38]:[24,25,29],[r.RightThigh,r.RightCalf,r.RightFoot]);
            Leg(er?0x908:0x9c8,er?[16,17,21]:[10,11,15],[r.LeftThigh,r.LeftCalf,r.LeftFoot]);
        }
        setup.Bytes=data;
        outer.Bytes=graph;
        actor.Write(output);
        var check=BND4.Read(output);
        Need(check.Files.Count==actor.Files.Count && actor.Files.Zip(check.Files).All(pair=>
            pair.First.ID==pair.Second.ID && pair.First.Name==pair.Second.Name &&
            pair.First.Bytes.Span.SequenceEqual(pair.Second.Bytes.Span)),"Rig readback "+r.Actor);
    }
}
