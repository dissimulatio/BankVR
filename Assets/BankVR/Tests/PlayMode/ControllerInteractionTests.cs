using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using InputDevice = UnityEngine.InputSystem.InputDevice;
using Object = UnityEngine.Object;

namespace BankVR.Tests
{
    public sealed class TrackedTerminalFixture : BankComputerController
    {
        protected override bool UseTrackedInput => true;
    }

    public sealed class ControllerInteractionTests
    {
        const string Layout = "BankVRTestController";
        InputDevice left, right;

        [UnitySetUp]
        public IEnumerator OpenOffice()
        {
            // Expose the same grip, aim and trigger controls as the OpenXR Touch Plus layout.
            InputSystem.RegisterLayout(@"{
                ""name"":""BankVRTestController"",""extend"":""XRController"",
                ""controls"":[
                    {""name"":""devicePose"",""layout"":""Pose"",""offset"":128},
                    {""name"":""pointer"",""layout"":""Pose"",""offset"":192},
                    {""name"":""triggerPressed"",""layout"":""Button"",""format"":""FLT"",""offset"":256},
                    {""name"":""trigger"",""layout"":""Axis"",""offset"":260},
                    {""name"":""primary2DAxis"",""layout"":""Vector2"",""offset"":264}
                ]}");
            left = InputSystem.AddDevice(Layout);
            right = InputSystem.AddDevice(Layout);
            InputSystem.SetDeviceUsage(left, UnityEngine.InputSystem.CommonUsages.LeftHand);
            InputSystem.SetDeviceUsage(right, UnityEngine.InputSystem.CommonUsages.RightHand);
            SceneManager.sceneLoaded += EnableTrackedTerminal;
            try { yield return SceneManager.LoadSceneAsync("BankInvestigation_Main"); }
            finally { SceneManager.sceneLoaded -= EnableTrackedTerminal; }
            yield return null;
        }

        static void EnableTrackedTerminal(Scene scene, LoadSceneMode mode)
        {
            var terminal = Object.FindFirstObjectByType<BankComputerController>();
            var fixture = terminal.gameObject.AddComponent<TrackedTerminalFixture>();
            fixture.monitor = terminal.monitor;
            fixture.interfaceFont = terminal.interfaceFont;
            fixture.rayMaterial = terminal.rayMaterial;
            Object.DestroyImmediate(terminal);
        }

        [TearDown]
        public void RemoveControllers()
        {
            if (left != null && left.added) InputSystem.RemoveDevice(left);
            if (right != null && right.added) InputSystem.RemoveDevice(right);
            InputSystem.RemoveLayout(Layout);
        }

        static void Pose(InputDevice device, string path, Vector3 position, Quaternion rotation, bool valid = true)
        {
            var state = valid ? InputTrackingState.Position | InputTrackingState.Rotation : InputTrackingState.None;
            InputSystem.QueueDeltaStateEvent((IntegerControl)device[path + "/trackingState"], (int)state);
            InputSystem.QueueDeltaStateEvent((Vector3Control)device[path + "/position"], position);
            InputSystem.QueueDeltaStateEvent((QuaternionControl)device[path + "/rotation"], rotation);
        }

        static void Press(InputDevice device, float value)
        {
            InputSystem.QueueDeltaStateEvent((ButtonControl)device["triggerPressed"], value);
        }

        static IEnumerator Settle()
        {
            for (int i = 0; i < 5; i++) yield return null;
        }

