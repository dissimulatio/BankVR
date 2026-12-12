using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace BankVR
{
    // Alternating complete snapshots. A damaged or interrupted write leaves the previous slot intact.
    public sealed class ResultManager
    {
        readonly string root;
        public ResultManager(string path){root=path;Directory.CreateDirectory(root);}
        public void Save(ScenarioManager session)
        {
            var s=session.State;string id=(string)s["sessionId"];
            if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("sessionId");
            long revision=((long?)s["revision"]??0)+1;
            string dest=Path.Combine(root,id+"."+(revision%2)+".json");
            var previousRevision=s["revision"]?.DeepClone();
            var previousDate=s["savedUtc"]?.DeepClone();
            try {
                s["revision"]=revision;
                s["savedUtc"]=DateTime.UtcNow.ToString("o");
                using(var fs=new FileStream(dest,FileMode.Create,FileAccess.Write,FileShare.None))
                using(var w=new StreamWriter(fs))
                {w.Write(s.ToString(Formatting.None));w.Flush();fs.Flush(true);}
            } catch {
                if(previousRevision==null)s.Remove("revision");else s["revision"]=previousRevision;
                if(previousDate==null)s.Remove("savedUtc");else s["savedUtc"]=previousDate;
                throw;
            }
        }
        public List<ScenarioManager> Read(ScenarioData d)
        {
            var sessions=new Dictionary<string,ScenarioManager>();
            foreach(var path in Directory.EnumerateFiles(root,"*.json").OrderByDescending(File.GetLastWriteTimeUtc))
            {
                try
                {
                    var m=new ScenarioManager(d,(JObject)ScenarioData.Parse(File.ReadAllText(path)));var id=(string)m.State["sessionId"];
                    var state=m.State;
                    if(state["revision"]?.Type!=JTokenType.Integer)continue;
                    long revision=(long)state["revision"];
                    if(revision<1 || revision==long.MaxValue)continue;
                    var seconds=state["activeSeconds"];
                    if(seconds?.Type!=JTokenType.Integer && seconds?.Type!=JTokenType.Float)continue;
                    double duration=(double)seconds;
                    if(!(duration>=0 && duration<TimeSpan.MaxValue.TotalSeconds))continue;
                    var field=state["view"]["field"];
                    if(field!=null && (field.Type!=JTokenType.Integer || (int)field<0))continue;
                    if(!sessions.TryGetValue(id,out var old) || revision>(long)old.State["revision"])sessions[id]=m;
                }
                catch(Exception e) when(e is IOException || e is JsonException || e is ArgumentException || e is InvalidDataException || e is InvalidCastException || e is FormatException || e is OverflowException || e is NullReferenceException) {}
            }
            return sessions.Values.ToList();
        }
        public static string Summary(ScenarioManager m)
        {
            var s=m.State;var fields=((JObject)s["fractions"]).Properties().ToArray();
            int right=fields.Count(p=>(decimal)p.Value==1);
            string status=m.Scope=="demo"?"Демонстрационное прохождение":(string)m.Data.Scoring["grades"].First(g=>m.Total()>=(decimal)g[0])[1];
            if(((JObject)s["critical"]).Count>0)status=(string)m.Data.Scoring["criticalOverride"];
            return $"{m.Total()} / 100   ·   {status}\nС первой попытки верно {right} из {fields.Length}   ·   Ошибок {fields.Length-right}\nПодсказок {((JObject)s["hints"]).Count}   ·   Активное время {TimeSpan.FromSeconds((double)s["activeSeconds"]):hh\\:mm\\:ss}";
        }
    }
}
