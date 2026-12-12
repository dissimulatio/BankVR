using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankVR
{
    public sealed partial class BankDesktopUI
    {
        bool pendingSkip,receiptExpanded;
        string reviewId,help="",editId,calc="",operand="",operation="";
        JToken correction;
        void TaskPage()
        {
            var part=data.Parts[session.Part];var form=session.Form;var ids=session.FieldIds.ToArray();
            fieldIndex=Mathf.Clamp(fieldIndex,0,ids.Length);string pid=session.Part;
            var stage=data.Files["stages"]["stages"].FirstOrDefault(s=>(string)s["id"]==(string)part["stage"]);
            bool preview=fieldIndex==ids.Length;
            string widget=preview?"":(string)data.Fields[ids[fieldIndex]]["widget"];
            bool compact=widget=="number" || widget=="order";
            if(!preview && !compact)body.Paragraph((string)(stage?["title"]??form["title"]),24,true);
            if(fieldIndex==0 && !compact)
            {
                if(session.Mode=="demo"&&pid=="S02a")body.Paragraph("Вы работаете с выпиской клиента. Выберите операции в форме, затем проверьте заполненные поля.",18);
                if(pid=="V01a")ProcessingEvents();
                body.Paragraph(pid=="S01a"?"Система выделила перевод на 1 850 000 ₽. Сверьте его с анкетой клиента и историей операций.":pid=="S08b"?"Проверьте квитанцию и укажите основание записи.":session.Instruction,19);
                if(part["legalNote"]!=null)body.Paragraph((string)part["legalNote"],18);
            }
            if(fieldIndex==ids.Length)
            {
                PreviewDocument(pid);
                if(pid=="X01d"){
                    var record=session.State["view"];
                    body.Paragraph("Повторная оценка риска после отказа   ·   "+((string)record["riskAfterRefusal"]??"решение не указано"),20,true);
                    Pair("Сохранить текущий уровень",()=>{record["riskAfterRefusal"]="Сохранить уровень с учётом дополнительных сведений";Flush();Show();},
                         "Передать на пересмотр",()=>{record["riskAfterRefusal"]="Направить на повторную оценку с учётом Р-205";Flush();Show();});
                }
                if(pid=="S09a")body.Paragraph("Подтверждение запускает учебную сверку подписей и канала доставки. Протокол появится в материалах следующего поручения.",18);
                if(pid=="S08a")body.Paragraph("Подтверждение передаёт проект на учебную подпись. Журнал отразит передачу сообщения и получение квитанции.",18);
                if(pendingSkip)body.Paragraph("Остались пустые поля. Подтверждение сохранит пропуски в первой попытке.",19,true);
                ActionRow("Назад к полям",()=>Field(ids.Length-1),pendingSkip?"Подтвердить с пропусками":(string)form["submit"],()=>Submit(pid,pendingSkip));return;
            }
            string id=ids[fieldIndex];var f=data.Fields[id];
            string step=(string)form["title"];
            if(pid=="S06b"){
                int n=int.Parse(id.Split('-')[1]);
                step=n==1?"Анализ пояснений":n<=3?"Роли участников":n==5?"Дополнительная проверка":n<10?"Статус сведений":"Схема движения средств";
            }
            if(!compact && ids.Length>1)body.Paragraph(step+"   ·   "+(fieldIndex+1)+" / "+ids.Length,19,true);
            var src=ScenarioData.Ids(f["sourceDocuments"]).Where(session.CanRead).ToArray();
            void Materials(){
                if(src.Length==1)Act(DocTitle(src[0]),()=>Reader(src[0]));
                if(src.Length>1)Pair(DocTitle(src[0]),()=>Reader(src[0]),"Связанные материалы ("+src.Length+")",()=>Sources(id));
            }
            bool sourcesBelow=compact || pid=="S08b" || pid=="S01a";
            if(!sourcesBelow)Materials();
            float questionTop=body.content.sizeDelta.y;
            body.Paragraph(FieldTitle(id),23,true);
            if(id.StartsWith("S06b-") && int.Parse(id.Split('-')[1])>=10)Flow(id);
            else FieldControls(id,session.State["drafts"][id],v=>session.Draft(id,v));
            if(sourcesBelow)Materials();
            if(pid=="S08b"){
                Act(receiptExpanded?"Скрыть ход обработки":"Ход обработки ФЭС",()=>{receiptExpanded=!receiptExpanded;Show();});
                if(receiptExpanded)ProcessingEvents();
            }
            if(fieldIndex==0 && compact){body.Paragraph(session.Instruction,19);if(part["legalNote"]!=null)body.Paragraph((string)part["legalNote"],18);}
            ActionRow("Назад",fieldIndex>0?(Action)(()=>Field(fieldIndex-1)):null,fieldIndex==ids.Length-1?"Проверить форму":"Далее",()=>Field(fieldIndex+1));
            if(session.Mode=="training")
            {
                Pair("Ориентир",()=>Help(id,1),"Где искать",()=>Help(id,2));
                if(help.Length>0)body.Paragraph(help,19);
            }
            Act("Сохранить черновик",()=>{Flush();message="Черновик сохранён";PaintStatus();});
            if(body.content.sizeDelta.y>body.scroll.viewport.rect.height){
                var hint=ui.Button(area,"Продолжение ↓",WorkWidth-380,WorkBottom-WorkTop,184,44,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>body.Page(-1),17);
                body.scroll.onValueChanged.AddListener(v=>hint.interactable=v.y>.01f);
                ui.Button(area,"К вопросу ↑",WorkWidth-190,WorkBottom-WorkTop,184,44,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{
                    float travel=body.content.rect.height-body.scroll.viewport.rect.height;
                    body.scroll.verticalNormalizedPosition=travel>0?1-Mathf.Clamp01(questionTop/travel):1;
                },17);
            }
        }
        void ProcessingEvents()
        {
            foreach(var e in data.Files["timeline"].Where(e=>session.State["events"][(string)e["id"]]!=null &&
                ((string)e["after"]=="S08a.committed"||(string)e["after"]=="S08b.enter"||(string)e["scope"]=="V01")))
                body.Entry(CaseTime((string)e["time"]),(string)e["description"]);
        }
        void PreviewDocument(string pid)
        {
            var form=session.Form;
            body.Paragraph((string)form["title"],25,true);
            body.Paragraph("Предварительный просмотр   /   Черновик",18);
            if(pid=="S07a"||pid=="S08a"){
                body.Entry("Дело",CaseNumber+"   ·   "+CaseTime((string)form["readOnly"]["scenarioTime"]));
                if(session.CanRead("D01"))body.Entry("Клиент",(string)data.Files["case_data"]["parties"]["К-041"]["name"]);
                body.Entry("Составитель",(string)form["readOnly"]["analyst"]);
            }
            if(pid=="S07a"){
                body.Paragraph("Финансовые показатели",20,true);
                foreach(string id in new[]{"S02a-2","S02a-3","S05a-6","S05a-7"}){
                    if(!data.Fields.ContainsKey(id)|| (string)data.Fields[id]["widget"]!="number")continue;
                    var value=session.State["first"][id];
                    string label=id=="S02a-2"?"Внесено наличными":id=="S02a-3"?"Исполнено переводов":id=="S05a-6"?"Подтверждено документами":"Документально не подтверждено";
                    body.Entry(label,ScoreManager.Number((string)value,out var amount)?Number(amount)+"\u00a0₽":"Не указано",true);
                }
            }
            foreach(string id in session.FieldIds){
                string section=null;
                switch(id){
                    case "S08a-1":section="Реквизиты сообщения";break;
                    case "S08a-4":section="Обоснование";break;
                    case "S08a-5":section="Предложенный порядок обработки";break;
                    case "S08a-6":section="Операции и участники";break;
                    case "S08a-8":section="Распоряжение";break;
                    case "S07a-1":section="Операции и обстоятельства";break;
                    case "S07a-2":section="Признаки необычных операций";break;
                    case "S07a-3":section="Аналитический вывод";break;
                    case "S07a-4":section="Предлагаемое решение";break;
                }
                if(section!=null)body.Paragraph(section,20,true);
                var value=session.State["drafts"][id];
                string display=session.Describe(id,value);
                if((string)data.Fields[id]["widget"]=="number" && ScoreManager.Number(display,out var entered))display=Number(entered);
                if(id=="S08a-1"){
                    int split=display.IndexOf(", ",StringComparison.Ordinal);
                    body.Entry("Адресат",split<0?display:display.Substring(0,split));
                    body.Entry("Канал направления",split<0?"Не указан":display.Substring(split+2));
                }else if(IsCodeField(id) || (value is JArray array && array.Count>1) || display.Length>82){
                    body.Paragraph(FieldTitle(id),19,true);AnswerLines(id,value);
                }else body.Entry(FieldTitle(id),display);
                if(id=="S08a-6"||id=="S07a-1"){
                    var selected=ScenarioData.Ids(value).Select(k=>(string)data.Fields[id]["options"][k]).ToArray();
                    foreach(var tx in data.Files["case_data"]["transactions"])
                        if(session.CanRead((string)tx["documentId"]) && selected.Contains((string)tx["id"]))
                            body.Entry((string)tx["id"],CaseTime((string)tx["time"])+"   ·   "+Number((decimal)tx["amount"])+"\u00a0₽");
                }
            }
            Act("Полный текст документа",()=>{
                WorkArea(true);body.Paragraph((string)form["title"],24,true);
                foreach(string line in session.Compose(pid,session.State["drafts"]).Split('\n'))body.Paragraph(DisplayText(line),19);
                ActionRow("К реквизитам",Show,"Назад к полям",()=>Field(session.FieldIds.Count()-1));
            });
        }
        void Sources(string id)
        {
            WorkArea();body.Paragraph("Материалы поля",25,true);
            foreach(string k in ScenarioData.Ids(data.Fields[id]["sourceDocuments"]).Where(session.CanRead))DocRow(k);
            Act("Применимые нормы",()=>Switch("Законодательство"));Act("Вернуться к полю",Show);
        }
        void Help(string id,int level){help=session.Hint(id,level);Flush();Show();body.scroll.verticalNormalizedPosition=0;}
        void ResetFieldEditor(){help="";calc="";operand="";operation="";editId=null;}
        void Field(int i){Remember();fieldIndex=i;ResetFieldEditor();pendingSkip=false;Show();Flush();}
        void Submit(string pid,bool skip)
        {
            if(pid!=session.Part)return;
            Flush();
            if(!session.Commit(pid,skip)){pendingSkip=true;Show();body.scroll.verticalNormalizedPosition=0;return;}
            CloseReaders();fieldIndex=0;receiptExpanded=false;ResetFieldEditor();pendingSkip=false;reviewId=null;
            tab=session.Done?"Отчёт":"Задание";message="";
            AudioManager.Play("Notice");Frame();Navigation();Show();Flush();
        }
        void FieldControls(string id,JToken initial,Action<JToken> write)
        {
            var f=data.Fields[id];string widget=(string)f["widget"];
            if(widget=="number"){NumberPad(id,(string)initial,write);return;}
            var selected=ScenarioData.Ids(initial).ToList();var labels=new Dictionary<string,Text>();
            var options=((JObject)f["options"]).Properties().ToArray();
            string instruction=widget=="single"?"Выберите один вариант":widget=="multiple"?"Выберите все подходящие варианты":"Расставьте события по порядку. Нажмите строку, чтобы добавить или убрать её.";
            body.Paragraph(widget=="order"?instruction:instruction+"   ·   Вариантов: "+options.Length,18);
            if(widget=="order")body.Paragraph("Выбрано "+selected.Count+" из "+options.Length,18);
            if(widget=="order")options=options.OrderBy(p=>selected.Contains(p.Name)?selected.IndexOf(p.Name):int.MaxValue).ToArray();
            foreach(var opt in options)
            {
                string key=opt.Name;float y=body.Reserve(0);
                string title=OptionTitle(id,(string)opt.Value);
                if(id=="S02a-1" || id=="S02a-7")
                {
                    var tx=data.Files["case_data"]["transactions"].FirstOrDefault(x=>(string)x["id"]==title);
                    if(tx!=null)title+="   ·   "+tx["kind"]+"   "+Number((decimal)tx["amount"])+"\u00a0₽";
                }
                var item=ui.Block(body.content,"Вариант "+key,8,y,body.width-16,52,DesktopWidgets.White,true);
                bool movable=widget=="order"&&selected.Contains(key);
                float textWidth=body.width-(movable?208:92);
                var l=ui.Label(item,title,62,7,textWidth,38,19,DesktopWidgets.Ink);
                float h=Mathf.Max(48,l.preferredHeight+16);l.rectTransform.sizeDelta=new Vector2(textWidth,h-12);
                item.sizeDelta=new Vector2(body.width-16,h);body.Reserve(h+5);
                labels[key]=ui.Label(item,"",9,0,46,h,20,DesktopWidgets.Teal,true,TextAnchor.MiddleCenter);
                var button=DesktopWidgets.AttachButton(item);
                button.onClick.AddListener(()=>
                {
                    if(widget=="single"){selected.Clear();selected.Add(key);}
                    else if(!selected.Remove(key))selected.Add(key);
                    write(new JArray(selected));Mark(labels,selected,widget);AudioManager.Play("Click");Flush();if(widget=="order")ShowEditor();
                });
                if(movable){
                    int index=selected.IndexOf(key);
                    void Move(int change){float position=body.scroll.verticalNormalizedPosition;selected.RemoveAt(index);selected.Insert(index+change,key);write(new JArray(selected));Flush();ShowEditor();Canvas.ForceUpdateCanvases();body.scroll.verticalNormalizedPosition=position;}
                    float x=item.sizeDelta.x-106;
                    ui.Button(item,"↑",x,2,49,h-4,DesktopWidgets.Pale,DesktopWidgets.Teal,index>0?(Action)(()=>Move(-1)):null,18);
                    ui.Button(item,"↓",x+52,2,49,h-4,DesktopWidgets.Pale,DesktopWidgets.Teal,index<selected.Count-1?(Action)(()=>Move(1)):null,18);
                }
            }
            Mark(labels,selected,widget);
            if(widget=="order"&&selected.Count>0)body.Paragraph("Стрелки перемещают выбранное событие на одну позицию.",17);
        }
        static void Mark(Dictionary<string,Text> labels,List<string> selected,string widget)
        {
            foreach(var pair in labels){int i=selected.IndexOf(pair.Key);pair.Value.text=widget=="multiple"?(i<0?"☐":"☑"):widget=="order"?(i<0?"—":(i+1).ToString()):(i<0?"○":"●");}
        }
        void NumberPad(string id,string initial,Action<JToken> write,bool allowCalc=true)
        {
            string value=initial??"";
            if(allowCalc)Pair("Ввод в поле",()=>{editId=null;ShowEditor();},"Калькулятор",()=>{editId=id;calc="";operand="";operation="";ShowEditor();});
            var display=ui.Label(body.content,"Поле   "+value,12,body.Reserve(49),body.width-20,48,25,DesktopWidgets.Ink,true);
            bool computing=editId==id;
            var readout=ui.Label(body.content,computing?"Калькулятор   "+operand+" "+operation+" "+calc:"Режим ввода в поле",12,body.Reserve(42),body.width-20,40,20,DesktopWidgets.Muted);
            Action redraw=()=>{display.text="Поле   "+value;readout.text=computing?"Калькулятор   "+operand+" "+operation+" "+calc:"Режим ввода в поле";};
            string[] keys={"7","8","9","/","4","5","6","×","1","2","3","−","0",",","⌫","+","C",".","=","В поле"};
            float w=(body.width-18)/4;
            for(int i=0;i<keys.Length;i++)
            {
                string key=keys[i];float y=body.content.sizeDelta.y;
                if(i%4==0)body.Reserve(48);else y-=48;
                ui.Button(body.content,key,6+(i%4)*w,y,w-4,44,DesktopWidgets.White,DesktopWidgets.Teal,()=>{
                    string raw=computing?calc:value;
                    if(key=="В поле"){if(computing && ScoreManager.Number(calc,out _)){value=calc;write(new JValue(value));Flush();}redraw();return;}
                    if(key=="=" || key=="+" || key=="−" || key=="×" || key=="/")
                    {
                        if(!computing){computing=true;editId=id;calc=value;operand=operation="";}
                        if(operation.Length>0 && ScoreManager.Number(operand,out var a) && ScoreManager.Number(calc,out var b))
                        {
                            try{decimal result=operation=="+"?a+b:operation=="−"?a-b:operation=="×"?a*b:a/b;calc=result.ToString("0.####################",CultureInfo.InvariantCulture);}
                            catch(ArithmeticException){calc="";operand="";operation="";readout.text="Ошибка вычисления";return;}
                        }
                        operation=key=="="?"":key;operand=operation.Length==0?"":calc;if(operation.Length>0)calc="";
                    }
                    else
                    {
                        if(computing && key=="C")operand=operation="";
                        if((key=="," || key==".") && (raw.Contains(",") || raw.Contains(".")))return;
                        raw=key=="C"?"":key=="⌫"?(raw.Length>0?raw.Substring(0,raw.Length-1):""):raw.Length<28?raw+key:raw;
                        if(computing)calc=raw;else{value=raw;write(new JValue(value));Flush();}
                    }
                    redraw();
                },19);
            }
        }
        void ShowEditor(){if(reviewId!=null)ReviewField(reviewId);else Show();}
        static readonly string[] Nodes={"Продажа автомобиля","Ракитов","Счёт Воронова","Получатель · Армения","Получатель · Казахстан","Остаток","Источник не установлен"};
        static readonly string[] Status={"Банковская операция","Версия по документам","Со слов клиента","Требует проверки"};
        void Flow(string id)
        {
            var edges=(JObject)session.State["flow"];
            if(!(edges[id] is JObject))edges[id]=new JObject();
            var edge=(JObject)edges[id];
            string[] dest={"Счёт Воронова","Получатель · Армения","Получатель · Казахстан","Остаток","Источник не установлен"};
            body.Paragraph(edge["from"]==null?"Редактирование связи":edge["from"]+" → "+(edge["to"]??"Выберите получателя"),19,true);
            body.Paragraph("Оценивается направление связи. Сумма и статус на схеме — заметки.",18);
            FlowDiagram(edges,id);
            Act("Развернуть схему",()=>{WorkArea();body.Paragraph("Движение денежных средств",24,true);FlowDiagram(edges,id);
                body.Paragraph("Банковская операция подтверждена проведением по счёту. «Со слов клиента» — версия клиента. Статус каждой связи указан в списке. Остаток — средства на счёте после переводов.",17);
                body.Paragraph("Связи участника",20,true);
                foreach(var saved in edges.Properties().Where(p=>p.Value["from"]!=null && p.Value["to"]!=null)){
                    string amount=(string)saved.Value["amount"];
                    body.Paragraph(saved.Value["from"]+" → "+saved.Value["to"],19,true);
                    body.Entry("Сумма",ScoreManager.Number(amount,out var n)?Number(n)+" ₽":"Не указана",true);
                    body.Entry("Статус сведений",(string)saved.Value["status"]??"Не указан участником");
                }
                Act("К редактированию связи",Show);});
            string source=id.EndsWith("-10")?Nodes[0]:id.EndsWith("-11")?Nodes[1]:Nodes[2];
            Act("Выбрать начальный узел",()=>Pick("Начальный узел",Nodes,s=>{
                if(s!=source){message="Открыта связь «"+(string)data.Fields[id]["sourceNode"]+"». Выберите соответствующий начальный узел.";Show();return;}
                edge["from"]=s;Flush();Show();
            }));
            Act("Выбрать конечный узел",()=>Pick("Конечный узел",dest,s=>{if(edge["from"]==null){message="Сначала выберите начальный узел";Show();return;}edge["to"]=s;session.Draft(id,new JArray((Array.IndexOf(dest,s)+1).ToString()));Flush();Show();}));
            Act("Статус сведений",()=>Pick("Статус связи",Status,s=>{edge["status"]=s;Flush();Show();}));
            if(edge.HasValues)Act("Удалить связь",()=>{edges.Remove(id);session.Draft(id,new JArray());Flush();Show();});
            Act("Указать сумму",()=>{WorkArea();editId=null;body.Paragraph("Сумма связи, руб.");NumberPad(id,(string)edge["amount"],v=>edge["amount"]=v,false);Act("Сохранить связь",()=>{Flush();Show();});});
        }
        void FlowDiagram(JObject edges,string current)
        {
            float y=body.Reserve(250);var graph=ui.Block(body.content,"Схема связей",6,y,body.width-12,244,DesktopWidgets.White);
            float w=graph.sizeDelta.x;
            var xy=new[]{new Vector2(132,58),new Vector2(132,180),new Vector2(w*.5f,102),new Vector2(w-132,44),new Vector2(w-132,122),new Vector2(w-132,200),new Vector2(w*.5f,209)};
            foreach(var edge in edges.Properties())
            {
                int a=Array.IndexOf(Nodes,(string)edge.Value["from"]),b=Array.IndexOf(Nodes,(string)edge.Value["to"]);
                if(a<0 || b<0 || a==b)continue;
                Vector2 delta=xy[b]-xy[a];
                var offset=delta/Mathf.Max(Mathf.Abs(delta.x)/104f,Mathf.Abs(delta.y)/24f);
                var start=xy[a]+offset;var end=xy[b]-offset;delta=end-start;
                string status=(string)edge.Value["status"];
                var color=status==Status[0]?DesktopWidgets.Teal:status==Status[2]?DesktopWidgets.Hex("875518"):DesktopWidgets.Muted;
                var line=ui.Block(graph,"Связь",start.x,start.y,delta.magnitude,3,color);
                line.localEulerAngles=new Vector3(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
                var at=end;
                var head=ui.Rect(graph,"Направление",at.x,at.y,0,0);
                head.localEulerAngles=line.localEulerAngles;
                foreach(float angle in new[]{-32f,32f}) {
                    var arm=ui.Block(head,"Стрелка",0,0,13,3,color);
                    arm.localEulerAngles=new Vector3(0,0,180+angle);
                }
            }
            for(int i=0;i<Nodes.Length;i++)
            {
                var node=ui.Block(graph,Nodes[i],xy[i].x-104,xy[i].y-24,208,48,(string)edges[current]?["from"]==Nodes[i]||(string)edges[current]?["to"]==Nodes[i]?DesktopWidgets.Mint:DesktopWidgets.Pale);
                ui.Label(node,i==5?"Остаток на счёте":Nodes[i],4,1,200,46,16,DesktopWidgets.Ink,false,TextAnchor.MiddleCenter);
            }
        }
        void Pick(string title,string[] choices,Action<string> choose)
        {
            WorkArea();body.Paragraph(title,24,true);foreach(string v in choices)Act(v,()=>choose(v));Act("Назад",Show);
        }
    }
}
