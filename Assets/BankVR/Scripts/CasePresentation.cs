using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace BankVR
{
    public sealed partial class BankDesktopUI
    {
        string DocTitle(string id)=>data.Docs[id]["title"]+" ("+id+")";
        string RouteTitle(string scope)
        {
            if(scope=="main")return "Основное дело";
            if(scope=="demo")return "Знакомство с делом";
            return (string)data.Files["stages"]["stages"].First(s=>(string)s["id"]==scope)["title"];
        }
        string FieldTitle(string id)
        {
            switch(id){
                case "S06b-10":return "Назначение средств от продажи автомобиля";
                case "S06b-11":return "Получатель средств, переданных знакомым";
                case "S06b-12":return "Получатель перевода Р-171";
                case "S06b-13":return "Получатель перевода Р-184";
                case "S06b-14":return "Определение остатка на счёте";
                default:return (string)data.Fields[id]["label"];
            }
        }
        void Guide()
        {
            if(session==null)Frame();
            PinnedHeader("Знакомство с рабочим местом",session==null?"К выбору режима":"Вернуться к делу",()=>{if(session==null)Menu();else Show();});
            body.Paragraph("Вы — аналитик финансового мониторинга банка «Северная линия». Ваша задача — проверить сведения по делу и зафиксировать профессиональное решение.",19);
            body.Entry("1. Получите поручение","В разделе «Задание» прочитайте, что произошло. Собранные по делу события находятся во «Входящих».");
            if(session!=null && session.Part=="S01a")body.Paragraph(session.Instruction,19);
            body.Entry("2. Изучите материалы","Откройте карточку клиента. В разделе «Операции» выберите строку выписки, чтобы увидеть документ. Ответы клиента поступают в «Переписку».");
            body.Entry("3. Заполните форму","Откройте источник по названию прямо из вопроса. Вернувшись, продолжите с того же поля. Кнопка «Далее» ведёт к следующему полю.");
            body.Entry("4. Подтвердите решение","Черновик можно изменить. На предварительном просмотре проверьте ответы и нажмите основное действие. Первое подтверждение сохраняется в журнале.");
            body.Entry("5. Вернитесь к истории","В «Журнале решений» выберите запись по времени. Справочные тексты доступны в «Нормативной базе».");
            Act("Обозначения в деле",Glossary);
        }
        void Glossary()
        {
            if(session==null)Frame();
            PinnedHeader("Обозначения в деле","К знакомству с рабочим местом",Guide);
            body.Entry("ПОД/ФТ","Противодействие легализации преступных доходов и финансированию терроризма. Так обозначена область работы подразделения.");
            body.Entry("ФЭС","Формализованное электронное сообщение. Его проект, отправка и квитанция отражаются в материалах дела.");
            body.Entry("ПВК","Правила внутреннего контроля банка. В тренажёре доступны учебные ПВК.");
            body.Entry("УКЭП","Усиленная квалифицированная электронная подпись. Упоминается при проверке и подписании документов.");
            body.Entry("Номер операции","Идентифицирует запись о движении денег. Номер в выписке помогает открыть документ, подтверждающий проводку.");
            body.Entry("Номер материала","Код вида D01 обозначает учебный документ. Банковский номер и дата указаны на самом документе.");
            if(session!=null){
                foreach(string id in new[]{"D03","D04","D05","D06","D14","D16","D17","D27","D31"}.Where(session.CanRead))
                    body.Entry(DocTitle(id),id=="D31"?"Ф-02 — идентификатор контроля в квитанции о непринятии.":(string)data.Files["case_data"]["documentRecords"][id]["meta"]);
            }

            if(session!=null)Act("Вернуться к делу",Show);
        }
        void Profile()
        {
            var c=data.Files["case_data"];
            var groups=c["clientCard"] as JObject;
            if(groups==null){
                foreach(var row in ((JObject)c["client"]).Properties())body.Entry(row.Name,(string)row.Value);
            }else foreach(var group in groups.Properties()){
                body.Paragraph(group.Name,20,true);
                if(group.Name=="Основные сведения")body.Entry("ФИО",(string)c["parties"]["К-041"]["name"]);
                if(group.Name=="Идентификация")body.Entry("Номер клиента","К-041");
                if(group.Name=="Доходы")body.Entry("В месяц после налога",Number((decimal)c["monthlyIncomeRub"])+" ₽",true);
                if(group.Name=="Банковский профиль")body.Entry("Номер счёта",(string)c["account"]["account"]);
                foreach(var row in ((JObject)group.Value).Properties())body.Entry(row.Name,(string)row.Value);
            }
            body.Paragraph("Связанные документы",20,true);DocRow("D01");DocRow("D23");
        }
        static string ShortAct(JToken law)
        {
            string act=(string)law["act"];
            var match=System.Text.RegularExpressions.Regex.Match(act,@"№\s*([\d-]+(?:ФЗ|П|У|МР)?)");
            return match.Success?match.Groups[1].Value:act.Split('«')[0].Trim();
        }
        bool IsCodeField(string id)=>id=="S02a-7" || id=="S07a-2";
        string OptionTitle(string id,string label)
        {
            if(!IsCodeField(id))return label;
            var law=Law("code"+label);
            return label+" · "+(string)law["topic"];
        }
        void AnswerLines(string id,JToken value)
        {
            var field=data.Fields[id];
            if(!(value is JArray choices)){
                string label=session.Describe(id,value);
                if((string)field["widget"]=="number"&&ScoreManager.Number(label,out var entered)){
                    string unit=id=="S02a-4"?" %":id=="S02a-6"?"":" ₽";
                    label=ExactNumber(entered)+unit;
                }
                body.Paragraph(DisplayText(label),19);return;
            }
            if(choices.Count==0){body.Paragraph("Ответ не указан",18);return;}
            int i=0;
            foreach(string k in ScenarioData.Ids(choices)){
                string label=(string)field["options"]?[k]??k;
                body.Paragraph(((string)field["widget"]=="order"?(++i)+". ":"• ")+DisplayText(OptionTitle(id,label)),19);
            }
        }
        void Handover(bool inventory,Action back)
        {
            PinnedHeader(inventory?"Опись материалов":"Заключение участника","Вернуться",back);
            if(inventory)AnswerLines("S12a-2",session.State["first"]["S12a-2"]);
            else {
                string full=(string)session.State["authored"]["S12a"]??"";
                // Compose writes chronology and inventory on the first two lines, then the authored conclusion.
                string conclusion=string.Join("\n",full.Split('\n').Skip(2)).Trim();
                if(conclusion.Length==0)body.Paragraph("Заключение не заполнено.",19);
                else foreach(string line in conclusion.Split('\n'))body.Paragraph(DisplayText(line),19);
            }

        }

        sealed class JournalItem
        {
            public string time,title,part;
            public string[] documents;
            public bool decision;
        }
        List<JournalItem> JournalRows()
        {
            var rows=new List<JournalItem>();
            foreach(var e in data.Files["timeline"].Where(e=>session.State["events"][(string)e["id"]]!=null)){
                string[] docIds=ScenarioData.Ids(e["produces"]).ToArray();
                if(docIds.Length>0&&!docIds.Any(session.CanRead))continue;
                rows.Add(new JournalItem{time=(string)e["time"],title=(string)e["description"],part=((string)e["after"]).Split('.')[0],
                    documents=docIds.Where(session.CanRead).ToArray()});
            }
            foreach(var record in ((JObject)session.State["authored"]).Properties()){
                var form=data.Forms["F-"+record.Name];
                rows.Add(new JournalItem{time=(string)form["readOnly"]["scenarioTime"],part=record.Name,
                    title=(string)form["title"],decision=true,documents=Array.Empty<string>()});
            }
            return rows.OrderByDescending(x=>x.time,StringComparer.Ordinal).ThenByDescending(x=>x.decision).ToList();
        }
        void JournalCard(List<JournalItem> rows,int index)
        {
            var item=rows[index];PinnedHeader(item.title,"К списку записей",Show);
            body.Entry("Дата и время дела",CaseTime(item.time));
            body.Entry("Тип записи",item.decision?"Подтверждённое решение участника":"Зарегистрированное событие дела");
            Pair("Более ранняя запись",index+1<rows.Count?(Action)(()=>JournalCard(rows,index+1)):null,
                "Более поздняя запись",index>0?(Action)(()=>JournalCard(rows,index-1)):null);
            foreach(string doc in item.documents)DocRow(doc);
            if(item.decision){
                foreach(string id in ScenarioData.Ids(data.Parts[item.part]["fields"]).Where(id=>session.State["first"][id]!=null)){
                    if(item.part=="S12a" && (id=="S12a-2"||id=="S12a-3"))continue;
                    body.Paragraph(FieldTitle(id),20,true);AnswerLines(id,session.State["first"][id]);
                }
                if(item.part=="S12a"){
                    Act("Открыть заключение",()=>Handover(false,()=>JournalCard(rows,index)));
                    Act("Открыть опись материалов",()=>Handover(true,()=>JournalCard(rows,index)));
                }
                if(session.Mode=="training"||session.Done)
                    foreach(string id in ScenarioData.Ids(data.Parts[item.part]["fields"]).Where(id=>session.State["first"][id]!=null))
                        Act("Разбор · "+FieldTitle(id),()=>{reviewBack=()=>JournalCard(rows,index);ReviewField(id);});
            }

        }
    }
}
