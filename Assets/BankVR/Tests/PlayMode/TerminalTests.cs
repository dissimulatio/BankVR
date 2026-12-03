using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.TestTools;
namespace BankVR.Tests
{
    public class TerminalTests
    {
        static Button Find(string name)=>Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b=>b.name==name);
        [UnityTest] public IEnumerator StartTrainingFromOfficeMonitor()
        {
            yield return SceneManager.LoadSceneAsync("BankInvestigation_Main");
            float until=Time.realtimeSinceStartup+30f;
            while(Find("Начать обучение")==null && Time.realtimeSinceStartup<until)yield return null;
            var start=Find("Начать обучение");Assert.IsNotNull(start);
            // Batchmode has no visible Game View. Render the newly created controls once before hit testing.
            yield return null;
            Canvas.ForceUpdateCanvases();
            var camera=Camera.main;
            var target=RenderTexture.GetTemporary(Screen.width,Screen.height,24);
            var prior=camera.targetTexture;
            try {camera.targetTexture=target;camera.Render();} finally {camera.targetTexture=prior;RenderTexture.ReleaseTemporary(target);}

            var point=RectTransformUtility.WorldToScreenPoint(Camera.main,((RectTransform)start.transform).TransformPoint(((RectTransform)start.transform).rect.center));
            var eventSystem=UnityEngine.EventSystems.EventSystem.current;
            var click=new UnityEngine.EventSystems.PointerEventData(eventSystem){position=point};
            var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            eventSystem.RaycastAll(click,hits);
            Assert.IsNotEmpty(hits,"Луч из точки кнопки попал в World Space Canvas");
            var recipient=UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,click,UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(start.gameObject,recipient);
            yield return null;
            Assert.IsNotNull(Find("Задание"));Assert.IsNotNull(Find("Законодательство"));
            Assert.AreEqual(1,Object.FindObjectsByType<UnityEngine.EventSystems.EventSystem>(FindObjectsSortMode.None).Length);
            Find("Законодательство").onClick.Invoke();yield return null;
            Assert.IsNotNull(Find("Найти"));
        }
    }
}
