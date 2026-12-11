using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace BankVR
{
    public sealed class TerminalRayInteractor : XRRayInteractor
    {
        public Transform TerminalSurface { get; set; }

        public override void UpdateUIModel(ref TrackedDeviceModel model)
        {
            base.UpdateUIModel(ref model);
            // XRI caches the UI hit while the controller is still. Update eligibility when
            // an obstacle moves in front of the terminal, even with no new pose or trigger event.
            if (TerminalSurface != null && TryGetCurrent3DRaycastHit(out var solid) &&
                Vector3.Dot(solid.point - TerminalSurface.position, TerminalSurface.forward) < 0f)
                model.raycastLayerMask = 0;
        }
    }
}
