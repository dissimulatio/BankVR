using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace BankVR
{
    public sealed partial class BankDesktopUI
    {
        sealed class PageView
        {
            public string id, title, reader, original;
            public int page, count;
            public Action<int> turn;
        }
        readonly PageView[] pagesOpen=new PageView[2];
        RectTransform readerDesk;
        int choosing=-1, expanded=-1;

        void CloseReaders()
        {
            Drop(ref readerDesk);
            pagesOpen[0]=pagesOpen[1]=null;
            choosing=expanded=-1;
            if(shell)shell.gameObject.SetActive(true);
        }
        void DismissReaders()
        {
            session.State["view"].RemoveSlot(0);
            session.State["view"].RemoveSlot(1);
            CloseReaders();Flush();
        }
        void Reader(string id,int slot=-1,int page=-1)
        {
            if(!session.CanRead(id))return;
            session.Open(id);
            if(slot<0)slot=pagesOpen[0]?.id==id?0:pagesOpen[1]?.id==id?1:pagesOpen[0]==null?0:1;
            var assets=data.Docs[id]["assets"];
            var pages=assets["pages"] as JArray;
            int count=pages?.Count??1;
            page=Mathf.Clamp(page<0?(int?)session.State["view"]["page/"+id]??0:page,0,count-1);
            var asset=pages==null?assets:pages[page];
            session.State["view"]["reader"+slot]=id;
            session.State["view"]["page/"+id]=page;
            DrawReader(slot,id,(string)data.Docs[id]["title"],(string)asset["reader"],(string)asset["master"],
                next=>Reader(id,slot,next),page,count);
            Flush();
        }
        void ReviewImage()
        {
            if(session.Done && session.Scope=="main")
                DrawReader(0,"review","Движение денежных средств","Review/MoneyFlow.png","Review/MoneyFlow.png",null,0,1);
        }
        void LawImage(int page)
        {
            var pages=(JArray)data.Files["lawCatalog"][lawFile]["pages"];
            string path=(string)pages[page];
            DrawReader(0,"7081-"+page,"7081-У · оригинал",path,path,LawImage,page,pages.Count);
        }
        void DrawReader(int slot,string id,string title,string reader,string master,Action<int> changePage,int page,int pages)
        {
            pagesOpen[slot]=new PageView{id=id,title=title,reader=reader,original=master,turn=changePage,page=page,count=pages};
            if(choosing==slot){choosing=-1;expanded=-1;}
            RenderReaders();
        }
        void RenderReaders()
        {
            Drop(ref readerDesk);
            shell.gameObject.SetActive(false);
            readerDesk=ui.Block(transform,"Просмотр документов",0,0,1200,675,DesktopWidgets.Navy,true);
            bool both=(pagesOpen[0]!=null||choosing==0)&&(pagesOpen[1]!=null||choosing==1);
            bool split=both && expanded<0;
            ui.Label(readerDesk,split?"Сравнение документов":"Просмотр документа",18,0,750,50,22,DesktopWidgets.White,true);
            ui.Button(readerDesk,"Закрыть просмотр",952,4,236,42,DesktopWidgets.Teal,DesktopWidgets.White,DismissReaders,18);
            for(int i=0;i<2;i++)
            {
                if(expanded>=0 && expanded!=i)continue;
                if(pagesOpen[i]==null && choosing!=i)continue;
                float w=split?588:1184;
                var pane=ui.Block(readerDesk,"Область "+(i+1),8+(split?i*596:0),52,w,615,DesktopWidgets.White,true);
                if(choosing==i)ReaderChoices(pane,i);
                else ReaderPane(pane,i,both,split);
            }
        }
        void ReaderChoices(RectTransform pane,int slot)
        {
            float w=pane.sizeDelta.x;
            ui.Label(pane,"Выбор документа",12,0,w-150,48,20,DesktopWidgets.Ink,true);
            ui.Button(pane,"Отмена",w-128,3,121,42,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{
                choosing=-1;RenderReaders();
            },17);
            var list=new DocumentScroll(ui,pane,4,52,w-8,557);
            foreach(string id in session.Documents())
            {
                string title=DocTitle(id);
                float h=list.ButtonHeight(title,list.width-36,18), y=list.Reserve(h+4);
                ui.Button(list.content,title,4,y,list.width-8,h,DesktopWidgets.White,DesktopWidgets.Teal,()=>Reader(id,slot),18,true);
            }
        }
        void ReaderPane(RectTransform pane,int slot,bool both,bool split)
        {
            var doc=pagesOpen[slot];float w=pane.sizeDelta.x;
            ui.Label(pane,doc.title+" ("+doc.id+")",12,0,w-66,50,18,DesktopWidgets.Ink,true);
            ui.Button(pane,"×",w-50,3,44,42,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{
                pagesOpen[slot]=null;session.State["view"].RemoveSlot(slot);
                expanded=-1;choosing=-1;
                if(pagesOpen[1-slot]==null)DismissReaders();else {RenderReaders();Flush();}
            },22);
            var viewport=ui.Block(pane,"Лист",4,52,w-8,414,DesktopWidgets.Border,true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var sr=viewport.gameObject.AddComponent<ScrollRect>();
            sr.viewport=viewport;sr.horizontal=true;sr.vertical=true;sr.inertia=false;
            sr.movementType=ScrollRect.MovementType.Clamped;sr.scrollSensitivity=40;
            var surface=ui.Rect(viewport,"Полотно страницы",0,0,w-8,440);
            sr.content=surface;
            var pageRect=ui.Rect(surface,"Страница",0,0,w-8,440);
            var img=pageRect.gameObject.AddComponent<RawImage>();img.color=Color.clear;img.raycastTarget=false;
            string legacy="reader/"+doc.id+"/"+doc.page+"/";
            string key=legacy+"pane"+slot+"/";var view=session.State["view"];
            if(view[key+"widthZoom"]==null){
                foreach(string item in new[]{"widthZoom","fitPage","x","y"})
                    if(view[legacy+item]!=null)view[key+item]=view[legacy+item].DeepClone();
            }
            // Ratios are relative to fit-to-width. Older saves used fit-to-page.
            float zoom=(float?)view[key+"widthZoom"]??1,px=(float?)view[key+"x"]??0,py=(float?)view[key+"y"]??1;
            bool fitPage=(bool?)view[key+"fitPage"]??false,loaded=false;
            float reference=1;
            ui.Label(pane,"Масштаб и подгонка",8,467,w*.57f,26,16,DesktopWidgets.Muted);
            ui.Label(pane,"Перемещение",w-(w-100)/3,467,(w-100)/3,26,16,DesktopWidgets.Muted);
            var panButtons=new Button[4];
            var scaleLabel=ui.Label(pane,"",6,493,100,38,16,DesktopWidgets.Muted,false,TextAnchor.MiddleCenter);
            Action load=()=>StartCoroutine(files.Picture(fitPage?doc.reader:doc.original,img,t=>{
                loaded=false;
                float vw=viewport.rect.width,vh=viewport.rect.height;
                float widthFit=vw/t.width, pageFit=Mathf.Min(widthFit,vh/t.height);
                reference=fitPage?pageFit/widthFit:zoom;
                var sz=new Vector2(t.width,t.height)*widthFit*reference;
                surface.sizeDelta=new Vector2(Mathf.Max(vw,sz.x),Mathf.Max(vh,sz.y));
                pageRect.sizeDelta=sz;pageRect.anchoredPosition=new Vector2((surface.sizeDelta.x-sz.x)/2,-(surface.sizeDelta.y-sz.y)/2);
                Canvas.ForceUpdateCanvases();sr.normalizedPosition=new Vector2(px,py);
                for(int i=0;i<4;i++)panButtons[i].interactable=i<2?sz.x>vw+1:sz.y>vh+1;
                scaleLabel.text=Mathf.RoundToInt(reference*100)+"\u00a0%";loaded=true;
            }));
            sr.onValueChanged.AddListener(v=>{if(loaded){px=v.x;py=v.y;if(sr.horizontal && surface.rect.width>viewport.rect.width+1)view[key+"x"]=px;
                if(sr.vertical && surface.rect.height>viewport.rect.height+1)view[key+"y"]=py;}});
            Action<float,bool> scale=(z,fit)=>{zoom=Mathf.Clamp(z,.25f,5);fitPage=fit;
                view[key+"widthZoom"]=zoom;view[key+"fitPage"]=fit;load();};
            string[] labels={"−","+","По ширине","Весь лист","◀","▶","▲","▼"};
            Action[] buttons={ ()=>scale(reference-.25f,false),()=>scale(reference+.25f,false),()=>scale(1,false),()=>scale(1,true),
                ()=>sr.horizontalNormalizedPosition=Mathf.Clamp01(px-.2f),()=>sr.horizontalNormalizedPosition=Mathf.Clamp01(px+.2f),
                ()=>sr.verticalNormalizedPosition=Mathf.Clamp01(py+.2f),()=>sr.verticalNormalizedPosition=Mathf.Clamp01(py-.2f)};
            float free=w-100, unit=free/12;
            float left=100;
            for(int i=0;i<labels.Length;i++){
                float bw=unit*((i==2||i==3)?3f:1);
                var b=ui.Button(pane,labels[i],left,495,bw-2,39,i==2?DesktopWidgets.Teal:DesktopWidgets.Pale,i==2?DesktopWidgets.White:DesktopWidgets.Teal,buttons[i],16);
                if(i>=4)panButtons[i-4]=b;
                if(i!=2&&i!=3){var l=b.GetComponentInChildren<Text>();l.rectTransform.anchoredPosition=Vector2.zero;l.rectTransform.sizeDelta=new Vector2(bw-2,39);}
                left+=bw;
            }
            float third=(w-16)/3;
            ui.Button(pane,both?"Заменить":"Открыть рядом",4,541,third,42,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{
                choosing=both?slot:1-slot;expanded=-1;RenderReaders();
            },17);
            if(both)ui.Button(pane,split?"Развернуть":"К сравнению",8+third,541,third,42,DesktopWidgets.Teal,DesktopWidgets.White,()=>{
                expanded=split?slot:-1;RenderReaders();
            },17);
            var annex=data.Docs[doc.id]?["annex"];
            if(annex!=null && (string.IsNullOrEmpty((string)annex["requires"])||session.CanRead((string)annex["requires"])))
                ui.Button(pane,"Карточка дела",12+third*2,541,third,42,DesktopWidgets.Pale,DesktopWidgets.Teal,()=>{
                    DismissReaders();WorkArea();body.Paragraph(doc.title+" · Карточка дела",23,true);
                    body.Paragraph((string)annex["text"],20);
                    Act("Нормативное основание",()=>OpenLaw((string)annex["law"]));
                    Act("Открыть документ",()=>Reader(doc.id,slot));Act("Вернуться к делу",Show);
                },16);
            ui.Label(pane,"Лист "+(doc.page+1)+" из "+doc.count,10,584,190,30,16,DesktopWidgets.Muted);
            if(doc.count>1){
                ui.Button(pane,"Назад",w-234,584,111,30,DesktopWidgets.Pale,DesktopWidgets.Teal,doc.page>0?(Action)(()=>doc.turn(doc.page-1)):null,16);
                ui.Button(pane,"Далее",w-119,584,111,30,DesktopWidgets.Pale,DesktopWidgets.Teal,doc.page+1<doc.count?(Action)(()=>doc.turn(doc.page+1)):null,16);
            }
            load();
        }
    }
    static class ReaderPreferences
    {
        public static void RemoveSlot(this JToken view,int slot)=>((JObject)view).Remove("reader"+slot);
    }
}
