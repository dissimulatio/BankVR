using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace BankVR
{
    // Apply tracking validity before the interaction manager processes this frame's input.
    [DefaultExecutionOrder(-31000)]
    public sealed class PointerBeam : MonoBehaviour
    {
        const int FullPose = (int)(InputTrackingState.Position | InputTrackingState.Rotation);
        XRRayInteractor ray;
        XRInteractorLineVisual visual;
        GameObject model;
        LineRenderer reticle;
        InputAction gripState, aimState, trigger;
        bool left, armed;
        MaterialPropertyBlock tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void Initialize(XRRayInteractor interactor, GameObject controller, Material material,
            InputAction gripTracking, InputAction aimTracking, InputAction press, bool isLeft)
        {
            tint = new MaterialPropertyBlock();
            ray = interactor;
            model = controller;
            gripState = gripTracking;
            aimState = aimTracking;
            trigger = press;
            left = isLeft;
            model.SetActive(false);

            var line = ray.gameObject.AddComponent<LineRenderer>();
            ConfigureRenderer(line, material);
            visual = ray.gameObject.AddComponent<XRInteractorLineVisual>();
            visual.stopLineAtFirstRaycastHit = true;
            visual.overrideInteractorLineLength = false;
            visual.smoothMovement = false;
            visual.snapEndpointIfAvailable = false;
            visual.enabled = false;
            line.enabled = false;
            SetPreferred();

            var marker = new GameObject("Указатель наведения");
            marker.transform.SetParent(transform, false);
            reticle = marker.AddComponent<LineRenderer>();
            ConfigureRenderer(reticle, material);
            reticle.useWorldSpace = false;
            reticle.loop = true;
            reticle.widthMultiplier = .0008f;
            reticle.positionCount = 24;
            for (int i = 0; i < reticle.positionCount; i++)
            {
                float angle = 2 * Mathf.PI * i / reticle.positionCount;
                reticle.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * .0032f);
            }
            reticle.enabled = false;
        }

        static void ConfigureRenderer(LineRenderer line, Material material)
        {
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        public void SetPreferred()
        {
            if (visual != null)
                visual.lineWidth = left == (PlayerPrefs.GetInt("BankVR.left", 0) == 1) ? .0016f : .0012f;
        }

        void Update()
        {
            bool hasGrip = (gripState.ReadValue<int>() & FullPose) == FullPose;
            bool hasAim = hasGrip && (aimState.ReadValue<int>() & FullPose) == FullPose;
            if (model.activeSelf != hasGrip) model.SetActive(hasGrip);
            if (!hasAim) armed = false;
            else if (!trigger.IsPressed()) armed = true;
            ray.enableUIInteraction = hasAim && armed;
            visual.enabled = hasAim;
        }

        void LateUpdate()
        {
            Selectable target = null;
            if (ray.enableUIInteraction && ray.TryGetCurrentRaycast(out _, out _, out var hit, out _, out bool uiClosest)
                && uiClosest && hit.HasValue && hit.Value.gameObject != null)
            {
                target = hit.Value.gameObject.GetComponentInParent<Selectable>();
                if (target != null && target.isActiveAndEnabled && target.IsInteractable())
                {
                    var normal = hit.Value.gameObject.transform.forward;
                    reticle.transform.SetPositionAndRotation(hit.Value.worldPosition - normal * .0012f,
                        Quaternion.LookRotation(normal));
                    bool pressed = trigger.IsPressed();
                    reticle.transform.localScale = Vector3.one * (pressed ? .72f : 1f);
                    tint.SetColor(BaseColor, pressed ? DesktopWidgets.Amber : DesktopWidgets.Teal);
                    reticle.SetPropertyBlock(tint);
                    reticle.enabled = true;
                    return;
                }
            }
            reticle.enabled = false;
        }
    }
}
