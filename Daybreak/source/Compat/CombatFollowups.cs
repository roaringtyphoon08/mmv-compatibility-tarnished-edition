using System.Text;
using Fn=HksFile.HksFunction;
using K=HksFile.Constant;

namespace MapCompat;
internal sealed partial class Merge {
    // Only used after verifying the exact pre-upgrade script for this release.
    // Extend the arguments to the original callbacks. Leave animation requests,
    // action priority, input consumption and all normal exits in Tarnished.
    internal const string ActionFile="action/script/c0000.hks";
    static void Followups(string src,string dest){
        var original=File.ReadAllBytes(src);
        var script=HksFile.Read(original);
        Require(script.Write().AsSpan().SequenceEqual(original),"Action input readback");
        const string shot="SwordArtsOneShot", stance="DrawStanceRightAttack";
        const string end="W_SwordArtsOneShotComboEnd", end2=end+"_2";
        const string both="W_SwordArtsOneShotShieldBoth", left="W_SwordArtsOneShotShieldLeft";
        const string heavy="W_DrawStanceRightAttackHeavy";
        Fn Get(string name)=>script.AllFunctions().Single(z=>Encoding.UTF8.GetString(z.Name??[])==name);
        void Extend(string name,string target,int calls,Action<Actions> build){
            Fn f=Get(name);
            var sites=new List<int>();
            int count=target switch{"ExecAttack"=>12,"EvasionCommonFunction"=>9,_=>13};
            for(int i=0;i<f.Code.Count;i++){
                uint z=f.Code[i];
                if(z>>25!=91 || f.Constants[Operand(z)].Text!=target)continue;
                // Muleta checks its effect and held input in scratch registers
                // while the native arts call is still being prepared. Follow
                // the callback's own register through those nested calls.
                int site=f.Code.FindIndex(i+1,v=>v>>25==2 && (v&255)==(z&255));
                Require(site>i && site-i<128 && f.Code[site]==Op(2,z&255,(uint)count,2),name+" arguments");
                if(site-i>=32){
                    Require(target=="ArtsCommonFunction" && f.Constants.Any(k=>k.Num==372)
                        && f.Constants.Any(k=>k.Num==191000) &&
                        f.Code.GetRange(i+1,site-i-1).Where(v=>v>>25==2).All(v=>(v&255)>=(z&255)+count),name+" nested arts arguments");
                }
                sites.Add(site);
            }
            Require(sites.Count==calls && f.Slots<240,name+" call count");
            uint temp=f.Slots;
            f.Slots+=3;
            foreach(int at in sites.AsEnumerable().Reverse()){
                var a=new Actions(f,f.Code[at]&255,temp);
                build(a);
                Insert(f,at,a.Code);
            }
        }
        void Art(string name,Action<Actions> build)=>Extend(name+"_onUpdate","ArtsCommonFunction",1,build);

        // Winged Knight Twin Axes. Only Chain Spin consumes the held L2
        // at 100260/100240. Neck Swipe Stance (79) has no such transition.
        void Spin(Actions a,int stage)=>a.Category(77,()=>{
            a.Held(()=>{
                void Window(){
                    void Next(string evt){
                        if(stage==2)a.ReserveHeavy();
                        a.Event(evt);
                    }
                    a.Effect(100260,()=>Next(end2),
                        ()=>a.Effect(100240,()=>Next(stage==0?end:end2)));
                }
                if(stage==1)Window();else a.Stamina(Window);
            });
        });
        Art(shot,a=>{
            Spin(a,0);
            a.Category(30,()=>{
                // Crucifix of the Mad King chooses among three graph events.
                a.Reset("SwordArtsOneShotComboCategory");
                a.Reset("SwordArtsOneShotShieldCategory");
                a.MadKing(end,both,left);
            });
            a.Category(41,()=>a.SecondLight());
        });
        Art(shot+"ComboEnd",a=>Spin(a,1));
        Art(shot+"ComboEnd_2",a=>Spin(a,2));

        // The original rolling events use EvasionCommonFunction, whose
        // ExecAttack calls otherwise unconditionally clear both arts flags.
        foreach(string roll in new[]{"SwordArtsRolling","SwordArtsRolling_SelfTrans"}){
            Extend(roll+"_onUpdate","EvasionCommonFunction",1,a=>{
                a.Category(28,()=>a.FP(17,()=>{
                    a.Roll(1,end2);a.Roll(2,end);
                },a.LowFP));
                a.Category(27,()=>a.Roll(2,end));
            });
        }
        Extend("EvasionCommonFunction","ExecAttack",2,a=>{
            a.Category(28,()=>a.Match(1,end2,()=>a.RollFlag(1)));
            foreach(int id in new[]{27,28})a.Category(id,()=>a.Match(2,end,()=>a.RollFlag(2)));
        });

        // Friede, Ringed Knight, Twin Princes and Aquamarine.
        // 19921 + held stance already sets the light continuation before
        // this point and takes precedence over Friede's heavy follow-up.
        Art(stance+"Light",a=>{
            a.Category(29,()=>a.UnlessStance(()=>a.Effect(100052,()=>a.Heavy(end))));
            a.Category(32,()=>{
                a.Effect(100050,()=>a.Light(both));
                a.Effect(100051,()=>a.Heavy(heavy));
            });
            a.Category(42,()=>a.Effect(100052,()=>a.Heavy(heavy)));
            a.Category(38,()=>a.FP(5,()=>{
                a.Effect(100050,()=>{a.Light(both,false);a.Heavy(heavy,false);},
                    ()=>a.Effect(100051,()=>{a.Light(left,false);a.Heavy(heavy,false);}));
            },a.SecondAttacks));
            a.Category(389,()=>a.UnlessStance(a.SecondAttacks));
        });
        Art(stance+"Heavy",a=>{
            a.Category(29,()=>a.Effect(100050,()=>a.Heavy(end)));
            a.Category(32,()=>a.Effect(100052,()=>a.Heavy(end)));
            a.Category(38,()=>a.FP(5,()=>{
                a.Effect(100052,()=>a.Heavy(end,false),
                    ()=>a.Effect(100053,()=>a.Heavy(heavy,false)));
            }));
        });
        Art(shot+"ShieldBoth",a=>{
            a.Category(32,()=>{
                a.Effect(100051,()=>a.Light(end2));
                a.Effect(100052,()=>a.Heavy(heavy));
            });
            a.Category(38,()=>a.Effect(100050,()=>a.Light(both),
                ()=>a.Effect(100051,()=>{a.Light(left);a.Heavy(heavy);})));
        });
        Art(shot+"ShieldLeft",a=>a.Category(38,()=>a.FP(5,()=>{
            a.Effect(100050,()=>{a.Light(both);a.Heavy(heavy);},
                ()=>a.Effect(100051,()=>a.Light(left)));
        })));
        // Crystal Blade also has three entry windows on ordinary attacks.
        // The pinned donor and recipient both have these StormRuler clips.
        {
            var f=Get("ExecArtsStance");
            Require(f.Slots==8 && f.Code[199]==Op(2,4,3,1) &&
                f.Constants[Operand(f.Code[186])].Text=="SetSwordArtsPointInfo" &&
                f.Constants[Operand(f.Code[203])].Num==19921,"Crystal Blade entry");
            var a=new Actions(f,0,f.Slots);
            f.Slots+=3;
            a.Category(38,()=>a.FP(8,()=>{
                a.Effect(100054,()=>a.Draw("W_StormRuler_AttackLight1"));
                a.Effect(100055,()=>a.Draw("W_StormRuler_AttackHeavy"));
                a.Effect(100058,()=>a.Draw("W_StormRuler_AttackLight2"));
            }));
            Insert(f,200,a.Code);
        }
        foreach(string entry in new[]{"Heavy","Light1","Light2"}){
            bool strong=entry=="Heavy";
            Art("StormRuler_Attack"+entry,a=>a.Category(38,()=>a.FP(5,()=>{
                a.Effect(strong?100050:100051,()=>{
                    a.Light(strong?both:left,false);a.Heavy(heavy,false);
                });
            },a.SecondAttacks)));
        }
        // Wind Wheel uses the same empty-stamina exit as category 25.
        // Reuse the existing branch without adding any graph states.
        {
            var f=Get("DrawStanceRightLoop_Upper_onUpdate");
            Require(f.Constants[Operand(f.Code[243])].Text=="c_SwordArtsID" &&
                f.Code[245]==Op(4,0,6,354) && f.Constants[98].Num==25 &&
                f.Constants[Operand(f.Code[249])].Num==1001 &&
                f.Constants[Operand(f.Code[255])].Text=="Event_DrawStanceRightEnd","Wind Wheel stamina exit");
            Insert(f,245,[Load(f,f.Slots,K.Number(162)),Op(4,1,6,f.Slots),Branch(2,5)]);
        }
        foreach(string phase in new[]{"Start","Loop"})
            Extend("DrawStanceRight"+phase+"_Upper_onUpdate","ArtsStanceCommonFunction",1,
                a=>a.Category(81,a.SecondLight));

        var output=script.Write();
        var check=HksFile.Read(output);
        Require(check.Write().AsSpan().SequenceEqual(output),"Follow-up readback");
        foreach(var f in check.AllFunctions())
            for(int i=0;i<f.Code.Count;i++)if(f.Code[i]>>25==28){
                int pc=i+1+Operand(f.Code[i])-65535;
                Require(pc>=0&&pc<=f.Code.Count,"Follow-up branch outside callback");
            }
        File.WriteAllBytes(dest,output);
    }

