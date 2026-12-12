using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace BankVR.Tests
{
    public sealed class DeskJourneyTests
    {
        ScenarioData data;
        string folder,previous;
        [SetUp] public void SetUp()
        {
            previous=Environment.GetEnvironmentVariable("BANKVR_TEST_SAVE_DIR");
            folder=Path.Combine(Application.temporaryCachePath,"BankVR-tests",Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("BANKVR_TEST_SAVE_DIR",folder);
            data=ScenarioData.FromDirectory(Path.Combine(Application.streamingAssetsPath,"BankVR"));
        }
        [TearDown] public void Restore()=>Environment.SetEnvironmentVariable("BANKVR_TEST_SAVE_DIR",previous);
        static Button[] Buttons()=>UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
        static void Click(string name,bool prefix=false)
        {
            var b=Buttons().FirstOrDefault(x=>prefix?x.name.StartsWith(name,StringComparison.Ordinal):x.name==name);
            Assert.IsNotNull(b,"Кнопка «"+name+"». Доступны: "+string.Join(" | ",Buttons().Select(x=>x.name).Take(45)));
            b.onClick.Invoke();
        }
        static IEnumerator Menu()
        {
            yield return SceneManager.LoadSceneAsync("BankInvestigation_Main");
            float end=Time.realtimeSinceStartup+45;
            while(!Buttons().Any(b=>b.name=="Начать обучение") && Time.realtimeSinceStartup<end)yield return null;
            Assert.IsTrue(Buttons().Any(b=>b.name=="Начать обучение"),"Загрузка стартового экрана");
        }
        static void CaptureLong(string name)
        {
            var view=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>().GetComponentInChildren<ScrollRect>();
            Canvas.ForceUpdateCanvases();float old=view.verticalNormalizedPosition;
            void At(float position,string suffix){
                view.verticalNormalizedPosition=position;
                Canvas.ForceUpdateCanvases();view.Rebuild(CanvasUpdate.PostLayout);
                Capture(name+suffix);
            }
            At(1,"");
            if(view.content.rect.height>view.viewport.rect.height+1){
                At(0,"-bottom");
            }
            view.verticalNormalizedPosition=old;
        }
        static bool Portrait => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BANKVR_PORTRAIT_DIR"));
        static void Capture(string name,bool office=false)
        {
            if(Portrait){
                string[] targets={"20-first-task","14-receipt","field-main-","exam-codes","28-code","22-ordered","04-comparison","23-journal","27-journal","05-money","29-settings","09-report","18-guide","empty-","review-law"};
                if(!targets.Any(n=>name.StartsWith(n,StringComparison.Ordinal)))return;
                Render(name,2064,2208,false,true);

                return;
            }
            Render(name,1280,720,office,false);
            if(!office)Render(name,1920,1080,false,true);
        }
        static void AssertInView(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var viewport=button.GetComponentInParent<ScrollRect>().viewport;
            var corners=new Vector3[4];((RectTransform)button.transform).GetWorldCorners(corners);
            foreach(var corner in corners){
                var local=viewport.InverseTransformPoint(corner);
                Assert.That(local.y,Is.InRange(viewport.rect.yMin-1,viewport.rect.yMax+1),button.name);
            }
        }
        static IEnumerator CaptureSeated(string name)
        {
            if(!Portrait)yield break;
            var camera=Camera.main;
            var desk=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>();
            var scroll=desk.GetComponentInChildren<ScrollRect>();
            float position=scroll.verticalNormalizedPosition;
            try{
                camera.aspect=2064f/2208f;
                if(name.Contains("bottom"))scroll.verticalNormalizedPosition=0;
                yield return new WaitForSecondsRealtime(.4f);
                var corners=new Vector3[4];((RectTransform)desk.transform).GetWorldCorners(corners);
                foreach(var corner in corners){
                    var v=camera.WorldToViewportPoint(corner);
                    Assert.That(v.x,Is.InRange(0f,1f),name);
                    Assert.That(v.y,Is.InRange(0f,1f),name);
                }
                Render(name,2064,2208,false,false);
            }finally{
                camera.ResetAspect();
                scroll.verticalNormalizedPosition=position;
            }
            yield return new WaitForSecondsRealtime(.4f);
        }
        static void Render(string name,int width,int height,bool office,bool front)
        {
            string dir=Environment.GetEnvironmentVariable(Portrait?"BANKVR_PORTRAIT_DIR":"BANKVR_CAPTURE_DIR");if(string.IsNullOrEmpty(dir))return;
            if(!Portrait)dir=Path.Combine(dir,front?"Front-1080":"Office-720");Directory.CreateDirectory(dir);var c=Camera.main;var tr=c.transform;
            var pos=tr.position;var rot=tr.rotation;var old=c.targetTexture;var active=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
            var shot=new Texture2D(width,height,TextureFormat.RGB24,false);
            try {
                if(office){tr.position=new Vector3(-3.45f,1.75f,-2.58f);tr.LookAt(new Vector3(.3f,1.1f,1.4f));}
                if(front){
                    var canvas=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>().GetComponent<RectTransform>();
                    float screenHeight=Mathf.Max(canvas.rect.height*canvas.lossyScale.y,canvas.rect.width*canvas.lossyScale.x*height/width);
                    tr.rotation=canvas.rotation;tr.position=canvas.position-canvas.forward*(screenHeight/(2*Mathf.Tan(c.fieldOfView*Mathf.Deg2Rad*.5f)) *1.015f);
                }
                c.targetTexture=rt;Canvas.ForceUpdateCanvases();c.Render();RenderTexture.active=rt;
                if(front) {
                    var all=UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
                    foreach(var label in all.Where(v=>!string.IsNullOrWhiteSpace(v.text))){
                        float h=label.rectTransform.rect.height;
                        if(label.preferredHeight>h+1)
                            File.AppendAllText(Path.Combine(dir,"../layout-observations.tsv"),name+"\t"+h+"\t"+label.preferredHeight+"\t"+label.text.Replace("\n"," ")+"\n");
                    }
                    var canvas=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>().transform;
                    Assert.AreEqual(canvas.lossyScale.x,canvas.lossyScale.y,.000001f);
                    Assert.AreEqual(16f/9f,((RectTransform)canvas).rect.width/((RectTransform)canvas).rect.height,.001f);
                }
                shot.ReadPixels(new Rect(0,0,width,height),0,0);shot.Apply();
                File.WriteAllBytes(Path.Combine(dir,name+".jpg"),shot.EncodeToJPG(90));
#if UNITY_EDITOR
                File.AppendAllText(Path.Combine(dir,"../editor-samples.tsv"),name+"\t"+(front?"Front":"Office")+"\t"+UnityEditor.UnityStats.drawCalls+"\t"+UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()+"\n");
#endif
            } finally {c.targetTexture=old;RenderTexture.active=active;tr.SetPositionAndRotation(pos,rot);RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.Destroy(shot);}
        }
        static IEnumerator SampleIdle(string screen)
        {
#if UNITY_EDITOR
            string dir=Environment.GetEnvironmentVariable("BANKVR_CAPTURE_DIR");
            if(string.IsNullOrEmpty(dir))yield break;
            for(int i=0;i<5;i++)yield return null;
            var desk=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>();
            var texture=desk.GetComponentInChildren<Text>().font.material.mainTexture;
            var counters=new int[30];int gc=GC.CollectionCount(0);
            long start=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            for(int i=0;i<counters.Length;i++){yield return null;counters[i]=UnityEditor.UnityStats.drawCalls;}
            string path=Path.Combine(dir,"../idle-editor.tsv");
            if(!File.Exists(path))File.WriteAllText(path,"screen\tcanvas\tgraphics\tbuttons\tatlas\tdrawMin\tdrawMax\tallocStart\tallocEnd\tgc0\n");
            File.AppendAllText(path,string.Join("\t",new object[]{screen,desk.GetComponentsInParent<Canvas>().Length,
                desk.GetComponentsInChildren<Graphic>().Length,desk.GetComponentsInChildren<Button>().Length,
                texture.width+"x"+texture.height,counters.Min(),counters.Max(),start,
                UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong(),GC.CollectionCount(0)-gc})+"\n");
#else
            yield break;
#endif
        }
        static IEnumerator WaitImages(int count)
        {
            float end=Time.realtimeSinceStartup+20;
            while(Time.realtimeSinceStartup<end && LoadedImages()<count)yield return null;
            Assert.GreaterOrEqual(LoadedImages(),count);
        }
        static int LoadedImages()=>UnityEngine.Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None).Count(x=>x.texture && x.name=="Страница");
        static void ValidateControls(string state)
        {
            Canvas.ForceUpdateCanvases();
            var desk=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>();
            foreach(var text in desk.GetComponentsInChildren<Text>()){
                if(string.IsNullOrEmpty(text.text))continue;
                Assert.Greater(text.rectTransform.rect.width,0,state+" · "+text.text);
                Assert.LessOrEqual(text.preferredHeight,text.rectTransform.rect.height+1,state+" · "+text.text);
            }
            // Scroll each available button into view before testing its centre with EventSystem.
            RenderControls();
            foreach(var button in desk.GetComponentsInChildren<Button>().Where(b=>b.IsInteractable())){
                var rect=(RectTransform)button.transform;
                var scroll=button.GetComponentInParent<ScrollRect>();
                float initial=scroll?scroll.verticalNormalizedPosition:1;
                if(scroll && scroll.vertical){
                    float distance=scroll.content.rect.height-scroll.viewport.rect.height;
                    if(distance>0){
                        float top=-scroll.content.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).y;
                        scroll.verticalNormalizedPosition=1-Mathf.Clamp01((top-scroll.viewport.rect.height*.5f)/distance);
                        Canvas.ForceUpdateCanvases();
                    }
                }
                CheckHit(button);
                if(scroll)scroll.verticalNormalizedPosition=initial;
            }
            Canvas.ForceUpdateCanvases();
            var face=desk.GetComponentInChildren<Text>().font;
            foreach(char glyph in "АЯаяёЁ₽%№")Assert.IsTrue(face.HasCharacter(glyph),glyph.ToString());
        }
        void Answer(string id,bool right)
        {
            var f=data.Fields[id];var a=data.Answers[id];string widget=(string)f["widget"];
            if(widget=="number"){
                string value=right?((decimal)a["expected"]).ToString(CultureInfo.InvariantCulture):"9";
                foreach(char ch in value)Click(ch.ToString());return;
            }
            var options=((JObject)f["options"]).Properties().Select(p=>p.Name).ToArray();
            var keys=ScenarioData.Ids(a["expected"]).ToArray();
            if(!right){
                var misses=options.Except(keys).Take(1).ToArray();
                keys=misses.Length>0?misses:widget=="order"?keys.Skip(1).Concat(keys.Take(1)).ToArray():Array.Empty<string>();
            }
            if(id.StartsWith("S06b-") && int.Parse(id.Split('-')[1])>=10){
                Click("Выбрать начальный узел");Click(id.EndsWith("-10")?"Продажа автомобиля":id.EndsWith("-11")?"Ракитов":"Счёт Воронова");
                Click("Выбрать конечный узел");Click(new[]{"Счёт Воронова","Получатель · Армения","Получатель · Казахстан","Остаток","Источник не установлен"}[int.Parse(keys[0])-1]);return;
            }
            foreach(string k in keys)Click("Вариант "+k);
        }
        IEnumerator Route(string scope,int pattern,bool evidence=false)
        {
            string[] route=scope=="demo"?data.Files["demo_mode"]["steps"].Select(x=>(string)x["partId"]).ToArray():ScenarioData.Ids(data.Routes[scope]).ToArray();
            int n=0;
            foreach(string part in route){
                var ids=scope=="demo"?ScenarioData.Ids(data.Files["demo_mode"]["steps"].First(x=>(string)x["partId"]==part)["enabledFields"]).ToArray():ScenarioData.Ids(data.Parts[part]["fields"]).ToArray();
                if(pattern==1 && scope!="main" && part==route[0])CaptureLong("practice-"+scope);
                if(evidence && part=="S02a"){
                    foreach(string tab in new[]{"Входящие","Документы","Переписка","Сообщения"}){Click(tab);ValidateControls(tab);}
                    Click("Задание");
                    Click("Операции");yield return null;CaptureLong("03-statement");Click("Задание");
                    Click("Анкета клиента");yield return null;CaptureLong("02-profile");Click("Задание");
                }
                if(evidence && part=="S05a"){
                    Click("Договор купли-продажи автомобиля (D07)");yield return WaitImages(1);Capture("10-single");Click("+");yield return null;Capture("11-zoom");Click("По ширине");Click("Открыть рядом");Click("Расписка в получении денежных средств (D08)");
                    yield return WaitImages(2);Capture("04-comparison");yield return SampleIdle("D07+D08");yield return CompareReader();Click("×");Click("×");
                }
                foreach(string id in ids){
                    if(evidence && n==0){CaptureLong("20-first-task");yield return CaptureSeated("20-first-task-seated");Click("Ориентир");CaptureLong("20-first-task-hint");Click("Законодательство");yield return null;CaptureLong("07-law");
                        var law=Buttons().First(b=>b.name.Contains("ст.")||b.name.Contains("подп."));Click(law.name);CaptureLong("12-law-detail");Click("Задание");}
                    if(Portrait && evidence && (id=="S02a-4"||id=="S02a-7"))CaptureLong("field-main-"+id);
                    if(Portrait && pattern==0 && id=="S07a-2")CaptureLong("exam-codes-active");
                    if(Portrait && evidence && n==0){
                        Click("Сообщения");Capture("empty-messages");Click("Задание");
                    }
                    if(evidence && (id=="S01a-1"||id=="S08b-1"))
                        foreach(var b in Buttons().Where(b=>b.name.StartsWith("Вариант ")))AssertInView(b);
                    if(evidence && id=="S02a-4"){
                        AssertInView(Buttons().Single(b=>b.name=="В поле"));
                        Click("Калькулятор");Click("2");Click("+");Click("C");Click("3");Click("=");Click("В поле");
                        Assert.IsTrue(Buttons().Single(b=>b.name=="В поле").GetComponentInParent<ScrollRect>().GetComponentsInChildren<Text>().Any(x=>x.text=="Поле   3"));
                        Click("C");Click("2");Click("+");Click("3");Click("=");Click("В поле");
                        Assert.IsTrue(Buttons().Single(b=>b.name=="В поле").GetComponentInParent<ScrollRect>().GetComponentsInChildren<Text>().Any(x=>x.text=="Поле   5"));
                        Capture("field-main-S02a-4-calculator");Click("Ввод в поле");Click("C");
                    }
                    if(id=="S07a-2" || id=="S02a-7"){
                        foreach(var option in ((JObject)data.Fields[id]["options"]).Properties()){
                            string code=(string)option.Value;
                            var law=data.Files["legislation"]["records"].Single(l=>(string)l["id"]=="code"+code);
                            var row=Buttons().Single(b=>b.name=="Вариант "+option.Name);
                            Assert.IsTrue(row.GetComponentsInChildren<Text>().Any(label=>label.text==code+" · "+law["topic"]));
                        }
                    }
                    if(pattern==1)ValidateControls(id);
                    Answer(id,pattern==1 || (pattern==2 && n%3!=0));
                    if(evidence && id=="S06b-14"){Click("Удалить связь");Answer(id,true);Click("Развернуть схему");CaptureLong("05-money-flow");Click("К редактированию связи");}
                    if(evidence && id=="S04a-1")CaptureLong("21-multiple");
                    if(evidence && id=="S12a-1"){
                        VerifyOrderControls(id);
                        CaptureLong("22-ordered-events");
                    }
                    if(evidence && id=="S07a-4")CaptureLong("13-decision");
                    if(evidence && part=="S08b"&&id==ids[0]){
                        CaptureLong("14-receipt");Click("Ход обработки ФЭС");CaptureLong("14-receipt-history");Click("Скрыть ход обработки");
                    }
                    Click(id==ids.Last()?"Проверить форму":"Далее");yield return null;n++;
                }
                if(evidence && (part=="S07a"||part=="S08a")){
                    ValidateControls(part);yield return SampleIdle(part);CaptureLong(part=="S07a"?"06-internal":"08-fes");
                    AssertHit(Buttons().Single(b=>b.name==(string)data.Forms["F-"+part]["submit"]));
                    Assert.IsFalse(UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t=>t.text.Contains("Решение зарегистрировано")));
                }
                Click((string)data.Forms["F-"+part]["submit"]);
                if(Buttons().Any(x=>x.name=="Подтвердить с пропусками"))Click("Подтвердить с пропусками");
                yield return null;
                if(evidence && part=="S02b"){
                    Click("Главное меню");yield return Menu();Click("Продолжить прохождение");Click("Обучение · Основное дело · "+data.Forms["F-S03a"]["title"],true);Click("Экран");yield return new WaitForSecondsRealtime(.4f);
                }
            }
            var result=new ResultManager(folder).Read(data).Single(x=>x.Scope==scope && x.Done);
            if(pattern!=2)Assert.AreEqual(pattern==1?100:0,result.Total());
            else Assert.That(result.Total(),Is.InRange(1m,99m));
            Assert.IsTrue(Buttons().Any(b=>b.name=="Отчёт"));
            if(scope=="main" && pattern==0){
                Click("Повторить · Коды после изучения документов и пояснений");CaptureLong("28-code-review");
                Click(Buttons().First(b=>b.name.Contains("код 1103")).name);Capture("review-law");
                Click("К разбору ответа");Assert.IsTrue(Buttons().Any(b=>b.name.Contains("код 1103")));Click("Отчёт");
            }
            if(scope=="main"&&pattern==2){Click("Повторить ·",true);CaptureLong("17-error-review");Click("Отчёт");}
            if(evidence){CaptureLong("09-report");yield return CaptureSeated("09-report-bottom-seated");Click("Журнал решений");CaptureLong("15-journal");
                int events=data.Files["timeline"].Count(e=>result.State["events"][(string)e["id"]]!=null &&
                    (!ScenarioData.Ids(e["produces"]).Any()||ScenarioData.Ids(e["produces"]).Any(result.CanRead)));
                VerifyJournalPages(events+((JObject)result.State["authored"]).Count);
                Click(Buttons().First(b=>b.name.Contains("Заключение и опись")&&b.name.Contains("Решение участника")).name);
                CaptureLong("23-journal-entry");Click("Открыть заключение");CaptureLong("24-conclusion");Click("Вернуться");
                Click("Открыть опись материалов");CaptureLong("25-inventory");Click("Вернуться");
                Click("Разбор · Порядок событий");CaptureLong("16-review");Click("Отчёт");}
        }
        void VerifyOrderControls(string id)
        {
            var expected=ScenarioData.Ids(data.Answers[id]["expected"]).ToArray();
            Assert.Greater(expected.Length,1);
            Button Row(string key)=>Buttons().Single(b=>b.name=="Вариант "+key);
            void MoveFirst(string arrow)=>Row(expected[0]).GetComponentsInChildren<Button>().Single(b=>b.name==arrow).onClick.Invoke();
            string[] Saved()=>ScenarioData.Ids(new ResultManager(folder).Read(data).Single(x=>x.Scope=="main").State["drafts"][id]).ToArray();
            float Position(string key)=>((RectTransform)Row(key).transform).anchoredPosition.y;
            var last=Row(expected.Last());
            var scroll=last.GetComponentInParent<ScrollRect>();Canvas.ForceUpdateCanvases();
            float distance=scroll.content.rect.height-scroll.viewport.rect.height;
            if(distance>0){
                var rt=(RectTransform)last.transform;
                float top=-scroll.content.InverseTransformPoint(rt.TransformPoint(rt.rect.center)).y;
                scroll.verticalNormalizedPosition=1-Mathf.Clamp01((top-scroll.viewport.rect.height*.5f)/distance);
                Canvas.ForceUpdateCanvases();
                var up=last.GetComponentsInChildren<Button>().Single(b=>b.name=="↑");AssertHit(up);up.onClick.Invoke();
                Assert.AreEqual(expected.Last(),Saved()[expected.Length-2]);
                Row(expected.Last()).GetComponentsInChildren<Button>().Single(b=>b.name=="↓").onClick.Invoke();
                CollectionAssert.AreEqual(expected,Saved());
            }
            MoveFirst("↓");
            Assert.Less(Position(expected[0]),Position(expected[1]));
            CollectionAssert.AreEqual(new[]{expected[1],expected[0]}.Concat(expected.Skip(2)),Saved());
            MoveFirst("↑");
            Assert.Greater(Position(expected[0]),Position(expected[1]));
            CollectionAssert.AreEqual(expected,Saved());
        }
        void VerifyJournalPages(int expectedCount)
        {
            DateTime previous=DateTime.MaxValue;
            int visited=0,page=0;bool sawFinancialRecord=false;
            while(true){
                var entries=Buttons().Where(b=>b.name.EndsWith(" · Решение участника")||b.name.EndsWith(" · Событие дела"))
                    .OrderByDescending(b=>((RectTransform)b.transform).anchoredPosition.y).ToArray();
                Assert.IsNotEmpty(entries);
                foreach(var entry in entries){
                    string stamp=entry.GetComponentsInChildren<Text>().Select(t=>t.text.Split('\n')[0]).First();
                    var time=DateTime.ParseExact(stamp,"dd.MM.yyyy  HH:mm",CultureInfo.InvariantCulture);
                    Assert.LessOrEqual(time,previous);previous=time;visited++;
                }
                string title=(string)data.Forms["F-S02a"]["title"]+" · Решение участника";
                if(entries.Any(b=>b.name==title)){
                    Click(title);
                    var labels=UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None)
                        .Select(t=>t.text.Replace(' ',' ').Replace(' ',' ')).ToArray();
                    CollectionAssert.Contains(labels,"5 200 000 ₽");
                    CollectionAssert.Contains(labels,"76,92 %");
                    CaptureLong("27-journal-financial");sawFinancialRecord=true;
                    Click("К списку записей");
                }
                var next=Buttons().SingleOrDefault(b=>b.name=="Ранние записи");
                if(next==null||!next.interactable)break;
                Assert.Less(++page,expectedCount);
                next.onClick.Invoke();
            }
            Assert.IsTrue(sawFinancialRecord);Assert.AreEqual(expectedCount,visited);
            CaptureLong("26-journal-earliest");
            while(page-->0)Click("Новые записи");
        }
        static void RenderControls()
        {
            Canvas.ForceUpdateCanvases();
            var c=Camera.main;var saved=c.targetTexture;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24);
            try{c.targetTexture=target;c.Render();}finally{c.targetTexture=saved;RenderTexture.ReleaseTemporary(target);}
        }
        static void AssertHit(Button button){RenderControls();CheckHit(button);}
        static void CheckHit(Button button)
        {
            var c=Camera.main;
            var rect=(RectTransform)button.transform;
            var point=RectTransformUtility.WorldToScreenPoint(c,rect.TransformPoint(rect.rect.center));
            var system=UnityEngine.EventSystems.EventSystem.current;
            var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            system.RaycastAll(new UnityEngine.EventSystems.PointerEventData(system){position=point},hits);
            Assert.IsNotEmpty(hits,button.name);
            Assert.AreSame(button,hits[0].gameObject.GetComponentInParent<Button>(),button.name+" — получатель указателя");
        }
        static IEnumerator CompareReader()
        {
            var images=UnityEngine.Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None).Where(i=>i.name=="Страница").OrderBy(i=>i.transform.position.x).ToArray();
            Assert.AreEqual(2,images.Length);Assert.IsFalse(Buttons().Any(b=>b.name=="Задание"));
            var rects=images.Select(i=>i.rectTransform).ToArray();
            var panes=images.Select(i=>i.GetComponentInParent<ScrollRect>().transform.parent).ToArray();
            var a=panes[0].GetComponentsInChildren<Button>().Single(b=>b.name=="+");AssertHit(a);
            float other=rects[1].rect.width,initial=rects[0].rect.width;
            a.onClick.Invoke();yield return null;
            Assert.Greater(rects[0].rect.width,initial);Assert.AreEqual(other,rects[1].rect.width,.1f);
            foreach(var im in images)Assert.AreEqual((float)im.texture.width/im.texture.height,im.rectTransform.rect.width/im.rectTransform.rect.height,.001f);
            var scrolls=images.Select(i=>i.GetComponentInParent<ScrollRect>()).ToArray();
            float otherPos=scrolls[1].verticalNormalizedPosition;
            scrolls[0].verticalNormalizedPosition=.3f;yield return null;Assert.AreEqual(otherPos,scrolls[1].verticalNormalizedPosition,.01f);
            foreach(float x in new[]{0f,1f})foreach(float y in new[]{0f,1f}){
                scrolls[0].normalizedPosition=new Vector2(x,y);Canvas.ForceUpdateCanvases();yield return null;
                var viewport=scrolls[0].viewport;var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,rects[0]);
                Assert.AreEqual(x==0?viewport.rect.xMin:viewport.rect.xMax,x==0?bounds.min.x:bounds.max.x,1f);
                Assert.AreEqual(y==0?viewport.rect.yMin:viewport.rect.yMax,y==0?bounds.min.y:bounds.max.y,1f);
            }
            scrolls[0].normalizedPosition=new Vector2(.37f,.61f);yield return null;
            var prior=scrolls.Select(s=>s.normalizedPosition).ToArray();
            var expand=panes[0].GetComponentsInChildren<Button>().Single(b=>b.name=="Развернуть");
            AssertHit(expand);
            AssertHit(panes[0].GetComponentsInChildren<Button>().Single(b=>b.name=="По ширине"));
            expand.onClick.Invoke();yield return WaitImages(1);Click("К сравнению");yield return WaitImages(2);yield return null;
            var reopened=UnityEngine.Object.FindObjectsByType<RawImage>(FindObjectsSortMode.None)
                .Where(i=>i.name=="Страница").OrderBy(i=>i.transform.position.x).ToArray();
            for(int i=0;i<2;i++){
                var position=reopened[i].GetComponentInParent<ScrollRect>().normalizedPosition;
                Assert.AreEqual(prior[i].y,position.y,.015f,"Позиция листа "+i);
                Assert.AreEqual(prior[i].x,position.x,.015f,"Положение по горизонтали "+i);
            }
            Click("Заменить");Click("Отмена");yield return WaitImages(2);
            Click("Заменить");Click("Подтверждение трансграничного перевода (D06)");yield return WaitImages(2);
            Assert.IsTrue(UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t=>t.text.EndsWith("(D06)")));
        }
        [UnityTest] public IEnumerator NewSessionClearsPreviousHint()
        {
            yield return Menu();
            string hint=ScenarioManager.Start(data,"training").Hint("S01a-1",1);
            Assert.IsNotEmpty(hint);
            bool HintVisible()=>UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t=>t.text==hint);
            Click("Начать обучение");Click("Ориентир");
            yield return null;
            Assert.IsTrue(HintVisible());
            Click("Главное меню");Click("Начать обучение");
            yield return null;
            Assert.IsFalse(HintVisible());
        }
        [UnityTest] public IEnumerator TrainingAndPractice()
        {
            yield return Menu();if(Portrait){Click("Настройки");Capture("29-settings");Click("Вернуться");}Capture("00-office",true);Capture("01-menu");Click("Знакомство с рабочим местом");CaptureLong("18-guide");Click("Обозначения в деле");CaptureLong("19-glossary");Click("К знакомству с рабочим местом");Click("К выбору режима");Click("Начать обучение");Click("Экран");
            yield return new WaitForSecondsRealtime(.4f);yield return Route("main",1,true);
            foreach(string scope in new[]{"X01","V01","V02"}){
                Click(Buttons().Single(b=>b.name.EndsWith("("+scope+")")).name);yield return Route(scope,1);
                Click("Главное меню");Click("Завершённые сеансы ·",true);Click("Обучение · Основное дело · Завершён",true);
            }
        }
