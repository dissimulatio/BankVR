using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using BankVR;

// Standalone test executable. Uses the same four C# classes as the terminal.
class ScenarioRegression
{
    static ScenarioData data;
    static int checks;
    static void Check(bool value,string label)
    {
        if(!value)throw new Exception(label);
        checks++;Console.WriteLine("PASS  "+label);
    }
    static void Fill(ScenarioManager m)
    {
        foreach(var id in m.FieldIds)m.Draft(id,data.Answers[id]["expected"]);
    }
    static void Finish(ScenarioManager m,bool correct=true)
    {
        int count=0;
        while(!m.Done)
        {
            if(++count>40)throw new Exception("Cycle");
            if(correct)Fill(m);
            if(!m.Commit(m.Part,!correct))throw new Exception(m.Part);
        }
    }
    static void Main(string[] args)
    {
        data=ScenarioData.FromDirectory(args[0]);
        Check(data.Fields.Count==data.Answers.Count && data.Docs.Count==41,"schema / resources / unique fields");
        var m=ScenarioManager.Start(data,"training");Check(m.Part=="S01a" && m.CanRead("D01"),"entry");
        Check(!m.CanRead("D13") && !m.CanRead("D22") && !m.Documents("D13").Any() && !m.Documents("answers").Any(),"search / direct access");
        Check(!m.Commit(m.Part),"empty form requires explicit skip");
        int parts=0;
        while(!m.Done)
        {
            string pid=m.Part;Fill(m);
            if(pid=="S04a")Check(!m.CanRead("D11"),"client reply gated");
            if(pid=="S05a")Check(m.CanRead("D07") && m.CanRead("D08"),"two evidence documents");
            if(pid=="S06b")Check(m.CanRead("D13") && !m.CanRead("D27"),"third party gate");
            if(pid=="S08b")Check(!m.CanRead("D19") && m.State["events"]["E22"]==null && ((string)m.State["time"]).StartsWith("2026-11-17"),"next day isolated");
            if(pid=="S09a")Check(m.CanRead("D19") && !m.CanRead("D29"),"consent before signature check");
            if(pid=="S09b")Check(m.CanRead("D29") && !m.CanRead("D20"),"signature result");
            Check(m.Commit(pid) && !m.Commit(pid),"single commit "+pid);parts++;
        }
        Check(parts==17 && m.Total()==100 && m.CanRead("D22"),"complete main");
        Check(((string)m.State["authored"]["S12a"]).Contains("5200000") && !((string)m.State["authored"]["S12a"]).Contains("{{"),"authored conclusion substitution");
        var empty=ScenarioManager.Start(data,"exam");Check(empty.Hint("S01a-1",1)=="","exam hides early review");
        Finish(empty,false);Check(empty.Total()==0,"empty and skipped");
        var wrong=ScenarioManager.Start(data,"exam");
        while(!wrong.Done)
        {
            foreach(var id in wrong.FieldIds)
            {
                var a=data.Answers[id];var options=data.Fields[id]["options"] as JObject;
                wrong.Draft(id,(string)a["rule"]=="number"?(JToken)new JValue("-100"):new JArray(options.Properties().Select(p=>p.Name).Except(ScenarioData.Ids(a["expected"])).Take(1)));
            }
            wrong.Commit(wrong.Part,true);
        }
        Check(wrong.Total()==0,"wrong choices");
        Check(ScoreManager.Fraction(data,"S04a-1",new JArray("1","2","4"))*7==5.25m,"partial multiple");
        Check(ScoreManager.Fraction(data,"S04a-1",new JArray("1","2","3","4","5","6"))*7==3.5m,"T23 published rubric");
        Check(ScoreManager.Fraction(data,"S02a-4","76,92")==1 && ScoreManager.Fraction(data,"S02a-4","76.92")==1 && ScoreManager.Fraction(data,"S02a-5","113 333,33")==1,"decimal input");
        var attempt=ScenarioManager.Start(data,"training");
        while(attempt.Part!="S04a"){Fill(attempt);attempt.Commit(attempt.Part);}
        attempt.Draft("S04a-1",new JArray("3"));attempt.Commit(attempt.Part);
        Check(attempt.CanRead("D11") && attempt.State["service"]["S04a-1"]!=null,"wrong continuation");
        while(attempt.Part!="S11a"){Fill(attempt);attempt.Commit(attempt.Part);}
        attempt.Draft("S11a-1",new JArray("1"));Check(((JObject)attempt.State["critical"]).Count==0,"draft is reversible");
        string scratch=Path.Combine(Path.GetTempPath(),"bankvr-test-"+Guid.NewGuid().ToString("N"));
        var store=new ResultManager(scratch);store.Save(attempt);
        var resumed=store.Read(data).Single();Check((string)resumed.State["drafts"]["S11a-1"][0]=="1","draft restored");
        resumed.Commit("S11a");Check(resumed.State["critical"]["C01"]!=null,"confirmed critical");
        resumed.Correct("S11a-1",data.Answers["S11a-1"]["expected"]);resumed.Hint("S11a-1",3);resumed.Hint("S11a-1",3);
        Check((string)resumed.State["first"]["S11a-1"][0]=="1" && resumed.State["corrections"]["S11a-1"]!=null && ((JObject)resumed.State["hints"]).Count==1,"first retained / correction / distinct hints");
        Finish(resumed);store.Save(resumed);var reloaded=store.Read(data).Single();
        Check(reloaded.Done && reloaded.Total()==89 && ResultManager.Summary(reloaded).Contains("повторное изучение"),"completed report persisted");
        File.WriteAllText(Directory.GetFiles(scratch,"*.0.json").Single(),"{");
        Check(store.Read(data).Single().Part=="S11a","previous snapshot recovered");
        foreach(var f in Directory.GetFiles(scratch))File.Delete(f);Directory.Delete(scratch);
        foreach(var scope in new[]{"X01","V01","V02"})
        {
            var v=ScenarioManager.Start(data,"exam",scope,m);
            if(scope=="V01")Check(v.CanRead("D06") && v.CanRead("D31") && !v.CanRead("D17") && !v.CanRead("D22"),"negative receipt isolation");
            if(scope=="V02")Check(v.CanRead("D40") && !v.CanRead("D18") && !v.CanRead("D19") && !v.CanRead("D29"),"missing consent");
            if(scope=="X01")Check(v.CanRead("D25") && v.CanRead("D13") && !v.CanRead("D34"),"X01 explicit inheritance");
            Finish(v,scope!="X01");Check(v.Done && m.Total()==100 && (scope=="V01"?v.CanRead("D32"):true),"separate report "+scope);
        }
        var demo=ScenarioManager.Start(data,"demo");int n=0;
        while(!demo.Done){Check(demo.Documents().Any() && demo.FieldIds.Any(),"demo preload "+demo.Part);Fill(demo);demo.Commit(demo.Part);n++;}
        Check(n==5 && demo.Scope=="demo" && demo.Total()==100 && m.Total()==100,"demo distinct");
        Check((string)demo.State["sessionId"]!=(string)m.State["sessionId"],"distinct sessions");
        var critical=ScenarioManager.Start(data,"training");
        while(!critical.Done){
            Fill(critical);
            if(critical.Part=="S11a")critical.Draft("S11a-1",new JArray("1"));
            critical.Commit(critical.Part);
        }
        Check(critical.Total()==96 && critical.State["critical"]["C01"]!=null,"T05 sole disclosure 96/100");
        var badVersion=(JObject)m.State.DeepClone();badVersion["version"]="0.9";
        bool rejected=false;try{new ScenarioManager(data,badVersion);}catch(InvalidDataException){rejected=true;}
        Check(rejected,"incompatible snapshot rejected");
        var order=(JArray)data.Answers["S08a-5"]["expected"];
        Check(ScoreManager.Fraction(data,"S08a-5",new JArray(order.First))==1m/order.Count,"partial ordered sequence");
        var x01=ScenarioManager.Start(data,"exam","X01",m);
        while(x01.Part!="X01c"){Fill(x01);x01.Commit(x01.Part);}
        Check(x01.State["events"]["EX05"]!=null && x01.State["events"]["EX12"]!=null && ((string)x01.State["time"]).Contains("10:50"),"separate decisions at 10:48 / 10:50");
        Check(!x01.CanRead("D37") && !x01.CanRead("D38"),"refusal review gate");
        var early=ScenarioManager.Start(data,"exam");bool denied=false;
        try{ScenarioManager.Start(data,"exam","V01",early);}catch(InvalidOperationException){denied=true;}
        Check(denied,"variants gated by main report");
        Check(!early.Correct("S01a-1",new JArray("2")),"exam corrections disabled");
        Console.WriteLine(checks+" assertions passed");
    }
}
