using UnityEngine;

namespace WallDance
{
    /// <summary>
    /// Optional camera transition ported from the BishangYuewu demo.
    /// Attach this component to any GameObject in the Prototype scene.
    /// LateUpdate runs after RibbonPrototype's camera follow and only adds a short
    /// offset around the 26.4s chapter change: left-to-right before the cut,
    /// bottom-to-top after the cut. The core route, collision and ribbon logic are untouched.
    /// </summary>
    public sealed class WallViewSwitcher : MonoBehaviour
    {
        [SerializeField] private bool enableViewTransition = true;
        [SerializeField] private float switchTime = 26.4f;
        [SerializeField] private float transitionDuration = 1.0f;
        [SerializeField] private float horizontalSweep = 2.2f;
        [SerializeField] private float verticalSweep = 2.2f;

        private RibbonPrototype prototype;
        private Camera view;
        private Vector3 appliedOffset;

        private void Awake()
        {
            prototype = FindFirstObjectByType<RibbonPrototype>();
        }

        private void LateUpdate()
        {
            if (!enableViewTransition)
            {
                appliedOffset = Vector3.zero;
                return;
            }

            if (prototype == null) prototype = FindFirstObjectByType<RibbonPrototype>();
            if (prototype == null) return;

            if (view == null)
            {
                foreach (Camera camera in Camera.allCameras)
                {
                    view = camera;
                    break;
                }
            }
            if (view == null) return;

            Vector3 basePosition = view.transform.position - appliedOffset;
            double t = prototype.TimeSeconds;
            Vector3 offset = Vector3.zero;

            if (t >= switchTime - transitionDuration && t < switchTime)
            {
                float k = Mathf.Clamp01((float)((t - (switchTime - transitionDuration)) / transitionDuration));
                float smooth = k * k * (3f - 2f * k);
                offset = new Vector3(Mathf.Lerp(-horizontalSweep, horizontalSweep, smooth), 0f, 0f);
            }
            else if (t >= switchTime && t < switchTime + transitionDuration)
            {
                float k = Mathf.Clamp01((float)((t - switchTime) / transitionDuration));
                float smooth = k * k * (3f - 2f * k);
                offset = new Vector3(0f, Mathf.Lerp(-verticalSweep, verticalSweep, smooth), 0f);
            }

            appliedOffset = offset;
            view.transform.position = basePosition + offset;
        }
    }
}
