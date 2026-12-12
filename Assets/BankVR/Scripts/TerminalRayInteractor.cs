using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace BankVR
{
    public sealed class TerminalRayInteractor : XRRayInteractor
    {
        public Transform TerminalSurface { get; set; }
        Matrix4x4 lastSurface;

        public override void UpdateUIModel(ref TrackedDeviceModel model)
        {
            // Force XRI to refresh a stationary pointer when the screen moves underneath it.
            // The base implementation restores the interactor's configured layer mask.
            if (TerminalSurface != null && !lastSurface.Equals(TerminalSurface.localToWorldMatrix))
            {
                lastSurface = TerminalSurface.localToWorldMatrix;
                model.raycastLayerMask = 0;
            }
            base.UpdateUIModel(ref model);
            // XRI caches the UI hit while the controller is still. Update eligibility when
            // an obstacle moves in front of the terminal, even with no new pose or trigger event.
            if (TerminalSurface != null && TryGetCurrent3DRaycastHit(out var solid) &&
                Vector3.Dot(solid.point - TerminalSurface.position, TerminalSurface.forward) < 0f)
                model.raycastLayerMask = 0;
        }
    }
}
