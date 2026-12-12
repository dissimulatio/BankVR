using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankVR
{
    public sealed partial class BankDesktopUI : MonoBehaviour
    {
        static readonly string[] Tabs={"Входящие","Анкета клиента","Операции","Документы","Переписка","Законодательство","Сообщения","Журнал решений"};
        DesktopWidgets ui;
        BankComputerController terminal;
        CourseFiles files;
        ScenarioData data;
        ScenarioManager session;
        ResultManager store;
        RectTransform shell, area, rail, actions;
        readonly Dictionary<string,Button> sections=new Dictionary<string,Button>();
        Button monitorButton;
        float noticeUntil;
        const float WorkX=228, WorkWidth=960, WorkTop=68, WorkBottom=619;
        DocumentScroll body;
        Text banner;
        string screen="menu",tab="Задание",message="",search="",currentKey;
        int fieldIndex;
        bool focused=true, paused;
        float unsavedSeconds;
        public void Initialize(BankComputerController controller,string folder,Font font)
        {
            terminal=controller;ui=new DesktopWidgets(font);
            files=gameObject.AddComponent<CourseFiles>();files.Folder=folder;
            string saves=Path.Combine(Application.persistentDataPath,"BankVR-FM");
#if UNITY_EDITOR
            saves=Environment.GetEnvironmentVariable("BANKVR_TEST_SAVE_DIR")??saves;
#endif
            store=new ResultManager(saves);
            AudioListener.volume=PlayerPrefs.GetFloat("BankVR.volume",0.7f);
            Frame();body.Paragraph("Загрузка учебного дела…");
            StartCoroutine(files.Load(d=>{data=d;Menu();},e=>{body.Paragraph("Ошибка загрузки комплекта. "+e);}));
        }
        void Drop(ref RectTransform part)
        {
            if(part!=null){part.gameObject.SetActive(false);Destroy(part.gameObject);part=null;}
        }
        void Frame()
        {
            Drop(ref shell);area=null;rail=null;actions=null;sections.Clear();monitorButton=null;currentKey=null;
            shell=ui.Block(transform,"Терминал",0,0,1200,675,DesktopWidgets.Paper,true);
            ui.Block(shell,"Шапка",0,0,1200,59,DesktopWidgets.Navy);
            ui.Label(shell,session==null?"BankVR":"Банк «Северная линия»   /   Финансовый мониторинг",20,0,636,59,22,DesktopWidgets.White);
            banner=ui.Label(shell,"",636,0,544,59,19,DesktopWidgets.Mint,false,TextAnchor.MiddleRight);
            NewBody(48,85,1104,554);
        }
        void NewBody(float x,float y,float width,float height)
        {
            Drop(ref area);area=ui.Rect(shell,"Рабочая область",x,y,width,height);
            body=new DocumentScroll(ui,area,0,0,width,height);
        }
        void WorkArea(bool withActions=false)
        {
            Drop(ref actions);
            float bottom=WorkBottom;
            if(withActions) {
                bottom-=62;
                actions=ui.Block(shell,"Панель действий",WorkX,bottom,WorkWidth,60,DesktopWidgets.Paper);
                ui.Block(actions,"Разделитель",0,0,WorkWidth,2,DesktopWidgets.Border);
            }
            NewBody(WorkX,WorkTop,WorkWidth,bottom-WorkTop-5);
        }
        void PinnedHeader(string title,string back=null,Action go=null)
        {
            Drop(ref actions);
            float x=session==null?48:WorkX, width=session==null?1104:WorkWidth;
            float top=session==null?75:WorkTop, bottom=session==null?655:WorkBottom;
            NewBody(x,top+54,width,bottom-top-59);
            ui.Label(area,title,6,-54,width-(go==null?12:340),50,24,DesktopWidgets.Ink,true);
            if(go!=null)ui.Button(area,back,width-330,-53,322,46,DesktopWidgets.Pale,DesktopWidgets.Teal,go,18);
        }
        void ActionRow(string back, Action previous,string forward,Action next)
        {
            float half=(WorkWidth-20)*.5f;
            ui.Button(actions,back,4,8,half,46,DesktopWidgets.White,DesktopWidgets.Teal,previous,18);
            ui.Button(actions,forward,12+half,8,half,46,DesktopWidgets.Teal,DesktopWidgets.White,next,18);
        }
        void Act(string label,Action action)
        {
            float h=body.ButtonHeight(label,body.width-36,19), y=body.Reserve(h+5);
            ui.Button(body.content,label,6,y,body.width-12,h,DesktopWidgets.White,DesktopWidgets.Teal,action,19,true);
        }
        void Pair(string a,Action go,string b,Action next)
        {
            float w=(body.width-18)/2;
            float h=Mathf.Max(body.ButtonHeight(a,w-24,18),body.ButtonHeight(b,w-24,18)), y=body.Reserve(h+5);
            ui.Button(body.content,a,6,y,w,h,DesktopWidgets.Pale,DesktopWidgets.Teal,go,18);
            ui.Button(body.content,b,12+w,y,w,h,DesktopWidgets.Pale,DesktopWidgets.Teal,next,18);
        }
        void Menu()
        {
            Flush();CloseReaders();session=null;screen="menu";Frame();banner.text="";NewBody(48,100,1104,535);
            body.Paragraph("Тренажёр финансового мониторинга",28,true);
            float y=body.Reserve(70)+18;
            ui.Label(body.content,"Новый сеанс",10,y,620,42,21,DesktopWidgets.Ink,true);
            ui.Label(body.content,"Мои сеансы",703,y,360,42,21,DesktopWidgets.Ink,true);
            float top=body.Reserve(280);
            MenuMode("Начать обучение","Разбор решений и подсказки по делу.","training",top);
            MenuMode("Проверка знаний","Самостоятельное прохождение с итоговой оценкой.","exam",top+88);
            MenuMode("Демонстрационный режим","Пять шагов для знакомства с рабочим местом.","demo",top+176);
            var old=store.Read(data);
            bool canContinue=old.Any(x=>!x.Done);
            ui.Button(body.content,canContinue?"Продолжить прохождение":"Нет незавершённых сеансов",700,top,365,56,DesktopWidgets.White,DesktopWidgets.Teal,
                canContinue?(Action)(()=>History(false)):null,19,true);
            ui.Button(body.content,old.Any(x=>x.Done)?"Завершённые сеансы · "+old.Count(x=>x.Done):"Завершённых сеансов нет",700,top+63,365,56,DesktopWidgets.White,DesktopWidgets.Teal,old.Any(x=>x.Done)?(Action)(()=>History(true)):null,19,true);
            ui.Block(body.content,"Разделитель",700,top+147,365,2,DesktopWidgets.Border);
            ui.Button(body.content,"Настройки",700,top+162,365,46,DesktopWidgets.Pale,DesktopWidgets.Teal,Settings,18,true);
            ui.Button(body.content,"Выход",700,top+214,365,46,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{Flush();Application.Quit();},18,true);
            Act("Знакомство с рабочим местом",Guide);
        }
        void MenuMode(string title,string description,string mode,float y)
        {
            var b=ui.Button(body.content,title,8,y,652,79,mode=="training"?DesktopWidgets.Teal:DesktopWidgets.White,
                mode=="training"?DesktopWidgets.White:DesktopWidgets.Ink,()=>StartCase(mode),21,true);
            var label=b.GetComponentInChildren<Text>();label.rectTransform.sizeDelta=new Vector2(620,43);
            ui.Label(b.transform,description,12,39,620,33,17,mode=="training"?DesktopWidgets.White:DesktopWidgets.Muted);
        }
        void History(bool results)
        {
            Frame();body.Paragraph(results?"Завершённые сеансы":"Продолжить прохождение",27,true);
            foreach(var m in store.Read(data).Where(x=>x.Done==results))
                Act(ModeName(m.Mode)+" · "+RouteTitle(m.Scope)+" · "+(m.Done?"Завершён":(string)m.Form["title"])+" · "+CaseTime((string)m.State["savedUtc"])+" UTC",()=>Resume(m));
            Act("Главное меню",Menu);
        }
        static string ModeName(string m)=>m=="training"?"Обучение":m=="exam"?"Проверка знаний":"Демонстрация";
        void StartCase(string mode,string scope="main")
        {
            var next=ScenarioManager.Start(data,mode,scope,session);store.Save(next);Resume(next);
        }
        void Resume(ScenarioManager m)
        {
            if(!ReferenceEquals(session,m)){
                ResetFieldEditor();correction=null;
                listPage=lawPage=0;lawId=lawFile=null;lawText=lawQuery="";
            }
            CloseReaders();session=m;fieldIndex=(int?)m.State["view"]["field"]??0;
            returnFromLaw=null;reviewBack=null;receiptExpanded=false;
            tab=m.Done?"Отчёт":(string)m.State["view"]["tab"]??"Задание";message="";search="";reviewId=null;pendingSkip=false;
            screen="case";Frame();Navigation();Show();
            string[] savedReaders={ (string)m.State["view"]["reader0"], (string)m.State["view"]["reader1"] };
            for(int i=0;i<2;i++)
            {
                string id=savedReaders[i];
                if(id!=null && m.CanRead(id))Reader(id,i);
            }
        }
        void Navigation()
        {
            Drop(ref rail);rail=ui.Block(shell,"Навигация",0,59,216,616,DesktopWidgets.Navy);
            var names=new List<string>{session.Done?"Отчёт":"Задание"};names.AddRange(Tabs);
            for(int i=0;i<names.Count;i++)
            {
                string name=names[i];var nav=ui.Button(rail,name,7,4+42*i,202,40,DesktopWidgets.Navy,DesktopWidgets.White,()=>Switch(name),18,true);
                if(name=="Законодательство")nav.GetComponentInChildren<Text>().text="Нормативная база";
                if(name=="Анкета клиента")nav.GetComponentInChildren<Text>().text="Карточка клиента";
                sections[name]=nav;
            }
            ui.Button(rail,"Помощь по работе",7,388,202,42,DesktopWidgets.Navy,DesktopWidgets.White,Guide,17,true);
            ui.Block(rail,"Разделитель",12,441,190,1,DesktopWidgets.Muted);
            monitorButton=ui.Button(rail,"Экран",9,453,198,46,DesktopWidgets.Teal,DesktopWidgets.White,()=>{terminal.ToggleSize();MonitorCaption();},17);
            MonitorCaption();
            ui.Button(rail,"Настройки",9,508,198,43,DesktopWidgets.Navy,DesktopWidgets.White,Settings,17);
            ui.Button(rail,"Главное меню",9,557,198,45,DesktopWidgets.Navy,DesktopWidgets.White,Menu,17);
            ui.Button(shell,"▲",224,618,55,49,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>body.Page(1));
            ui.Button(shell,"▼",284,618,55,49,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>body.Page(-1));
            footer=ui.Label(shell,"",350,619,830,44,17,DesktopWidgets.Muted);
        }
        void MonitorCaption()
        {
            if(monitorButton)monitorButton.GetComponentInChildren<Text>().text=terminal.Enlarged?"Обычный экран":"Увеличить экран";
        }
        Text footer;
        string StatusLine()=>ModeName(session.Mode)+
            (session.Done?"   ·   Завершён":session.Scope=="main"?"   ·   Этап "+int.Parse(((string)data.Parts[session.Part]["stage"]).Substring(1))+" из "+((JObject)data.Scoring["primaryWeights"]).Count:"");
        void PaintStatus()
        {
            footer.text=StatusLine();
            if(message.Length>0){footer.text+="    |    "+message;noticeUntil=Time.unscaledTime+3;message="";}
            else noticeUntil=0;
        }
        void Remember()
        {
            if(currentKey!=null && session!=null && body!=null && body.scroll)session.State["view"][currentKey]=body.scroll.verticalNormalizedPosition;
        }
        void Switch(string name){Remember();tab=name;reviewId=null;returnFromLaw=null;reviewBack=null;search="";lawId=null;lawFile=null;listPage=0;message="";pendingSkip=false;Show();Flush();}
        void Show()
        {
            if(session==null)return;
            session.State["view"]["tab"]=tab;session.State["view"]["field"]=fieldIndex;
            string time=(string)session.State["time"];banner.text=CaseNumber+"    /    "+CaseTime(time);
            foreach(var pair in sections)pair.Value.GetComponent<Image>().color=pair.Key==tab?DesktopWidgets.Teal:DesktopWidgets.Navy;
            WorkArea(tab=="Задание"&&!session.Done);currentKey="scroll/"+session.Part+"/"+tab+"/"+fieldIndex;
            PaintStatus();
            if(tab=="Задание"&&!session.Done)TaskPage();
            else if(tab=="Отчёт" && session.Done)Report();
            else if(tab=="Законодательство")LawPage();
            else if(tab=="Журнал решений")Journal();
            else if(tab=="Входящие")Inbox();
            else if(tab=="Операции")Operations();
            else DocumentList();
            Canvas.ForceUpdateCanvases();body.scroll.verticalNormalizedPosition=(float?)session.State["view"][currentKey]??1f;
        }
        void OnDestroy()
        {
            if(session!=null && store!=null)Flush();
        }
        void Settings()
        {
            bool inCase=session!=null;Remember();Flush();CloseReaders();screen="settings";Frame();
            body.Paragraph("Настройки рабочего места",28,true);
            Pair("Тише",()=>Volume(-.1f),"Громче",()=>Volume(.1f));
            Pair("Уменьшить экран",()=>terminal.Adjust("size",-.1f),"Увеличить экран",()=>terminal.Adjust("size",.1f));
            Pair("Ниже",()=>terminal.Adjust("height",-.04f),"Выше",()=>terminal.Adjust("height",.04f));
            Pair("Ближе",()=>terminal.Adjust("distance",-.06f),"Дальше",()=>terminal.Adjust("distance",.06f));
            bool left=PlayerPrefs.GetInt("BankVR.left",0)==1;
            Pair(left?"● Левая рука":"○ Левая рука",()=>{terminal.Hand(true);Settings();},
                 left?"○ Правая рука":"● Правая рука",()=>{terminal.Hand(false);Settings();});
            body.Paragraph("Ведущая рука — "+(left?"левая":"правая"),18);
            Act("Центрировать рабочее место",terminal.Recenter);
            Act("Вернуться",()=>{if(inCase)Resume(session);else Menu();});
        }
        static string CaseTime(string iso)
        {
            return DateTimeOffset.TryParse(iso,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var date)
                ?date.ToString("dd.MM.yyyy  HH:mm"):iso??"";
        }
        string CaseNumber=>((string)data.Manifest["caseId"]).Replace("IR-","ИР-");
        static string DisplayText(string text)
        {
            if(string.IsNullOrEmpty(text))return text;
            return System.Text.RegularExpressions.Regex.Replace(text,@"(?<![\d.,])(\d+(?:[ \u00a0\u202f]\d{3})*(?:[.,]\d+)?)[ \u00a0\u202f]*(руб\.|₽|%)(?!\w)",m=>
                ScoreManager.Number(m.Groups[1].Value,out var number)?ExactNumber(number)+"\u00a0"+m.Groups[2].Value:m.Value);
        }
        static string ExactNumber(decimal value)=>value.ToString("#,0.############################",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
        static string Number(decimal value)=>value.ToString("#,0.##",System.Globalization.CultureInfo.GetCultureInfo("ru-RU")).Replace(' ','\u00a0');
        void Volume(float d){AudioListener.volume=Mathf.Clamp01(AudioListener.volume+d);PlayerPrefs.SetFloat("BankVR.volume",AudioListener.volume);banner.text="Громкость "+Mathf.RoundToInt(AudioListener.volume*100)+" %";}
        void Update()
        {
            if(noticeUntil>0 && Time.unscaledTime>=noticeUntil && footer && session!=null){footer.text=StatusLine();noticeUntil=0;}
            if(session!=null && !session.Done && focused && !paused && screen=="case")
            {
                unsavedSeconds+=Mathf.Min(Time.unscaledDeltaTime,1f);if(unsavedSeconds>=10)Flush();
            }
        }
        void Flush()
        {
            if(session!=null){
                session.State["activeSeconds"]=(double)session.State["activeSeconds"]+unsavedSeconds;
                unsavedSeconds=0;
                Remember();store.Save(session);
            }
        }
        void OnApplicationFocus(bool value){focused=value;if(!value)Flush();}
        void OnApplicationPause(bool value){paused=value;if(value)Flush();}
        void OnApplicationQuit()=>Flush();
    }
}