#if UNITY_EDITOR
        [UnityTest] public IEnumerator GameViewMonitorSizes()
        {
            yield return Menu();
            string output=Environment.GetEnvironmentVariable(Portrait?"BANKVR_PORTRAIT_DIR":"BANKVR_CAPTURE_DIR");
            if(Application.isBatchMode || string.IsNullOrEmpty(output))yield break;
            var assembly=typeof(UnityEditor.EditorWindow).Assembly;
            var type=assembly.GetType("UnityEditor.GameView",true);
            var view=UnityEditor.EditorWindow.GetWindow(type);view.Focus();
            var property=type.GetProperty("selectedSizeIndex",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
            var sizesType=assembly.GetType("UnityEditor.GameViewSizes",true);
            var singleton=typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
            var getGroup=sizesType.GetMethod("GetGroup");
            var group=getGroup.Invoke(singleton,new[]{Enum.Parse(getGroup.GetParameters()[0].ParameterType,"Standalone")});
            var groupType=group.GetType();
            object Size(int i)=>groupType.GetMethod("GetGameViewSize").Invoke(group,new object[]{i});
            int Dimension(object item,string name)=>(int)item.GetType().GetProperty(name).GetValue(item);
            int old=(int)property.GetValue(view);
            var added=new System.Collections.Generic.List<int>();
            try {
                foreach(int width in Portrait?new[]{2064}:new[]{1280,1920}){
                    int height=Portrait?2208:width*9/16, count=(int)groupType.GetMethod("GetTotalCount").Invoke(group,null);
                    int idx=-1;
                    for(int i=0;i<count;i++){
                        var size=Size(i);if(Dimension(size,"width")==width&&Dimension(size,"height")==height){idx=i;break;}
                    }
                    if(idx<0){
                        var fixedType=assembly.GetType("UnityEditor.GameViewSizeType",true);
                        var size=Activator.CreateInstance(assembly.GetType("UnityEditor.GameViewSize",true),
                            new object[]{Enum.Parse(fixedType,"FixedResolution"),width,height,"BankVR QA"});
                        groupType.GetMethod("AddCustomSize").Invoke(group,new[]{size});idx=count;added.Add(idx);
                    }
                    property.SetValue(view,idx);view.Repaint();
                    float until=Time.realtimeSinceStartup+8;
                    while((Screen.width!=width || Screen.height!=height)&&Time.realtimeSinceStartup<until)yield return null;
                    Assert.AreEqual(width,Screen.width);Assert.AreEqual(height,Screen.height);
                    if(width==1280||Portrait)Click("Начать обучение");
                    foreach(string pose in new[]{"normal","enlarged"}){
                        if(pose=="enlarged")Click("Экран");
                        yield return new WaitForSecondsRealtime(.4f);
                        string dir=Path.Combine(output,"GameView");Directory.CreateDirectory(dir);
                        string file=Path.Combine(dir,width+"-"+pose+".png");
                        view.Repaint();yield return null;yield return null;
                        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
                        var source=type.GetProperty("targetTexture",flags)?.GetValue(view) as RenderTexture;
                        for(var baseType=type;source==null && baseType!=null;baseType=baseType.BaseType)
                            source=baseType.GetField("m_TargetTexture",flags)?.GetValue(view) as RenderTexture;
                        Assert.IsNotNull(source,"Буфер Game View");
                        Assert.AreEqual(width,source.width);Assert.AreEqual(height,source.height);
                        var oldActive=RenderTexture.active;
                        var shot=new Texture2D(width,height,TextureFormat.RGB24,false);
                        try{
                            RenderTexture.active=source;shot.ReadPixels(new Rect(0,0,width,height),0,0);shot.Apply();
                            if(SystemInfo.graphicsUVStartsAtTop){
                                var pixels=shot.GetPixels32();var outputPixels=new Color32[pixels.Length];
                                for(int row=0;row<height;row++)Array.Copy(pixels,row*width,outputPixels,(height-1-row)*width,width);
                                shot.SetPixels32(outputPixels);shot.Apply();
                            }
                            File.WriteAllBytes(file,shot.EncodeToPNG());
                        }finally{RenderTexture.active=oldActive;UnityEngine.Object.Destroy(shot);}
                        AssertHit(Buttons().Single(x=>x.name=="Проверить форму"));
                    }
                    Click("Экран");
                }
            }finally{
                property.SetValue(view,old);
                foreach(int index in added.OrderByDescending(x=>x))groupType.GetMethod("RemoveCustomSize").Invoke(group,new object[]{index});
            }
        }
#endif
        [UnityTest] public IEnumerator ReadingLimits()
        {
            yield return Menu();Click("Начать обучение");
            var terminal=UnityEngine.Object.FindFirstObjectByType<BankComputerController>();
            var desk=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>().GetComponent<RectTransform>();
            string[] keys={"distance","size","height"};
            bool[] present=keys.Select(k=>PlayerPrefs.HasKey("BankVR."+k)).ToArray();
            float[] original=keys.Select(k=>PlayerPrefs.GetFloat("BankVR."+k)).ToArray();
            try{
                foreach(float d in new[]{.48f,1.4f})foreach(float size in new[]{.7f,1.45f})foreach(float offset in new[]{-.25f,.32f}){
                    PlayerPrefs.SetFloat("BankVR.distance",d);PlayerPrefs.SetFloat("BankVR.size",size);PlayerPrefs.SetFloat("BankVR.height",offset);
                    terminal.Recenter();yield return new WaitForSecondsRealtime(.32f);
                    var corners=new Vector3[4];desk.GetWorldCorners(corners);
                    foreach(var corner in corners){var point=Camera.main.WorldToViewportPoint(corner);
                        Assert.That(point.x,Is.InRange(0f,1f));Assert.That(point.y,Is.InRange(0f,1f));Assert.Greater(point.z,0);
                    }
                    AssertHit(Buttons().Single(x=>x.name=="Проверить форму"));
                }
            }finally{
                for(int i=0;i<keys.Length;i++)if(present[i])PlayerPrefs.SetFloat("BankVR."+keys[i],original[i]);else PlayerPrefs.DeleteKey("BankVR."+keys[i]);
            }
        }
        [UnityTest] public IEnumerator LongListsAndTimer()
        {
            yield return Menu();Click("Начать обучение");
            var desktop=UnityEngine.Object.FindFirstObjectByType<BankDesktopUI>();
            var monitor=desktop.GetComponent<RectTransform>();
            Assert.AreEqual(monitor.lossyScale.x,monitor.lossyScale.y,.000001f);
            var b=Buttons().Single(x=>x.name=="Проверить форму");AssertHit(b);
            Click("Экран");yield return new WaitForSecondsRealtime(.35f);
            Assert.AreEqual(monitor.lossyScale.x,monitor.lossyScale.y,.000001f);
            AssertHit(Buttons().Single(x=>x.name=="Проверить форму"));
            desktop.SendMessage("OnApplicationFocus",true);
            yield return new WaitForSecondsRealtime(1.3f);
            desktop.SendMessage("OnApplicationPause",true);
            double ReadTime()=>(double)new ResultManager(folder).Read(data).Single().State["activeSeconds"];
            double before=ReadTime();Assert.Greater(before,.8);
            yield return new WaitForSecondsRealtime(.6f);desktop.SendMessage("OnApplicationFocus",true);
            desktop.SendMessage("OnApplicationPause",false);
            Assert.AreEqual(before,ReadTime(),.02);
            Click("Законодательство");
            while(Buttons().Any(x=>x.name=="Следующие"&&x.interactable))Click("Следующие");
            var scroll=desktop.GetComponentInChildren<ScrollRect>();
            Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;
            yield return null;
            var last=Buttons().Single(x=>x.name.StartsWith("Учебные ПВК"));
            AssertHit(last);Click(last.name);yield return null;Click("К справочнику");
            Click("Экранная клавиатура");Click("ё");Click("ё");Click("ё");Click("Найти");
            Assert.IsTrue(desktop.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("ничего не найдено")));
            Click("Главное меню");double saved=ReadTime();
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(saved,ReadTime(),.01);
            Click("Продолжить прохождение");Click("Обучение · Основное дело",true);
            Assert.AreEqual(saved,ReadTime(),.05);
            Click("Задание");AssertHit(Buttons().Single(x=>x.name=="Проверить форму"));
        }
        [UnityTest] public IEnumerator MultipleChoiceSurvivesNavigation()
        {
            yield return Menu();Click("Демонстрационный режим");
            string id="S02a-1";var keys=ScenarioData.Ids(data.Answers[id]["expected"]).ToArray();Assert.Greater(keys.Length,1);
            Click("Вариант "+keys[0]);Click("Вариант "+keys[1]);Click("Вариант "+keys[0]);
            Click("Сохранить черновик");
            var snapshot=new ResultManager(folder).Read(data).Single();
            CollectionAssert.AreEqual(new[]{keys[1]},ScenarioData.Ids(snapshot.State["drafts"][id]));
            Assert.That(ScoreManager.Fraction(data,id,snapshot.State["drafts"][id]),Is.GreaterThan(0m).And.LessThan(1m));
            Click("Документы");
            var document=Buttons().First(b=>b.name.EndsWith("(D02)"));Click(document.name);yield return WaitImages(1);Click("×");Click("Задание");
            var mark=Buttons().Single(b=>b.name=="Вариант "+keys[1]);Assert.IsTrue(mark.GetComponentsInChildren<Text>().Any(t=>t.text=="☑"));
            Click("Главное меню");yield return Menu();Click("Продолжить прохождение");Click("Демонстрация ·",true);
            Assert.IsTrue(Buttons().Single(b=>b.name=="Вариант "+keys[1]).GetComponentsInChildren<Text>().Any(t=>t.text=="☑"));
        }
        [UnityTest] public IEnumerator IncorrectExam(){yield return Menu();Click("Проверка знаний");yield return Route("main",0);}
        [UnityTest] public IEnumerator MixedExam(){yield return Menu();Click("Проверка знаний");yield return Route("main",2);}
        [UnityTest] public IEnumerator Demonstration(){yield return Menu();Click("Демонстрационный режим");yield return Route("demo",1);}
    }
}
