using System;
using System.IO;
using System.Reflection;
using System.Linq;
using DarkwoodAICompanion.Brain;
class OfflineTests {
    static readonly string root=Environment.GetEnvironmentVariable("GAME_DIR");
    static int errors, total;
    static void Check(string test, bool ok, string detail="") {
        total++;
        if (!ok) { ++errors; Console.WriteLine("FAIL "+test+" "+detail); }
    }
    static int Main() {
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
            string name=new AssemblyName(e.Name).Name+".dll";
            foreach(string d in new[]{@"Darkwood_Data\Managed",@"BepInEx\core"}){
                string p=Path.Combine(root,d,name);
                if(File.Exists(p)) return Assembly.LoadFrom(p);
            }
            return null;
        };
        try { Run(); } catch(Exception e) {Console.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);return 2;}
        Console.WriteLine("checks="+total+" failed="+errors);
        return errors==0?0:1;
    }
    const BindingFlags Inst=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Run() {
        foreach(bool zh in new[]{true,false}) {
            foreach(string scenario in new[]{"hand","automatic","bag","none"}){
                var log=new DayLog {Day=1,Revives=(scenario=="hand"||scenario=="automatic")?1:0,RevivedByPlayer=scenario=="hand"?1:0};
                if(scenario=="bag") log.Remembered.Add("帮我打开背包");
                var res=DayConsolidator.Build(log,1,2,zh);
                string thought=res.Last(x=>x.Type==MemoryTypes.Insight).Text;
                Check(scenario+" "+zh,thought.Contains(zh?"他今天把我":"They pulled me")== (scenario=="hand"),thought);
            }
        }
        var brain=new CompanionBrain();
        var type=typeof(CompanionBrain);
        type.GetMethod("AddDialogue",Inst).Invoke(brain,new object[]{true,"profile-A"});
        type.GetField("_lastActionResult",Inst).SetValue(brain,"old-action");
        Check("history loaded",((string)type.GetMethod("BuildRouterHistory",Inst).Invoke(brain,new object[]{"new"})).Contains("profile-A"));
        type.GetMethod("ResetRelationship",Inst).Invoke(brain,new object[]{0.5f});
        Check("reset router",!((string)type.GetMethod("BuildRouterHistory",Inst).Invoke(brain,new object[]{"new"})).Contains("profile-A"));
        Check("reset speech",!((string)type.GetMethod("BuildDialogueHistory",Inst).Invoke(brain,new object[]{true,"new"})).Contains("profile-A"));
        Check("reset last action",string.IsNullOrEmpty((string)type.GetField("_lastActionResult",Inst).GetValue(brain)));
        string Fallback(string text) => CompanionBrain.MatchLocalOrder(text, false);
        string Immediate(string text) => CompanionBrain.MatchLocalOrder(text, true);
        foreach(string text in new[]{"我被打了","刚才那只狗跑了","这雨什么时候停","别撤","别打","不要跟着我","撤？","要不要撤","the dog is attacking me","don't follow me","can you stay here?","stop attacking","先开门再跟着我","我说的是撤退","守门吗","撤 / 跟着我","I'm coming back."}){
            Check("no accidental orders "+text,Fallback(text)=="none",Fallback(text));
            Check("no immediate actions "+text,Immediate(text)=="none",Immediate(text));
        }
        foreach(var pair in new[]{"撤|retreat","快撤！|retreat","撤退。|retreat"," FALL BACK! |retreat","Retreat|retreat","待着|stay","停下|stay","原地待命|stay","stay here|stay","跟着我|follow","跟上|follow","follow me|follow","come back|follow"}){
            var parts=pair.Split('|');
            Check("fast "+parts[0],Immediate(parts[0])==parts[1]);
            Check("fallback "+parts[0],Fallback(parts[0])==parts[1]);
        }
        foreach(var pair in new[]{"打它|attack","守住|guard","去搜物资|scavenge","attack it|attack","watch the door|guard","look around|scavenge"}){
            var parts=pair.Split('|');
            Check("no bypass "+parts[0],Immediate(parts[0])=="none");
            Check("exact fallback "+parts[0],Fallback(parts[0])==parts[1]);
        }
    }
}
