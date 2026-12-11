using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

namespace BankVR
{
    public class VRPlayerController : MonoBehaviour
    {
        static readonly Vector3 Seat = new Vector3(0,1.22f,-.88f);
        readonly List<InputAction> owned = new List<InputAction>();
        XROrigin origin;
        Camera eyes;
        bool calibrated;
        public Camera CreateRig(Material rayMaterial, bool trackedInput, Transform terminalSurface)
        {
            var rig=new GameObject("Позиция аналитика");
            rig.transform.SetParent(transform,false);
            var offset=new GameObject("Tracking space");offset.transform.SetParent(rig.transform,false);
            var head=new GameObject("Камера аналитика",typeof(Camera),typeof(AudioListener));
            head.tag="MainCamera";head.transform.SetParent(offset.transform,false);
            eyes=head.GetComponent<Camera>();eyes.nearClipPlane=.035f;eyes.farClipPlane=35;
            head.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            eyes.fieldOfView=53; eyes.clearFlags=CameraClearFlags.SolidColor;eyes.backgroundColor=new Color(.65f,.75f,.79f);
            Application.targetFrameRate=72;
            if(!trackedInput)
            {
                head.transform.position=Seat;head.transform.LookAt(new Vector3(0,1.06f,.042f));return eyes;
            }
            rig.SetActive(false);
            origin=rig.AddComponent<XROrigin>();origin.Camera=eyes;origin.CameraFloorOffsetObject=offset;
            origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Device;origin.CameraYOffset=0;
            rig.transform.position=Seat;
            Pose(head,"<XRHMD>/centerEyePosition","<XRHMD>/centerEyeRotation");
            var manager = rig.AddComponent<XRInteractionManager>();
            Hand(offset.transform, true, rayMaterial, manager, terminalSurface);
            Hand(offset.transform, false, rayMaterial, manager, terminalSurface);
            rig.SetActive(true);
            return eyes;
        }
        InputAction Action(string name,string path,InputActionType type)
        {
            var a=new InputAction(name,type,path);owned.Add(a);a.Enable();return a;
        }
        void Pose(GameObject target,string position,string rotation)
        {
            var pose=target.AddComponent<TrackedPoseDriver>();pose.ignoreTrackingState=true;
            pose.positionInput=new InputActionProperty(Action("Позиция",position,InputActionType.Value));
            pose.rotationInput=new InputActionProperty(Action("Поворот",rotation,InputActionType.Value));
        }
        void Hand(Transform parent, bool left, Material material, XRInteractionManager manager, Transform terminalSurface)
        {
            string hand = left ? "LeftHand" : "RightHand";
            string device="<XRController>{"+hand+"}";
            var grip = new GameObject(hand + " Grip");
            grip.transform.SetParent(parent, false);
            Pose(grip, device + "/devicePose/position", device + "/devicePose/rotation");
            string modelPath = "Controllers/TouchPlus" + (left ? "Left" : "Right");
            var model = Instantiate(Resources.Load<GameObject>(modelPath), grip.transform, false);
            var go = new GameObject(hand + " Aim");
            go.transform.SetParent(parent, false);
            Pose(go, device + "/pointer/position", device + "/pointer/rotation");
            var ray = go.AddComponent<TerminalRayInteractor>();
            ray.TerminalSurface = terminalSurface;
            ray.interactionManager = manager;
            ray.enableUIInteraction = false;
            ray.maxRaycastDistance = 3;
            ray.interactionLayers = 0; // The terminal only accepts UI input.
            ray.raycastTriggerInteraction = QueryTriggerInteraction.Ignore;
            ray.raycastMask=Physics.DefaultRaycastLayers;
            var reader=new XRInputButtonReader("Курок","Усилие",true,XRInputButtonReader.InputSourceMode.InputAction);
            reader.inputActionPerformed=Action("Нажатие "+hand,device+"/triggerPressed",InputActionType.Button);
            reader.inputActionValue=Action("Ход курка "+hand,device+"/trigger",InputActionType.Value);
            ray.uiPressInput=reader;
            var scroll=new XRInputValueReader<Vector2>("Прокрутка",XRInputValueReader.InputSourceMode.InputAction);
            scroll.inputAction=Action("Прокрутка "+hand,device+"/primary2DAxis",InputActionType.Value);
            ray.uiScrollInput=scroll;
            var visual=go.AddComponent<PointerBeam>();
            visual.Initialize(ray, model, material,
                Action(hand + " Grip Tracking", device + "/devicePose/trackingState", InputActionType.Value),
                Action(hand + " Aim Tracking", device + "/pointer/trackingState", InputActionType.Value),
                reader.inputActionPerformed, left);
        }
        public void Recenter()
        {
            if(origin==null)return;
            origin.MatchOriginUpCameraForward(Vector3.up,Vector3.forward);
            origin.MoveCameraToWorldLocation(Seat);calibrated=true;
        }
        void LateUpdate()
        {
            if(origin==null || calibrated) return;
            var hmd=InputSystem.GetDevice<XRHMD>();
            if(hmd==null || !hmd.isTracked.isPressed) return;
            origin.MatchOriginUpCameraForward(Vector3.up,Vector3.forward);
            origin.MoveCameraToWorldLocation(Seat);calibrated=true;
        }
        void OnDestroy() { foreach(var a in owned) a.Dispose(); }
    }
}
