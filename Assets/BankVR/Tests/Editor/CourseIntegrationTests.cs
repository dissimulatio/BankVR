using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
namespace BankVR.Tests
{
    public class CourseIntegrationTests
    {
        [Test] public void SceneAndArtAreInBuild()
        {
            var scene=EditorBuildSettings.scenes.Single(x=>x.enabled && x.path.EndsWith("/BankInvestigation_Main.unity"));
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path));
            Assert.IsNotNull(Resources.Load<Texture2D>("Lighting/OfficeLight"));
        }
        [Test] public void InterruptedWriteRetriesTheSameSlot()
        {
            var data=ScenarioData.FromDirectory(Path.Combine(Application.streamingAssetsPath,"BankVR"));
            var m=ScenarioManager.Start(data,"training");string id=(string)m.State["sessionId"];
            var root=Path.Combine(Application.temporaryCachePath,"bankvr-retry-"+id);var store=new ResultManager(root);
            string next=Path.Combine(root,id+".0.json");
            try {
                store.Save(m);Directory.CreateDirectory(next);
                Assert.Catch<System.Exception>(()=>store.Save(m));
                Assert.AreEqual(1,(long)m.State["revision"]);Assert.AreEqual(1,store.Read(data).Count);
                Directory.Delete(next);store.Save(m);Assert.AreEqual(2,(long)store.Read(data).Single().State["revision"]);
                foreach(var key in new[]{"revision","activeSeconds"}){
                    var broken=m.State.DeepClone();
                    broken[key]="invalid";
                    File.WriteAllText(next,broken.ToString());
                    Assert.AreEqual(1,(long)store.Read(data).Single().State["revision"],key);
                }
            } finally {
                if(Directory.Exists(next))Directory.Delete(next);
                foreach(var file in Directory.GetFiles(root))File.Delete(file);
                Directory.Delete(root);
            }
        }
        [TestCase("training")][TestCase("exam")][TestCase("demo")]
        public void CorrectRouteLoadsToReport(string mode)
        {
            var data=ScenarioData.FromDirectory(Path.Combine(Application.streamingAssetsPath,"BankVR"));
            var m=ScenarioManager.Start(data,mode);int steps=0;
            while(!m.Done){
                string part=m.Part;
                Assert.Less(++steps,30);
                Assert.IsFalse(m.CanRead("D22"));
                foreach(string id in m.FieldIds)m.Draft(id,data.Answers[id]["expected"]);
                Assert.IsTrue(m.Commit(part));Assert.IsFalse(m.Commit(part));
            }
            Assert.AreEqual(100m,m.Total());Assert.AreEqual(mode=="demo"?5:17,steps);
        }
    }
}
