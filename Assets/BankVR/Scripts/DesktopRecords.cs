using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankVR
{
    public sealed partial class BankDesktopUI
    {
        int listPage;
        string lawId,lawFile,lawText="",lawQuery="";
        int lawPage;
        Action returnFromLaw,reviewBack;
        const int Chunk=1800;
        void Query(string value,Action<string> apply)
        {
            float y=body.Reserve(55);var box=ui.Block(body.content,"Поиск",8,y,body.width-175,47,DesktopWidgets.White,true);
            var input=box.gameObject.AddComponent<InputField>();
            input.textComponent=ui.Label(box,"",10,0,box.sizeDelta.x-20,47,20,DesktopWidgets.Ink);
            input.placeholder=ui.Label(box,"Введите слово, номер документа или статьи",10,0,box.sizeDelta.x-20,47,18,DesktopWidgets.Muted);
            input.text=value;input.characterLimit=96;input.onEndEdit.AddListener(s=>{if(s.Trim()!=value)apply(s.Trim());});
            ui.Button(body.content,"Найти",body.width-157,y,148,47,DesktopWidgets.Teal,DesktopWidgets.White,()=>apply(input.text.Trim()),19);
            Act("Экранная клавиатура",()=>SearchKeyboard(input.text,apply));
        }
        void SearchKeyboard(string initial,Action<string> apply)
        {
            WorkArea();body.Paragraph("Поиск по материалам",23,true);
            string value=initial;
            var text=ui.Label(body.content,value,8,body.Reserve(54),body.width-16,50,24,DesktopWidgets.Ink);
            foreach(string keys in new[]{"1234567890","йцукенгшщзхъ","фывапролджэ","ячсмитьбюё","DSVEX-№."})
            {
                float y=body.Reserve(47),width=(body.width-12)/keys.Length;
                for(int i=0;i<keys.Length;i++)
                {
                    char ch=keys[i];
                    ui.Button(body.content,ch.ToString(),6+i*width,y,width-3,43,DesktopWidgets.White,DesktopWidgets.Teal,()=>{
                        if(value.Length<96)value+=ch;text.text=value;
                    },20);
                }
            }
            Pair("Пробел",()=>{value+=" ";text.text=value;},"Стереть",()=>{if(value.Length>0)value=value.Substring(0,value.Length-1);text.text=value;});
            Pair("Назад",Show,"Найти",()=>apply(value.Trim()));
        }
        void DocRow(string id)
        {
            if(!session.CanRead(id))return;var doc=data.Docs[id];float y=body.Reserve(60);
            var img=ui.Rect(body.content,"Миниатюра",10,y,38,53).gameObject.AddComponent<RawImage>();img.color=Color.clear;img.raycastTarget=false;
            StartCoroutine(files.Picture((string)doc["assets"]["preview"],img,null));
            ui.Button(body.content,DocTitle(id),55,y,body.width-60,54,DesktopWidgets.White,DesktopWidgets.Teal,()=>Reader(id),18,true);
        }
        void DocumentList()
        {
            body.Paragraph(tab=="Анкета клиента"?"Карточка клиента":tab,25,true);
            if(tab=="Анкета клиента" && session.CanRead("D01"))
            {
                Profile();return;
            }
            Query(search,q=>{search=q;listPage=0;Show();});
            IEnumerable<string> ids=session.Documents(search);
            if(tab=="Переписка")ids=ids.Where(id=>new[]{"Переписка","Клиентский документ","Следственный орган"}.Contains((string)data.Docs[id]["category"]) || new[]{"D20","D21","D36"}.Contains(id));
            if(tab=="Сообщения")ids=ids.Where(id=>new[]{"D14","D15","D16","D17","D30","D31","D32","D33","D34","D35","D41"}.Contains(id));
            if(tab=="Анкета клиента")ids=ids.Where(id=>id=="D01"||id=="D23");
            var list=ids.ToArray();int last=Math.Max(0,(list.Length-1)/5);listPage=Mathf.Clamp(listPage,0,last);
            if(list.Length==0)body.Paragraph(search.Length>0?"По запросу ничего не найдено.":tab=="Переписка"?"В деле пока нет переписки.":tab=="Сообщения"?"Сообщений пока нет.":"Доступных документов пока нет.",19);
            foreach(string id in list.Skip(listPage*5).Take(5))DocRow(id);
            if(last>0)Pair("Предыдущие",()=>{listPage=Math.Max(0,listPage-1);Show();},"Следующие",()=>{listPage=Math.Min(last,listPage+1);Show();});
            if(!session.Done && (tab=="Сообщения"||tab=="Переписка"))Act("Текущая рабочая форма",()=>Switch("Задание"));
        }
        void Inbox()
        {
            body.Paragraph("Входящие · события дела",25,true);
            if(session.Mode=="demo"){foreach(string id in session.Documents())DocRow(id);return;}
            var entries=data.Files["timeline"].Reverse().Where(x=>session.State["events"][(string)x["id"]]!=null)
                .Where(x=>!ScenarioData.Ids(x["produces"]).Any() || ScenarioData.Ids(x["produces"]).Any(session.CanRead)).ToArray();
            int last=Math.Max(0,(entries.Length-1)/5);listPage=Mathf.Clamp(listPage,0,last);
            if(last>0)Pair("Позднее",()=>{listPage=Math.Max(0,listPage-1);Show();},"Ранее",()=>{listPage=Math.Min(last,listPage+1);Show();});
            foreach(var e in entries.Skip(listPage*5).Take(5))
            {
                var ids=ScenarioData.Ids(e["produces"]).ToArray();
                if(ids.Length>0 && !ids.Any(session.CanRead))continue;
                body.Paragraph(CaseTime((string)e["time"])+"   "+e["description"],19);
                foreach(string id in ids.Where(session.CanRead))DocRow(id);
            }
        }
        void Operations()
        {
            body.Paragraph("Операции по счёту",25,true);
            if(!session.CanRead("D02")){body.Paragraph("Выписка по счёту ещё не поступила.");return;}
            body.Paragraph((string)data.Files["case_data"]["account"]["account"]+"   ·   Суммы в рублях",18);
            StatementRow(new[]{"Операция","Дата и время","Вид","Приход","Расход","Остаток"},null);
            foreach(var tx in data.Files["case_data"]["transactions"])
            {
                string id=(string)tx["documentId"];if(!session.CanRead(id))continue;
                bool deposit=(string)tx["target"]==(string)data.Files["case_data"]["account"]["account"];
                string amount=Number((decimal)tx["amount"]);
                StatementRow(new[]{(string)tx["id"],CaseTime((string)tx["time"]),(string)tx["kind"],deposit?amount:"—",deposit?"—":amount,Number((decimal)tx["balanceAfter"])},()=>Reader(id));
            }
            DocRow("D02");if(!session.Done)Act("Открыть аналитическую карточку",()=>Switch("Задание"));
        }
        void StatementRow(string[] cells,Action open)
        {
            float y=body.Reserve(49),w=body.width-12;
            var row=ui.Block(body.content,cells[0],6,y,w,47,open==null?DesktopWidgets.Pale:DesktopWidgets.White,open!=null);
            if(open!=null){var b=row.gameObject.AddComponent<Button>();b.targetGraphic=row.GetComponent<Image>();b.onClick.AddListener(()=>open());}
            float[] fractions={.13f,.23f,.13f,.17f,.17f,.17f};float x=0;
            for(int i=0;i<cells.Length;i++){
                float cw=i==cells.Length-1?w-x:w*fractions[i];
                ui.Label(row,cells[i],x+8,0,cw-16,47,18,open!=null&&i==0?DesktopWidgets.Teal:DesktopWidgets.Ink,
                    open==null,i>=3?TextAnchor.MiddleRight:TextAnchor.MiddleLeft);
                x+=cw;
            }
        }
        void Journal()
        {
            body.Paragraph("Журнал решений",26,true);
            var rows=JournalRows();
            if(rows.Count==0){body.Paragraph("Зарегистрированных действий пока нет.");return;}
            int last=(rows.Count-1)/7;listPage=Mathf.Clamp(listPage,0,last);
            body.Paragraph("Сначала новые записи   ·   "+(listPage*7+1)+"–"+Math.Min(listPage*7+7,rows.Count)+" из "+rows.Count,18);
            for(int i=listPage*7;i<Math.Min(listPage*7+7,rows.Count);i++){
                int index=i;var item=rows[i];
                string kind=item.decision?"Решение участника":"Событие дела";
                string source=item.documents.Length>0?"   ·   "+string.Join(", ",item.documents.Select(DocTitle)):"";
                string caption=item.title+source;
                float col=184, textWidth=body.width-col-40;
                string when=CaseTime(item.time)+"\n"+kind;
                float h=Mathf.Max(body.ButtonHeight(caption,textWidth,18),body.ButtonHeight(when,col-14,16));
                var row=ui.Block(body.content,item.title+" · "+kind,6,body.Reserve(h+5),body.width-12,h,DesktopWidgets.White,true);
                var button=row.gameObject.AddComponent<Button>();button.targetGraphic=row.GetComponent<Image>();button.onClick.AddListener(()=>JournalCard(rows,index));
                ui.Label(row,when,10,0,col-14,h,16,DesktopWidgets.Muted);
                ui.Label(row,caption,col,0,textWidth,h,18,DesktopWidgets.Teal);
            }
            if(last>0)Pair("Новые записи",listPage>0?(Action)(()=>{listPage--;Show();}):null,
                "Ранние записи",listPage<last?(Action)(()=>{listPage++;Show();}):null);
        }
        void Report()
        {
            if(!session.Done)return;PinnedHeader(session.Scope=="main"?"Итоговый отчёт":"Отчёт · "+RouteTitle(session.Scope));
            var summary=ResultManager.Summary(session).Split('\n');
            body.Paragraph(summary[0],25,true);
            body.Entry("Критические ошибки",((JObject)session.State["critical"]).Count.ToString());
            body.Entry("Решения",summary[1]);body.Entry("Прохождение",summary[2]);
            body.Paragraph("Профессиональные компетенции",21,true);
            foreach(var c in data.Files["critical_errors"].Where(x=>session.State["critical"][(string)x["id"]]!=null))
                Act(c["id"]+"   "+c["reason"]+"   ·   Основание",()=>OpenLaw((string)c["remedy"]));
            foreach(string skill in ScenarioData.Ids(data.Scoring["skills"]))
            {
                var f=((JObject)session.State["fractions"]).Properties().Where(p=>(string)data.Scoring["fieldSkills"][p.Name]==skill).ToArray();
                if(f.Length==0)continue;
                body.Entry(skill,Number(ScoreManager.Round(f.Average(p=>(decimal)p.Value)*100))+"\u00a0%",true);
                foreach(var p in f.Where(v=>(decimal)v.Value<1))Act("Повторить · "+FieldTitle(p.Name),()=>ReviewField(p.Name));
            }
            if(session.Scope=="main")
            {
                Act("Открыть заключение",()=>Handover(false,Show));Act("Открыть опись материалов",()=>Handover(true,Show));
                if(session.CanRead("D22"))Act(DocTitle("D22"),()=>Reader("D22"));
                Act("Эталонная схема движения средств",()=>ReviewImage());
                foreach(var variant in ((JObject)data.Files["variants"]).Properties())Act(RouteTitle(variant.Name)+" ("+variant.Name+")",()=>StartCase(session.Mode,variant.Name));
            }
            else foreach(string id in session.Documents().Where(id=>(string)data.Docs[id]["visibleAfter"]==session.Part))DocRow(id);
            Act("Все ответы и нормативные основания",()=>Switch("Журнал решений"));
        }
        void ReviewField(string id)
        {
            if(session.State["first"][id]==null || (!session.Done && session.Mode!="training"))return;
            if(reviewId!=id)correction=(session.State["corrections"][id]??session.State["first"][id]).DeepClone();
            reviewId=id;WorkArea();body.Paragraph(FieldTitle(id),25,true);
            decimal fraction=(decimal)session.State["fractions"][id];body.Entry("Результат задания",fraction==1?"Ответ верный":Number(ScoreManager.Round(fraction*100))+" %",true);
            body.Paragraph("Первоначальный ответ",19,true);AnswerLines(id,session.State["first"][id]);
            var h=data.Files["hints"]["fields"][id];
            if(session.Done || session.State["corrections"][id]!=null){
                if(session.State["corrections"][id]!=null){body.Paragraph("Исправление участника",19,true);AnswerLines(id,session.State["corrections"][id]);}
                var expected=data.Answers[id]["expected"];
                if(fraction<1){body.Paragraph("Правильное решение",19,true);AnswerLines(id,expected);}
                string note=(string)h["review"];
                string prefix="Правильная запись: ";if(note.StartsWith(prefix,StringComparison.Ordinal)){string answer=session.Describe(id,expected).Replace(" · ","; ");if(note.StartsWith(prefix+answer+". ",StringComparison.Ordinal))note=note.Substring(prefix.Length+answer.Length+2);}
                if(!string.IsNullOrWhiteSpace(note))body.Paragraph(DisplayText(note),19);
            }
            else
            {
                body.Paragraph((string)h["focus"],19);
                foreach(string opt in ScenarioData.Ids(session.State["first"][id]))
                    if(h["wrongOptions"]?[opt]!=null)body.Paragraph((string)h["wrongOptions"][opt],18);
                foreach(string opt in ScenarioData.Ids(data.Answers[id]["expected"]).Except(ScenarioData.Ids(session.State["first"][id])))
                    if(h["omissions"]?[opt]!=null)body.Paragraph((string)h["omissions"][opt],18);
            }
            var sources=ScenarioData.Ids(data.Fields[id]["sourceDocuments"]).Where(session.CanRead).ToArray();
            if(sources.Length>0){body.Paragraph("Материалы для проверки",20,true);foreach(string doc in sources)DocRow(doc);}
            var laws=ScenarioData.Ids(h["laws"]).ToArray();
            if((string)data.Fields[id]["widget"]=="number"||id=="S06b-14")laws=Array.Empty<string>();
            if(laws.Length>0){
                body.Paragraph("Справочно по этапу",19,true);
                if(IsCodeField(id))laws=laws.Concat(((JObject)data.Fields[id]["options"]).Properties().Select(o=>"code"+(string)o.Value)).Distinct().ToArray();
                foreach(string lid in laws)Act(ShortAct(Law(lid))+" · "+Law(lid)["ref"],()=>{
                    string previousTab=tab;
                    float position=body.scroll.verticalNormalizedPosition;
                    returnFromLaw=()=>{tab=previousTab;lawId=null;lawFile=null;Show();ReviewField(id);Canvas.ForceUpdateCanvases();body.scroll.verticalNormalizedPosition=position;};
                    OpenLaw(lid);
                });
            }
            if(session.Mode=="training"&&fraction<1)
            {
                body.Paragraph("Исправление",20,true);FieldControls(id,correction,v=>correction=v);
                Act("Сохранить исправление и открыть разбор",()=>{session.Correct(id,correction);session.Hint(id,3);Flush();ReviewField(id);});
            }
            Act("Вернуться",()=>{reviewId=null;var back=reviewBack;reviewBack=null;if(back!=null)back();else Show();});
        }
        JToken Law(string id)=>data.Files["legislation"]["records"].First(x=>(string)x["id"]==id);
        void OpenLaw(string id){lawId=id;lawFile=null;tab="Законодательство";Show();}
        void LawPage()
        {
            if(returnFromLaw!=null)PinnedHeader("Нормативный справочник","К разбору ответа",()=>{var back=returnFromLaw;returnFromLaw=null;back();});
            else body.Paragraph("Нормативный справочник",25,true);
            if(lawFile!=null)
            {
                var cat=data.Files["lawCatalog"][lawFile];int max=Math.Max(1,(lawText.Length+Chunk-1)/Chunk);
                body.Paragraph(cat["label"]+"   ·   фрагмент "+(lawPage+1)+" / "+max,19,true);
                Query(lawQuery,q=>{lawQuery=q;int start=(lawPage+1)*Chunk;int at=start<lawText.Length?lawText.IndexOf(q,start,StringComparison.OrdinalIgnoreCase):-1;if(at<0)at=lawText.IndexOf(q,StringComparison.OrdinalIgnoreCase);if(at>=0)lawPage=at/Chunk;else message="Совпадений нет";Show();});
                Pair("Предыдущий фрагмент",()=>{lawPage=Math.Max(0,lawPage-1);Show();},"Следующий фрагмент",()=>{lawPage=Math.Min(max-1,lawPage+1);Show();});
                Act("К справочнику",()=>{lawFile=null;lawText="";Show();});
                if(cat["pages"]!=null)Act("Факсимиле оригинала",()=>LawImage(0));
                if(lawText.Length>0)body.Paragraph(lawText.Substring(lawPage*Chunk,Math.Min(Chunk,lawText.Length-lawPage*Chunk)),19);return;
            }
            if(lawId!=null)
            {
                var l=Law(lawId);body.Entry("Нормативный акт",(string)l["act"]);body.Entry("Положение",(string)l["ref"]);if(l["topic"]!=null)body.Entry("Тема справки",(string)l["topic"]);body.Paragraph("Выдержка",19,true);body.Paragraph((string)l["context"],20);
                Act("Открыть доступный текст",()=>FullLaw((string)l["local"]));Act("Все нормы",()=>{lawId=null;Show();});Act("Вернуться к делу",()=>Switch(session.Done?"Отчёт":"Задание"));return;
            }
            Query(search,q=>{search=q;listPage=0;Show();});
            var all=data.Files["legislation"]["records"];string stage=session.Done?"":(string)data.Parts[session.Part]["stage"];
            var matches=all.Where(x=>(x["act"]+" "+x["ref"]+" "+x["context"]+" "+x["quote"]+" "+x["topic"]).IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)
                .OrderByDescending(x=>ScenarioData.Ids(x["stageIds"]).Contains(stage)).ToArray();
            int last=Math.Max(0,(matches.Length-1)/5);listPage=Mathf.Clamp(listPage,0,last);
            if(matches.Length==0)body.Paragraph("По запросу ничего не найдено.",19);
            foreach(var l in matches.Skip(listPage*5).Take(5)){
                string act=(string)l["act"];
                int quote=act.IndexOf('«');if(quote>0)act=act.Substring(0,quote).TrimEnd();
                string quoteText=(string)l["quote"]??(string)l["context"];
                string excerpt=Short(quoteText,88);
                if(excerpt.EndsWith("…") && excerpt.LastIndexOf(' ')>45)excerpt=excerpt.Substring(0,excerpt.LastIndexOf(' '))+"…";
                string title=ShortAct(l)+"   ·   "+l["ref"]+(l["topic"]==null?"":"   ·   "+l["topic"]);
                float h=body.ButtonHeight(title,body.width-38,18)+body.ButtonHeight(excerpt,body.width-38,17)-9;
                var row=ui.Button(body.content,title,6,body.Reserve(h+4),body.width-12,h,DesktopWidgets.White,DesktopWidgets.Teal,()=>OpenLaw((string)l["id"]),18,true);
                var heading=row.GetComponentInChildren<Text>();float hh=body.ButtonHeight(title,body.width-38,18)-4;
                heading.rectTransform.sizeDelta=new Vector2(body.width-36,hh);
                ui.Label(row.transform,excerpt,12,hh-3,body.width-36,h-hh,17,DesktopWidgets.Muted);
            }
            if(last>0)Pair("Предыдущие",listPage>0?(Action)(()=>{listPage--;Show();}):null,"Следующие",listPage<last?(Action)(()=>{listPage++;Show();}):null);
            Act("Учебные ПВК банка «Северная линия»",()=>FullLaw("Law/PVK.txt"));
        }
        static string Short(string s,int n)=>s.Length<=n?s:s.Substring(0,n-1)+"…";
        void FullLaw(string path)
        {
            var c=data.Files["lawCatalog"][path];if(c==null)return;
            lawFile=path;lawPage=0;lawQuery="";lawText="";Show();
            StartCoroutine(files.Read((string)c["file"],s=>{if(screen=="case"&&tab=="Законодательство"&&lawFile==path){lawText=s;Show();}},e=>{if(footer)footer.text=e;}));
        }
    }
}
