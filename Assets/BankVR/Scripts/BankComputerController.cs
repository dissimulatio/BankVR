using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace BankVR
{
    public class BankComputerController : MonoBehaviour
    {
        public string courseFolder = "BankVR";
        public Font interfaceFont;
        public Material rayMaterial;
        public Transform monitor;
        public bool Enlarged { get; private set; }
        Vector3 DockPosition => monitor ? monitor.TransformPoint(new Vector3(0,.284f,.002f)) : new Vector3(0,1.046f,.042f);
        Quaternion DockRotation => monitor ? monitor.rotation : Quaternion.identity;
        const float MonitorWidth = .694f;
        Camera eyes;
        RectTransform display;
        Vector3 readingCenter;
        Quaternion readingRotation;
        float animationTime,startWidth,readingWidth;
        Vector3 startCenter;
        Quaternion startRotation;
        bool animating;
        float fittedAspect;

        protected virtual bool UseTrackedInput => Application.platform == RuntimePlatform.Android || UnityEngine.XR.XRSettings.isDeviceActive;

        protected void Start()
        {
            gameObject.AddComponent<AudioManager>();
            var events=EventSystem.current;
            if(events==null){
                events=new GameObject("Р’РІРѕРґ С‚РµСЂРјРёРЅР°Р»Р°",typeof(EventSystem)).GetComponent<EventSystem>();
                events.transform.SetParent(transform,false);
            }
            var input=events.GetComponent<XRUIInputModule>()??events.gameObject.AddComponent<XRUIInputModule>();
            foreach(var module in events.GetComponents<BaseInputModule>())
                if(module!=input)module.enabled=false;
            display=(RectTransform)new GameObject("Монитор • рабочий стол",typeof(RectTransform),typeof(Canvas)).transform;
            eyes = gameObject.AddComponent<VRPlayerController>().CreateRig(rayMaterial, UseTrackedInput, display);
            input.enableMouseInput=!UseTrackedInput; input.enableXRInput=true; input.enableBuiltinActionsAsFallback=true;
            display=(RectTransform)new GameObject("РњРѕРЅРёС‚РѕСЂ вЂў СЂР°Р±РѕС‡РёР№ СЃС‚РѕР»",typeof(RectTransform),typeof(Canvas)).transform;
            display.SetParent(transform,false);
            display.sizeDelta=new Vector2(1200,675); display.SetPositionAndRotation(DockPosition,DockRotation);
            display.localScale=Vector3.one*(MonitorWidth/1200f);
            var canvas=display.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=eyes;
            // The physical panel keeps its uniform scale. Rasterize dynamic glyphs at a higher density.
            var scaler=display.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit=2;
            display.gameObject.AddComponent<GraphicRaycaster>();
            var trackedRaycaster = display.gameObject.AddComponent<TrackedDeviceGraphicRaycaster>();
            trackedRaycaster.checkFor3DOcclusion = true;
            trackedRaycaster.blockingMask = Physics.DefaultRaycastLayers;
            trackedRaycaster.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            
            var font=interfaceFont!=null?interfaceFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            display.gameObject.AddComponent<BankDesktopUI>().Initialize(this,courseFolder,font);
            AudioManager.Play("Notice");
        }

        public void Adjust(string setting,float delta)
        {
            float min=setting=="distance"?.48f:setting=="size"?.7f:-.25f;
            float max=setting=="distance"?1.4f:setting=="size"?1.45f:.32f;
            float initial=setting=="distance"?.8f:setting=="size"?1f:0f;
            PlayerPrefs.SetFloat("BankVR."+setting,Mathf.Clamp(PlayerPrefs.GetFloat("BankVR."+setting,initial)+delta,min,max));
            Recenter();
        }
        public void Hand(bool left)
        {
            PlayerPrefs.SetInt("BankVR.left",left?1:0);
            foreach(var beam in GetComponentsInChildren<PointerBeam>())beam.SetPreferred();
        }
        public void Recenter()
        {
            GetComponent<VRPlayerController>().Recenter();
            Enlarged=false;ToggleSize();
        }
        public void ToggleSize()
        {
            Enlarged=!Enlarged;
            animationTime=0;animating=true;startCenter=display.position;startRotation=display.rotation;
            startWidth=display.localScale.x*1200f;
            if(!Enlarged) return;
            FitReadingMonitor();
        }
        void FitReadingMonitor()
        {
            fittedAspect=eyes.aspect;
            var forward=eyes.transform.forward;
            readingRotation=Quaternion.LookRotation(forward,Vector3.up);
            float distance=PlayerPrefs.GetFloat("BankVR.distance",.8f);
            float dockDepth=Vector3.Dot(DockPosition-eyes.transform.position,forward);
            if(dockDepth>.45f)distance=Mathf.Min(distance,dockDepth-.06f);
            readingWidth=1.04f*PlayerPrefs.GetFloat("BankVR.size",1);
            float offset=PlayerPrefs.GetFloat("BankVR.height",0);
            if(!eyes.stereoEnabled){
                float halfHeight=distance*Mathf.Tan(eyes.fieldOfView*.5f*Mathf.Deg2Rad);
                readingWidth=Mathf.Min(readingWidth,1.75f*halfHeight*Mathf.Min(eyes.aspect,16f/9f));
                float margin=Mathf.Max(0,halfHeight*.95f-readingWidth*9f/32f);
                offset=Mathf.Clamp(offset,-margin,margin);
            }
            readingCenter=eyes.transform.position+forward*distance+readingRotation*Vector3.up*offset;
        }
        void LateUpdate()
        {
            if(Enlarged && !eyes.stereoEnabled && !eyes.targetTexture && !Mathf.Approximately(fittedAspect,eyes.aspect)){
                startWidth=display.localScale.x*1200f;startCenter=display.position;startRotation=display.rotation;
                FitReadingMonitor();animationTime=0;animating=true;
            }
            if(!animating)return;
            animationTime+=Time.unscaledDeltaTime;
            float t=Mathf.SmoothStep(0,1,animationTime/.28f);
            display.position=Vector3.Lerp(startCenter,Enlarged?readingCenter:DockPosition,t);
            display.rotation=Quaternion.Slerp(startRotation,Enlarged?readingRotation:DockRotation,t);
            float width=Enlarged?readingWidth:MonitorWidth;
            display.localScale=Vector3.one*(Mathf.Lerp(startWidth,width,t)/1200f);
            if(animationTime>=.28f) animating=false;
        }
    }
}
