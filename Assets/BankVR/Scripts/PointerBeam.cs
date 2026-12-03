using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace BankVR
{
    public class PointerBeam : MonoBehaviour
    {
        XRRayInteractor ray;
        InputAction tracked;
        LineRenderer line;
        public void Initialize(XRRayInteractor interactor,Material material,InputAction tracking)
        {
            ray=interactor;tracked=tracking;line=gameObject.AddComponent<LineRenderer>();line.useWorldSpace=true;
            line.positionCount=2;line.startWidth=.0022f;line.endWidth=.0014f;
            line.sharedMaterial=material;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;SetPreferred();
        }
        public void SetPreferred()
        {
            if(line==null)return;
            bool preferred=(name=="LeftHand")==(PlayerPrefs.GetInt("BankVR.left",0)==1);
            line.startWidth=preferred?.0025f:.0015f;
        }
        void LateUpdate()
        {
            if(line==null) return;
            UnityEngine.EventSystems.RaycastResult hit;
            bool hovering=ray.TryGetCurrentUIRaycastResult(out hit);
            line.enabled=tracked.IsPressed();
            if(!line.enabled)return;
            line.SetPosition(0,transform.position);
            line.SetPosition(1,hovering?hit.worldPosition-transform.forward*.002f:transform.position+transform.forward*.4f);
        }
    }
}
