using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BankVR
{
    public sealed class ScenarioData
    {
        public readonly JObject Files = new JObject();
        public JObject Manifest => (JObject)Files["manifest"];
        public JObject Parts => (JObject)Files["stages"]["parts"];
        public JObject Routes => (JObject)Files["stages"]["routes"];
        public JObject Docs => (JObject)Files["documents"];
        public JObject Forms => (JObject)Files["forms"];
        public JObject Answers => (JObject)Files["answers"];
        public JObject Scoring => (JObject)Files["scoring"];
        public readonly Dictionary<string,JToken> Fields = new Dictionary<string,JToken>();
        public static JToken Parse(string text)
        {
            using(var reader=new JsonTextReader(new StringReader(text)) { DateParseHandling=DateParseHandling.None, FloatParseHandling=FloatParseHandling.Decimal })
                return JToken.Load(reader,new JsonLoadSettings { DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error });
        }
        public static IEnumerable<string> Ids(JToken token) => token is JArray ? token.Values<string>() : Enumerable.Empty<string>();
        public static ScenarioData FromDirectory(string root)
        {
            var d=new ScenarioData();
            d.Files["manifest"]=Parse(File.ReadAllText(Path.Combine(root,"Data/manifest.json")));
            foreach(var file in ((JObject)d.Manifest["files"]).Properties())
                d.Files[file.Name]=Parse(File.ReadAllText(Path.Combine(root,(string)file.Value)));
            d.Files["index"]=Parse(File.ReadAllText(Path.Combine(root,(string)d.Manifest["index"])));
            d.Validate();
            foreach(var doc in d.Docs.Properties())
                foreach(string kind in new[]{"preview","reader","master"})
                    Require(File.Exists(Path.Combine(root,(string)doc.Value["assets"][kind])),doc.Name+" "+kind);
            var catalog=(JObject)Parse(File.ReadAllText(Path.Combine(root,"Law/catalog.json")));
            foreach(var l in d.Files["legislation"]["records"])
                Require(catalog[(string)l["local"]]!=null,(string)l["id"]);
            foreach(var c in catalog.Properties()){
                Require(File.Exists(Path.Combine(root,(string)c.Value["file"])),c.Name);
                foreach(string page in Ids(c.Value["pages"]))Require(File.Exists(Path.Combine(root,page)),page);
            }
            Require(File.Exists(Path.Combine(root,(string)d.Manifest["art"]["flow"])),"эталонная схема");
            return d;
        }
        static void Require(bool ok,string detail) { if(!ok)throw new InvalidDataException("Проверка комплекта: "+detail); }
        public void Validate()
        {
            Require((string)Manifest["schemaVersion"]=="1.0","версия схемы");
            foreach(string k in "case_data documents stages forms answers hints timeline legislation scoring critical_errors demo_mode test_cases variants".Split(' '))
                Require(Files[k]!=null,k);
            Require((string)Files["case_data"]["id"]==(string)Manifest["caseId"],"номер дела");
            Require(Files["index"] is JObject && Docs.Properties().All(p=>Files["index"][p.Name]!=null),"индекс документов");
            var laws=Files["legislation"]["records"].ToDictionary(x=>(string)x["id"]);
            var events=Files["timeline"].ToDictionary(x=>(string)x["id"]);
            Fields.Clear();
            foreach(var doc in Docs.Properties()) Require(doc.Name==(string)doc.Value["id"] && events.ContainsKey((string)doc.Value["event"]),doc.Name);
            foreach(var route in Routes.Properties())
            {
                var visited=new HashSet<string>();
                string next=(string)route.Value.First;
                foreach(string pid in Ids(route.Value))
                {
                    Require(next==pid && visited.Add(pid) && (string)Parts[pid]["scope"]==route.Name,pid);
                    next=(string)Parts[pid]["next"];
                    Require(Ids(Parts[pid]["available"]).All(id=>Docs[id]!=null),pid+" documents");
                    var form=Forms["F-"+pid];
                    Require((string)form["partId"]==pid,pid+" form");
                    foreach(var f in form["fields"])
                    {
                        string id=(string)f["id"]; Fields.Add(id,f);
                        Require(Answers[id]!=null && Scoring["fieldWeightsRational"][id]!=null && Files["hints"]["fields"][id]!=null,id);
                        Require(Ids(f["sourceDocuments"]).All(i=>Ids(Parts[pid]["available"]).Contains(i)),id+" source");
                        Require((string)Answers[id]["rule"]==(string)f["widget"] && Ids(Answers[id]["expected"]).All(i=>f["options"][i]!=null),id+" options");
                    }
                }
                Require(next==route.Name+".report",next);
            }
            foreach(var it in Files["critical_errors"])
                Require(Fields.ContainsKey((string)it["field"]) && laws.ContainsKey((string)it["remedy"]),(string)it["id"]);
            foreach(var h in ((JObject)Files["hints"]["fields"]).Properties())
                Require(Ids(h.Value["laws"]).All(laws.ContainsKey),h.Name+" law");
            foreach(var step in Files["demo_mode"]["steps"])
                Require(Parts[(string)step["partId"]]!=null && Ids(step["enabledFields"]).All(Fields.ContainsKey) && Ids(step["preload"]).All(i=>Docs[i]!=null),"демонстрация");
            decimal total=0;
            foreach(var stage in Files["stages"]["stages"])
            {
                Require(Ids(stage["laws"]).All(laws.ContainsKey),(string)stage["id"]);
                decimal sum=Ids(stage["parts"]).SelectMany(p=>Ids(Parts[p]["fields"])).Sum(id=>ScoreManager.Weight(this,id));
                Require(Math.Abs(sum-(decimal)stage["weight"])<0.0000001m,(string)stage["id"]);total+=(decimal)stage["weight"];
            }
            Require(total==100 && Fields.Count==Answers.Count,"ключи и веса");
        }
    }
}
