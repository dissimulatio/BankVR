using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BankVR.Tests
{
    public class FieldMatrixTests
    {
        [TestCase("main")][TestCase("X01")][TestCase("V01")][TestCase("V02")]
        public void DraftHintRestoreCorrectionAndAccessForEveryField(string scope)
        {
            var d=ScenarioData.FromDirectory(Path.Combine(Application.streamingAssetsPath,"BankVR"));
            var main=ScenarioManager.Start(d,"training");
            if(scope!="main")while(!main.Done)Assert.IsTrue(main.Commit(main.Part,true));
            var m=scope=="main"?main:ScenarioManager.Start(d,"training",scope,main);
            string tmp=Path.Combine(Application.temporaryCachePath,"bankvr-matrix-"+Guid.NewGuid().ToString("N"));
            var store=new ResultManager(tmp);
            try {
                while(!m.Done){
                    string part=m.Part;
                    var ids=m.FieldIds.ToArray();
                    foreach(var id in ids){
                        var key=d.Answers[id]["expected"];var rule=(string)d.Answers[id]["rule"];
                        Assert.AreEqual(0,ScoreManager.Fraction(d,id,null),id);
                        var expected=ScenarioData.Ids(key).ToArray();
                        var wrong=rule=="number"?(JToken)new JValue("-12345"):new JArray(((JObject)d.Fields[id]["options"]).Properties().Select(p=>p.Name).Except(expected).Take(1));
                        Assert.AreEqual(0,ScoreManager.Fraction(d,id,wrong),id);
                        if((rule=="order" || rule=="multiple") && expected.Length>1)
                            Assert.AreEqual(1m/expected.Length,ScoreManager.Fraction(d,id,new JArray(expected[0])),id);
                        foreach(var doc in ScenarioData.Ids(d.Fields[id]["sourceDocuments"]))Assert.IsTrue(m.CanRead(doc),id+" needs "+doc);
                        m.Draft(id,wrong);m.Draft(id,key);
                        Assert.IsNotEmpty(m.Hint(id,1),id);Assert.IsNotEmpty(m.Hint(id,2),id);
                        Assert.IsNull(m.State["first"][id],id);Assert.IsEmpty(m.Hint(id,3),id);
                    }
                    store.Save(m);m=store.Read(d).Single();Assert.AreEqual(part,m.Part);
                    foreach(var id in ids)Assert.IsTrue(JToken.DeepEquals(m.State["drafts"][id],d.Answers[id]["expected"]),id);
                    Assert.IsTrue(m.Commit(part));Assert.IsFalse(m.Commit(part));
                    foreach(var id in ids){
                        var before=m.State["first"][id].DeepClone();
                        Assert.AreEqual(1m,(decimal)m.State["fractions"][id],id);
                        Assert.IsTrue(m.Correct(id,JValue.CreateNull()));
                        Assert.IsTrue(JToken.DeepEquals(m.State["first"][id],before),id);
                        Assert.IsNotEmpty(m.Hint(id,3),id);
                    }
                }
                Assert.AreEqual(100,m.Total());
            } finally {foreach(var file in Directory.GetFiles(tmp))File.Delete(file);Directory.Delete(tmp);}
        }
    }
}
