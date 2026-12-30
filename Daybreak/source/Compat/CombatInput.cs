using System.Text;
using System.Text.RegularExpressions;
using Fn=HksFile.HksFunction;
using K=HksFile.Constant;

namespace MapCompat;
internal sealed partial class Merge {
    // Keep the compiled Tarnished script. Only insert conditions for private
    // categories present in the supported Daybreak source. Never import its globals.
    static uint Op(uint op,uint a,uint b,uint c)=>op<<25|b<<17|c<<8|a;
    static uint Bx(uint op,uint a,int b)=>op<<25|(uint)b<<8|a;
    static int Operand(uint z)=>(int)(z>>8&131071);
    static uint Branch(int from,int to){
        int n=65535+to-from-1; Require(n is >=0 and <131072,"Action jump range");
        return Bx(28,0,n);
    }
    static uint Load(Fn f,uint r,K value){
        int i=f.Constants.Count; f.Constants.Add(value);return Bx(25,r,i);
    }
    static void Global(Fn f,List<uint> p,uint r,string name){
        int i=f.Constants.FindIndex(k=>k.Text==name);
        if(i<0){i=f.Constants.Count;f.Constants.Add(K.String(name));}
        p.Add(Bx(91,r,i));p.Add(Bx(76,20,f.Constants.Count));f.Constants.Add(K.Nil());f.Constants.Add(K.Nil());
    }
    static void Insert(Fn f,int at,List<uint> p){
        int Shift(int n)=>n<at?n:n+p.Count;
        for(int i=0;i<f.Code.Count;i++){
            uint z=f.Code[i];Require(z>>25 is not (62 or 63),"Unexpected loop");
            if(z>>25!=28)continue;
            int dest=i+1+Operand(z)-65535;
            f.Code[i]=Branch(Shift(i),dest==at?at:Shift(dest));
        }
        f.Lines.InsertRange(at,Enumerable.Repeat(f.Lines[at],p.Count));
        f.Code.InsertRange(at,p);f.U3+=p.Count;
        foreach(var l in f.Locals){l.Start=Shift(l.Start);l.End=Shift(l.End);}
    }
    static void CombatInput(string tar,string mm,string dest){
        var src=File.ReadAllText(mm);
        Require(src.Contains("function ContainDs3Dual(")&&src.Contains("function DS3Dual()")&&src.Contains("sp_kind == 647"),"Daybreak input definition");
        var bytes=File.ReadAllBytes(tar);var script=HksFile.Read(bytes);
        Require(script.Write().AsSpan().SequenceEqual(bytes),"Tarnished script readback");
        Fn Get(string name)=>script.AllFunctions().Single(f=>Encoding.UTF8.GetString(f.Name??[])==name);
        // A missing category table can abort the skill request before the
        // animation plays. A missing retrieval triple can strand the upper body
        // after release. Populate only private entries in the existing tables.
        int[] arts=[26,27,28,29,30,31,32,33,34,35,38,39,40,41,42,43,44,45,46,47,48,
            77,78,79,80,81,82,83,84,85,86,87,120,121,145,161,162,163,164,290,383,386,387,389];
        {
            var f=script.Main;var p=new List<uint>();
            Require(f.Slots>=6,"Initializer registers");
            void Assign(int id,int[] values){
                p.Add(Load(f,1,K.Number(id)));p.Add(Op(52,2,(uint)values.Length,0));
                for(int i=0;i<values.Length;i++)p.Add(Load(f,(uint)(3+i),K.Number(values[i])));
                p.Add(Op(64,2,(uint)values.Length,1));p.Add(Op(16,0,1,2));
            }
            void Placement(string table,int[] ids){
                var body=src.Split("\n"+table+" = {").Last().Split("\n}")[0];
                var entries=Regex.Matches(body,@"\[(\d+)\]\s*=\s*\{((?:TRUE|FALSE)[, A-Z]+)\}")
                    .ToDictionary(m=>int.Parse(m.Groups[1].Value),m=>m.Groups[2].Value.Split(',').Select(z=>z.Trim() switch{
                        "TRUE"=>1,"FALSE"=>0,_=>throw new InvalidDataException(table)}).ToArray());
                Global(f,p,0,table);
                foreach(int id in ids){
                    // Daybreak omits the alternate rapier stance (86). Match 85.
                    int from=id==86?85:id;
                    Require(entries.TryGetValue(from,out var v)&&v.Length==3,table+" "+id);
                    Assign(id==176?183:id,v!);
                }
            }
            Placement("SwordArtPutOppositeWeapon",arts);
            Placement("MagicPutOppositeWeapon",[176]);
            Global(f,p,0,"SwordArtsCategory");
            foreach(int id in arts)Assign(id,id==80?[0,45]:[0]);
            f.Code.InsertRange(0,p);f.Lines.InsertRange(0,Enumerable.Repeat(f.LineBegin,p.Count));
            f.U3+=p.Count;
            foreach(var l in f.Locals){l.Start+=p.Count;l.End+=p.Count;}
        }
        void Classify(string name,params int[] ids){
            var f=Get(name);var p=new List<uint>();
            Require(f.Params==1 && f.Slots>=2,name);
            foreach(int id in ids){
                Require(src.Contains("arts_id == "+id),"Daybreak skill category "+id);
                if(f.Constants.Any(k=>k.Num==id))continue;
                p.Add(Load(f,1,K.Number(id)));p.Add(Op(4,0,0,1));p.Add(Bx(28,0,65538));
                Global(f,p,1,"TRUE");p.Add(Op(9,1,2,0));
            }
            Insert(f,0,p);
        }
        Classify("IsStanceArts",26,29,32,38,42,43,47,79,80,81,85,86,162,385,389);
        Classify("IsRollingArts",27,28,162);
        Classify("IsArrowStanceArts",80);
        Classify("IsAttackStanceArts",385);
        int[] paired=[640,647,637,639,677,678,983,627,635];
        // Test the already resolved special category before Tarnished's Rellana
        // branch. Its five-stage callbacks are deliberately left unchanged.
        int Match(Fn f)=>Enumerable.Range(0,f.Code.Count-2).Single(i=>f.Code[i]>>25==25 &&
            f.Constants[Operand(f.Code[i])].Num==249 && f.Code[i+1]>>25==4 && f.Code[i+2]>>25==28);
        foreach(string name in new[]{"GetAttackRequest","IsEnableGuard","ExecAttack","AttackBothLeft3_onUpdate"}){
            var f=Get(name);int at=Match(f);
            var load=f.Code[at];uint temp=load&255;uint value=f.Code[at+1]>>17&255;
            Require(f.Code[at+1]==Op(4,0,value,temp),name+" category test");
            var p=new List<uint>();var success=new List<int>();
            foreach(int id in paired){
                p.Add(Load(f,temp,K.Number(id)));p.Add(Op(4,1,value,temp));success.Add(p.Count);p.Add(0);
            }
            p.Add(0);int miss=p.Count-1;
            foreach(int pc in success)p[pc]=Branch(pc,p.Count);
            if(name=="ExecAttack"){
                // Native handling only recognizes the first two left-chain labels.
                // Preserve the explicit third stage, then enter native event dispatch.
                Require(f.Constants[Operand(f.Code[at+6])].Text=="W_AttackBothLeft3" &&
                    f.Constants[Operand(f.Code[at+17+2])].Text=="W_AttackBothLeftDash" && f.Code[at+32]>>25==91,name);
                foreach(string label in new[]{"W_AttackBothLeft1","W_AttackBothLeft2","W_AttackBothLeft3","W_AttackBothLeftDash"}){
                    p.Add(Load(f,temp,K.String(label)));p.Add(Op(4,1,2,temp));p.Add(0);
                }
                int native=p.Count;p.Add(0);
                for(int pc=miss+3;pc<native;pc+=3)p[pc]=Branch(pc,p.Count+32);
                p[native]=Branch(native,p.Count+17);
            }else if(name=="AttackBothLeft3_onUpdate"){
                // Onikiri's next L1 goes back to the first paired slash.
                Require(f.Code[31]>>25==25 && f.Constants[Operand(f.Code[31])].Text=="W_AttackBothLeft2" &&
                    f.Code[40]==Op(2,0,10,2),name);
                for(int q=27;q<=40;q++)p.Add(q==31?Load(f,3,K.String("W_AttackBothLeft1")):f.Code[q]);
                p.Add(Op(9,0,1,0));
            }else{
                // Enter the existing ATTACK_REQUEST_BOTH_LEFT / guard-false return.
                Require(f.Constants[Operand(f.Code[at+3])].Text==(name=="GetAttackRequest"?"ATTACK_REQUEST_BOTH_LEFT":"FALSE"),name);
                p.Add(Bx(28,0,65538));
            }
            p[miss]=Branch(miss,p.Count);
            Insert(f,at,p);
        }
        // The paired TAE events test effects 100065 (single) and 100066 (both).
        // Daybreak supplies both condition rows. Keep other player effects intact.
        {
            var f=Get("Update");var p=new List<uint>();
            Require(f.Slots>=3,"Update register window");
            void G(uint r,string s)=>Global(f,p,r,s);
            void Num(uint r,int i)=>p.Add(Load(f,r,K.Number(i)));
            void Act(int cmd,int value){G(0,"act");Num(1,cmd);Num(2,value);p.Add(Op(2,0,3,1));}
            int Pending(){int n=p.Count;p.Add(0);return n;}
            void Here(int pc)=>p[pc]=Branch(pc,p.Count);
            G(0,"c_Style");G(1,"HAND_LEFT_BOTH");p.Add(Op(4,0,0,1));int right=Pending();
            G(2,"HAND_LEFT");int hand=Pending();Here(right);G(2,"HAND_RIGHT");Here(hand);
            G(0,"env");Num(1,345);p.Add(Op(2,0,3,2));
            var uses=new List<int>();
            foreach(int id in new[]{640,647,637,639,677,678,983,635,989}){
                Num(1,id);p.Add(Op(4,1,0,1));uses.Add(Pending());
            }
            Act(9001,100065);Act(9001,100066);int exit=Pending();
            foreach(int pc in uses)Here(pc);
            G(0,"c_Style");G(1,"HAND_LEFT_BOTH");p.Add(Op(4,1,0,1));int left=Pending();
            G(1,"HAND_RIGHT_BOTH");p.Add(Op(4,1,0,1));int both=Pending();
            Act(2002,100065);Act(9001,100066);int end=Pending();
            Here(left);Here(both);Act(2002,100066);Act(9001,100065);Here(end);Here(exit);
            Insert(f,0,p);
        }
        var result=script.Write();var check=HksFile.Read(result);
        Require(result.AsSpan().SequenceEqual(check.Write()),"Compiled combat script readback");
        foreach(var f in check.AllFunctions()){
            for(int i=0;i<f.Code.Count;i++)if(f.Code[i]>>25==28){
                int pc=i+1+Operand(f.Code[i])-65535;
                Require(pc>=0&&pc<=f.Code.Count,"Action branch outside callback");
            }
        }
        File.WriteAllBytes(dest,result);
    }
}