        [UnityTest]
        public IEnumerator BothHandsTrackAimClickAndRespectDeskOcclusion()
        {
            Assert.AreEqual(1, Object.FindObjectsByType<XROrigin>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<XRUIInputModule>(FindObjectsSortMode.None).Length);
            var rays = Object.FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None);
            Assert.AreEqual(2, rays.Length);
            var terminal = Object.FindFirstObjectByType<BankComputerController>();
            var desk = terminal.GetComponentInChildren<BankDesktopUI>().transform;
            foreach (var ray in rays)
                Assert.AreSame(desk, ((TerminalRayInteractor)ray).TerminalSurface);
            Button start = null;
            float deadline = Time.realtimeSinceStartup + 30;
            while (start == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                start = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).FirstOrDefault(b => b.name == "Начать обучение");
            }
            Assert.IsNotNull(start);
            int clicks = 0;
            start.onClick = new Button.ButtonClickedEvent();
            start.onClick.AddListener(() => clicks++);
            var rect = (RectTransform)start.transform;
            Canvas.ForceUpdateCanvases();
            var point = rect.TransformPoint(rect.rect.center);
            foreach (var device in new[] { left, right })
            {
                if (device == right)
                {
                    terminal.ToggleSize();
                    yield return new WaitForSecondsRealtime(.4f);
                    Canvas.ForceUpdateCanvases();
                    point = rect.TransformPoint(rect.rect.center);
                }
                string side = device == left ? "Left" : "Right";
                var ray = rays.Single(r => r.name == side + "Hand Aim");
                var grip = ray.transform.parent.Find(side + "Hand Grip");
                var model = grip.GetComponentInChildren<MeshRenderer>(true);
                var aim = point - Vector3.forward * .35f;
                var local = ray.transform.parent.InverseTransformPoint(aim);
                var gripPosition = local + Vector3.down * .035f;
                var gripRotation = Quaternion.Euler(12, 7, 3);
                Pose(device, "devicePose", gripPosition, gripRotation);
                Pose(device, "pointer", local, Quaternion.identity);
                yield return Settle();
                Assert.IsTrue(model.gameObject.activeInHierarchy);
                Assert.Less(Vector3.Distance(grip.localPosition, gripPosition), .001f);
                Assert.Less(Quaternion.Angle(grip.localRotation, gripRotation), .1f);
                Assert.Less(Vector3.Distance(ray.transform.localPosition, local), .001f);
                Assert.IsTrue(ray.GetComponent<XRInteractorLineVisual>().enabled);
                Assert.IsTrue(ray.TryGetCurrentUIRaycastResult(out var hit), side);
                Assert.AreEqual(start, hit.gameObject.GetComponentInParent<Button>());
                var marker = ray.transform.Find("Указатель наведения").GetComponent<LineRenderer>();
                Assert.IsTrue(marker.enabled);
                Assert.Less(Vector3.Distance(marker.transform.position, point), .003f);
                int initial = clicks;
                Press(device, 1);
                yield return Settle();
                Assert.Less(marker.transform.localScale.x, 1);
                Press(device, 0);
                yield return Settle();
                Assert.AreEqual(initial + 1, clicks);

                var original = desk.position;
                desk.position -= Vector3.forward * .04f;
                yield return Settle();
                Assert.IsTrue(ray.TryGetCurrentUIRaycastResult(out var moved));
                Assert.Less(Vector3.Distance(moved.worldPosition, rect.TransformPoint(rect.rect.center)), .003f);
                desk.position = original;
                yield return Settle();

                var barrier = new GameObject("Test occluder", typeof(BoxCollider));
                barrier.transform.position = (aim + point) * .5f;
                barrier.transform.localScale = new Vector3(.1f, .1f, .02f);
                Physics.SyncTransforms();
                yield return Settle();
                Assert.IsFalse(ray.TryGetCurrentUIRaycastResult(out _));
                Assert.IsTrue(ray.TryGetCurrent3DRaycastHit(out var solid));
                Assert.AreEqual(barrier, solid.collider.gameObject);
                // Batch mode has no headset render callback. Run the same pre-render visual update here.
                ray.GetComponent<XRInteractorLineVisual>().SendMessage("OnBeforeRenderLineVisual");
                var beam = ray.GetComponent<LineRenderer>();
                Assert.IsTrue(beam.enabled);
                Assert.Less(Vector3.Distance(beam.GetPosition(beam.positionCount - 1), solid.point), .003f);
                Assert.IsFalse(marker.enabled);
                Press(device, 1);
                yield return Settle();
                Press(device, 0);
                yield return Settle();
                Assert.AreEqual(initial + 1, clicks);
                Object.Destroy(barrier);
                yield return Settle();
                Assert.IsTrue(ray.TryGetCurrentUIRaycastResult(out _));
                Assert.IsTrue(marker.enabled);

                Pose(device, "devicePose", gripPosition, gripRotation, false);
                Pose(device, "pointer", local, Quaternion.identity, false);
                yield return Settle();
                Assert.IsFalse(model.gameObject.activeInHierarchy);
                Assert.IsFalse(ray.enableUIInteraction);
                Assert.IsFalse(ray.GetComponent<XRInteractorLineVisual>().enabled);
                Press(device, 1);
                Pose(device, "devicePose", gripPosition, gripRotation);
                Pose(device, "pointer", local, Quaternion.identity);
                yield return Settle();
                Assert.IsFalse(ray.enableUIInteraction);
                Press(device, 0);
                yield return Settle();
                Assert.AreEqual(initial + 1, clicks);
                Pose(device, "devicePose", gripPosition, gripRotation, false);
                Pose(device, "pointer", local, Quaternion.identity, false);
                yield return Settle();
            }
        }
    }
}
