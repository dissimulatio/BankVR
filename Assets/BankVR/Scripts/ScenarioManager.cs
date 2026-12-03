using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using static BankVR.ScenarioData;

namespace BankVR
{
    public sealed class ScenarioManager
    {
        public readonly ScenarioData Data;
        public readonly JObject State;
        public string Scope=>(string)State["scope"];
        public string Mode=>(string)State["mode"];
        public string Part=>(string)State["partId"];
        public bool Done=>Part==Scope+".report";
        public JToken Form=>Data.Forms["F-"+Part];
        JToken Demo=>Data.Files["demo_mode"]["steps"].First(x=>(string)x["partId"]==Part);
        public IEnumerable<string> FieldIds=>Ids(Mode=="demo"?Demo["enabledFields"]:Data.Parts[Part]["fields"]);
        public string Instruction=>(string)(Mode=="demo"?Demo["instruction"]:Data.Parts[Part]["instruction"]);
        public ScenarioManager(ScenarioData d,JObject s)
        {
            Data=d;State=s;
            if((string)s["caseId"]!=(string)d.Manifest["caseId"] || (string)s["version"]!=(string)d.Manifest["version"] || (string)s["schemaVersion"]!="1.0" || !ValidPart() || !Guid.TryParseExact((string)s["sessionId"],"N",out _))throw new InvalidDataException("Несовместимый сеанс");
            foreach(string k in "drafts first corrections service fractions commits authored hints critical events opened view flow".Split(' '))
                if(!(s[k] is JObject))throw new InvalidDataException("Повреждён раздел "+k);
            if(!Ids(d.Manifest["modes"]).Contains(Mode) || (Mode=="demo")!=(Scope=="demo") || (Scope!="demo" && Data.Routes[Scope]==null))throw new InvalidDataException("Неизвестный маршрут");
        }
        bool ValidPart()=>Done || (Mode=="demo"?Data.Files["demo_mode"]["steps"].Any(x=>(string)x["partId"]==Part):Ids(Data.Routes[Scope]).Contains(Part));
        public static ScenarioManager Start(ScenarioData d,string mode,string scope="main",ScenarioManager parent=null)
        {
            if(!Ids(d.Manifest["modes"]).Contains(mode))throw new ArgumentException("mode");
            if(mode=="demo")scope="demo";
            if(scope!="main" && scope!="demo" && (d.Files["variants"][scope]==null || parent==null || !parent.Done || parent.Scope!="main"))throw new InvalidOperationException("Сначала завершите основное дело");
            var s=new JObject {["sessionId"]=Guid.NewGuid().ToString("N"),["caseId"]=d.Manifest["caseId"],["schemaVersion"]="1.0",["version"]=d.Manifest["version"],["scope"]=scope,["mode"]=mode,["parentSession"]=parent?.State["sessionId"],["partId"]=scope=="demo"?(string)d.Files["demo_mode"]["steps"][0]["partId"]:(string)d.Routes[scope].First,["activeSeconds"]=0d};
            foreach(var name in "drafts first corrections service fractions commits authored hints critical events opened view flow".Split(' '))s[name]=new JObject();
            var m=new ScenarioManager(d,s);m.Enter();return m;
        }
        void Events(string trigger)
        {
            foreach(var e in Data.Files["timeline"].Where(x=>(string)x["scope"]==Scope && (string)x["after"]==trigger))
            {
                State["events"][(string)e["id"]]=true;
                if(String.CompareOrdinal((string)e["time"],(string)State["time"])>0)State["time"]=e["time"];
            }
        }
        void Enter()
        {
            if(Done)return;
            State["time"]=Data.Parts[Part]["timeISO"];Events(Part+".enter");
        }
        public bool CanRead(string id)
        {
            var doc=Data.Docs[id];if(doc==null)return false;
            if(Mode=="demo")return !Done && Ids(Demo["preload"]).Contains(id);
            var v=Data.Files["variants"][Scope];
            if(v!=null && (Ids(v["excluded"]).Contains(id) || v["replace"]?[id]!=null))return false;
            if(v!=null && Ids(v["seed"]).Contains(id))return true;
            if((string)doc["scope"]!=Scope || State["events"][(string)doc["event"]]==null)return false;
            if(doc["receivedEvent"]!=null && State["events"][(string)doc["receivedEvent"]]==null)return false;
            string gate=(string)doc["visibleAfter"];
            if(gate.EndsWith(".report"))return Done && gate==Part;
            string pid=gate.Split('.')[0];
            return Part==pid || State["commits"][ActionKey(pid)]!=null;
        }
        public IEnumerable<string> Documents(string query="")=>Data.Docs.Properties().Where(p=>CanRead(p.Name) && (p.Name+" "+p.Value["title"]).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Select(p=>p.Name);
        public void Open(string id){if(!CanRead(id))throw new InvalidOperationException("Документ закрыт");State["opened"][id]=true;}
        string ActionKey(string part)=>State["sessionId"]+"/"+Scope+"/"+part+"/confirm";
        public void Draft(string id,JToken value)
        {
            if(Done || !FieldIds.Contains(id))throw new InvalidOperationException("Поле закрыто");
            State["drafts"][id]=value?.DeepClone()??JValue.CreateNull();
        }
        public bool Correct(string id,JToken value)
        {
            if(Mode!="training" || State["first"][id]==null)return false;
            State["corrections"][id]=value.DeepClone();return true;
        }
        public string Hint(string id,int level)
        {
            bool committed=State["first"][id]!=null;
            if(level<1||level>3 || (!Done && Mode=="exam") || (!committed && (Done || !FieldIds.Contains(id) || level==3)))return "";
            var h=Data.Files["hints"]["fields"][id];
            State["hints"][id+"/"+level]=true;
            return (string)h[level==1?"focus":level==2?"level2":"review"];
        }
        public string Describe(string id,JToken v)
        {
            if(v==null || v.Type==JTokenType.Null)return "не указано";
            if(!(v is JArray))return (string)v;
            return string.Join(" · ",Ids(v).Select(i=>(string)Data.Fields[id]["options"][i]??i));
        }
        public string Compose(string pid,JToken values)
        {
            var form=Data.Forms["F-"+pid];var lines=new List<string>();
            foreach(string id in Ids(form["composeDocument"]["fieldsInOrder"]))
            {
                var val=values[id];if(Mode=="demo" && val==null)continue;
                var fragments=form["composeDocument"]["fragmentsByOption"][id];
                if(fragments==null || !(val is JArray))lines.Add(Data.Fields[id]["label"]+" — "+Describe(id,val));
                else foreach(string opt in Ids(val))
                {
                    string f=(string)fragments[opt]??(string)Data.Fields[id]["options"][opt];
                    lines.Add(Regex.Replace(f,@"\{\{([^}]+)\}\}",m=>Describe(m.Groups[1].Value,values[m.Groups[1].Value]??State["first"][m.Groups[1].Value])));
                }
            }
            return string.Join("\n",lines);
        }
        public bool Commit(string expectedPart,bool allowSkip=false)
        {
            if(Done || expectedPart!=Part || State["commits"][ActionKey(Part)]!=null)return false;
            var ids=FieldIds.ToArray();
            if(!allowSkip && ids.Any(id=>State["drafts"][id]==null || State["drafts"][id].Type==JTokenType.Null || (State["drafts"][id] is JArray arr?arr.Count==0:string.IsNullOrWhiteSpace((string)State["drafts"][id]))))return false;
            string pid=Part, now=DateTime.UtcNow.ToString("o");
            foreach(string id in ids)
            {
                var v=State["drafts"][id]??JValue.CreateNull();State["first"][id]=v.DeepClone();
                decimal f=ScoreManager.Fraction(Data,id,v);State["fractions"][id]=f;
                if(f<1)State["service"][id]=Data.Answers[id]["expected"].DeepClone();
                foreach(var c in Data.Files["critical_errors"].Where(x=>(string)x["scope"]==Scope && (string)x["field"]==id && Ids(x["options"]).Intersect(Ids(v)).Any()))
                    State["critical"][(string)c["id"]]=now;
            }
            State["commits"][ActionKey(pid)]=now;
            State["authored"][pid]=Compose(pid,State["first"]);
            if(pid=="X01d" && State["view"]["riskAfterRefusal"]!=null)
                State["authored"][pid]=(string)State["authored"][pid]+"\nПовторная оценка риска: "+State["view"]["riskAfterRefusal"];
            Events(pid+".committed");
            if(Mode=="demo")
            {
                var following=Demo.Next; State["partId"]=following==null?"demo.report":(string)following["partId"];
            }
            else State["partId"]=Data.Parts[pid]["next"];
            Enter();return true;
        }
        public decimal Total()
        {
            var fs=((JObject)State["fractions"]).Properties().ToArray();
            if(Scope=="main")return ScoreManager.Round(fs.Sum(p=>(decimal)p.Value*ScoreManager.Weight(Data,p.Name)));
            return fs.Length==0?0:ScoreManager.Round(100m*fs.Sum(p=>(decimal)p.Value)/fs.Length);
        }
    }
}