    // Emit fixed-arity HKS calls using three registers above the caller's
    // entire argument list. Nothing in the original frame is scratch space.
    sealed class Actions(Fn f,uint call,uint t){
        public readonly List<uint> Code=[];
        void G(uint r,string name)=>Global(f,Code,r,name);
        void N(uint r,int n)=>Code.Add(Load(f,r,K.Number(n)));
        void S(uint r,string s)=>Code.Add(Load(f,r,K.String(s)));
        void Call(uint args,bool result=false)=>Code.Add(Op(2,t,args+1,result?2u:1u));
        int Later(){Code.Add(0);return Code.Count-1;}
        void Here(int i)=>Code[i]=Branch(i,Code.Count);
        void Test(uint op,uint x,uint y,Action yes,Action? no=null,bool invert=false){
            Code.Add(Op(op,invert?1u:0u,x,y));
            int fail=Later();yes();
            if(no==null){Here(fail);return;}
            int done=Later();Here(fail);no();Here(done);
        }
        public void Category(int id,Action yes){
            G(t,"c_SwordArtsID");N(t+1,id);Test(4,t,t+1,yes);
        }
        public void Match(uint arg,string label,Action yes){
            S(t,label);Test(4,call+arg,t,yes);
        }
        public void UnlessStance(Action yes){
            S(t,"W_DrawStanceRightAttackLight");Test(4,call+1,t,yes,invert:true);
        }
        public void Effect(int id,Action yes,Action? no=null){
            G(t,"env");N(t+1,1116);N(t+2,id);Call(2,true);
            G(t+1,"TRUE");Test(4,t,t+1,yes,no);
        }
        public void Held(Action yes){
            G(t,"env");N(t+1,1108);G(t+2,"ACTION_ARM_L2");Call(2,true);
            N(t+1,0);Test(56,t+1,t,yes);
        }
        public void Stamina(Action yes){
            G(t,"env");N(t+1,1001);Call(1,true);N(t+1,0);Test(56,t+1,t,yes);
        }
        public void FP(int amount,Action yes,Action? no=null){
            G(t,"env");N(t+1,2016);Call(1,true);N(t+1,amount);Test(58,t+1,t,yes,no);
        }
        // ExecAttack takes blend_type before the two flags. ArtsCommonFunction
        // takes it at the end. The two signatures differ by one register here.
        public void RollFlag(uint button)=>G(call+8+button,"TRUE");
        void Enable(uint button)=>G(call+7+button,"TRUE");
        void Pair(uint arg,string name){S(call+arg,name);S(call+arg+4,name);}
        public void Roll(uint button,string name)=>Pair(button+1,name);
        public void Light(string name,bool flag=true){Pair(1,name);if(flag)Enable(1);}
        public void Heavy(string name,bool flag=true){Pair(2,name);if(flag)Enable(2);}
        public void LowFP(){S(call+2,"W_AttackRightLight1");S(call+6,"W_AttackBothLight2");}
        public void SecondLight(){S(call+1,"W_AttackRightLight2");S(call+5,"W_AttackBothLight2");}
        public void SecondAttacks(){
            SecondLight();S(call+2,"W_AttackRightHeavy2Start");S(call+6,"W_AttackBothHeavy2Start");
        }
        public void Event(string name){G(t,"ExecEventAllBody");S(t+1,name);Call(1);}
        public void Draw(string name){
            Event(name);
            G(t,"SetSwordArtsPointInfo");G(t+1,"ACTION_ARM_R1");G(t+2,"TRUE");Call(2);
            G(t,"FALSE");Code.Add(Op(9,t,2,0));
        }
        public void ReserveHeavy(){G(t,"SetSwordArtsPointInfo");G(t+1,"ACTION_ARM_R2");G(t+2,"TRUE");Call(2);}
        public void Reset(string name){G(t,"SetVariable");S(t+1,name);N(t+2,0);Call(2);}
        public void MadKing(string first,string middle,string last){
            G(t,"math");
            int k=f.Constants.Count;Require(k<256,"Mad King field index");
            f.Constants.Add(K.String("random"));
            Code.Add(Op(73,t,t,(uint)k));Code.Add(Op(76,0,0,0));Code.Add(Op(76,0,0,0));
            N(t+1,1);N(t+2,4);Call(2,true);
            N(t+1,1);Test(4,t,t+1,()=>Heavy(first),()=>{
                N(t+1,4);Test(4,t,t+1,()=>Heavy(last),()=>Heavy(middle));
            });
        }
    }
}
