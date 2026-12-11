using System;
using UnityEngine;
using UnityEngine.UI;

namespace BankVR
{
    public class DesktopWidgets
    {
        public static readonly Color Ink = Hex("172F39"), Muted = Hex("344C55"), Navy = Hex("102D39"),
            Teal = Hex("095A51"), Mint = Hex("9DE6D0"), Pale = Hex("E3F3EE"), Paper = Hex("F0F4F3"),
            Border = Hex("CCD9D7"), White = Color.white, Amber = Hex("F2D39E");
        public readonly Font font;
        public DesktopWidgets(Font font) { this.font = font; }
        public static Color Hex(string s) { Color c; ColorUtility.TryParseHtmlString("#" + s, out c); return c; }

        public RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0,1);
            rect.anchoredPosition = new Vector2(x,-y);
            rect.sizeDelta = new Vector2(w,h);
            return rect;
        }

        public RectTransform Block(Transform parent, string name, float x,float y,float w,float h,Color color, bool hit = false)
        {
            var r = Rect(parent,name,x,y,w,h);
            var image = r.gameObject.AddComponent<Image>(); image.color = color; image.raycastTarget = hit;
            return r;
        }

        public Text Label(Transform parent, string value, float x,float y,float w,float h, int size, Color color,
            bool bold = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var r = Rect(parent,"Текст",x,y,w,h);
            var t = r.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.text = value; t.color = color; t.supportRichText = false;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = align; t.raycastTarget = false; t.lineSpacing = 1.02f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        public static Button AttachButton(RectTransform row)
        {
            var button = row.gameObject.AddComponent<Button>();
            button.targetGraphic = row.GetComponent<Image>();
            var colors = button.colors;
            colors.highlightedColor = new Color(.80f, .94f, .90f);
            colors.pressedColor = new Color(.55f, .79f, .71f);
            colors.fadeDuration = .06f;
            button.colors = colors;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            return button;
        }

        public Button Button(Transform parent,string title,float x,float y,float w,float h, Color bg,Color fg,Action click,int size=20, bool left=false)
        {
            var r = Block(parent,title,x,y,w,h,bg,true);
            var b = AttachButton(r);
            b.onClick.AddListener(() => { AudioManager.Play("Click"); click?.Invoke(); });
            Label(r,title,12,0,w-24,h,size,fg,false,left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            b.interactable = click != null;
            return b;
        }
    }

    public sealed class DocumentScroll
    {
        public readonly RectTransform content;
        public readonly ScrollRect scroll;
        readonly DesktopWidgets ui;
        public readonly float width;
        float y;
        readonly RectTransform track;
        public DocumentScroll(DesktopWidgets ui,Transform parent,float x,float top,float w,float h)
        {
            this.ui = ui; width = w - 14;
            var viewport = ui.Block(parent,"Область прокрутки",x,top,w,h,DesktopWidgets.Paper,true);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            content = ui.Rect(viewport,"Содержание",0,0,w,0);
            scroll.viewport = viewport; scroll.content = content; scroll.horizontal=false;
            scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity=35;
            scroll.inertia=false;
            track=ui.Block(parent,"Положение в списке",x+w-13,top,13,h,DesktopWidgets.Border,true);
            var handle=ui.Block(track,"Ползунок",0,0,13,h,DesktopWidgets.Teal,true);
            handle.anchorMin=Vector2.zero;handle.anchorMax=Vector2.one;handle.sizeDelta=Vector2.zero;
            var bar=track.gameObject.AddComponent<Scrollbar>();bar.handleRect=handle;bar.targetGraphic=handle.GetComponent<Image>();
            bar.direction=Scrollbar.Direction.BottomToTop;scroll.verticalScrollbar=bar;
            track.gameObject.SetActive(false);
        }
        public float Reserve(float height)
        {
            float start=y; y+=height; content.sizeDelta=new Vector2(width+14,y); bool overflow=y>scroll.viewport.rect.height+1;
            if(track.gameObject.activeSelf!=overflow)track.gameObject.SetActive(overflow);
            return start;
        }
        public void Paragraph(string text,int size=22,bool bold=false)
        {
            var label=ui.Label(content,text,10,y,width-20,50,size,bold?DesktopWidgets.Ink:DesktopWidgets.Muted,bold,TextAnchor.UpperLeft);
            float h=Mathf.Ceil(label.preferredHeight)+8; label.rectTransform.sizeDelta=new Vector2(width-20,h);
            Reserve(h+8);
        }
        public void Entry(string key, string value,bool numeric=false)
        {
            float left = numeric ? width*.68f : Mathf.Min(280,width*.35f);
            var row = ui.Block(content, "Реквизит", 6, y, width-12, 48, DesktopWidgets.White);
            var k = ui.Label(row, key, 12, 8, left-20, 32, 18, DesktopWidgets.Muted, false, TextAnchor.UpperLeft);
            var v = ui.Label(row, value, left, 8, row.sizeDelta.x-left-14, 32, 20, DesktopWidgets.Ink, false, numeric?TextAnchor.UpperRight:TextAnchor.UpperLeft);
            float h = Mathf.Ceil(Mathf.Max(k.preferredHeight, v.preferredHeight)) + 18;
            k.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h-12);
            v.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h-12);
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,h);
            Reserve(h+2);
        }

        public float ButtonHeight(string title,float labelWidth,int size)
        {
            var settings = new TextGenerationSettings {
                font=ui.font, fontSize=size, scaleFactor=1, lineSpacing=1.02f,
                generationExtents=new Vector2(labelWidth,0), horizontalOverflow=HorizontalWrapMode.Wrap,
                verticalOverflow=VerticalWrapMode.Overflow, color=Color.white
            };
            return Mathf.Max(44,Mathf.Ceil(measure.GetPreferredHeight(title,settings))+16);
        }
        readonly TextGenerator measure=new TextGenerator();
        public void Page(int dir)
        {
            float distance=content.rect.height-scroll.viewport.rect.height;
            if(distance>0) scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+
                dir*.78f*scroll.viewport.rect.height/distance);
        }
    }
}
