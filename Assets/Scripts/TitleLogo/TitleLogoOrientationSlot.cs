using UnityEngine;

namespace UISample.TitleLogo
{
    /// <summary>
    /// Moves this UI object between a portrait slot and a landscape slot when the screen orientation changes.
    /// Position / anchor / scale per orientation are edited on the slot RectTransforms in the Hierarchy;
    /// this object is snapped to the slot's center with identity local transform.
    ///
    /// Only the parent changes (no SetActive), so OnEnable/OnDisable never fire and any running
    /// animation on this object (e.g. TitleDeliveryIntro) continues instead of restarting.
    /// Runs in edit mode too, so resizing the Game view previews the matching slot.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RectTransform))]
    public sealed class TitleLogoOrientationSlot : MonoBehaviour
    {
        [Tooltip("Parent used when height > width (세로).")]
        [SerializeField] private RectTransform _verticalSlot;

        [Tooltip("Parent used when width >= height (가로).")]
        [SerializeField] private RectTransform _horizontalSlot;

        private int _lastWidth = -1;
        private int _lastHeight = -1;

        public bool IsHorizontal { get; private set; }

        private void OnEnable()
        {
            _lastWidth = -1;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.update -= EditorTick;
                UnityEditor.EditorApplication.update += EditorTick;
            }
#endif
            Refresh();
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= EditorTick;
#endif
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            _lastWidth = -1; // re-snap after slot references change
        }

        private void EditorTick()
        {
            if (this == null || Application.isPlaying)
            {
                UnityEditor.EditorApplication.update -= EditorTick;
                return;
            }
            Refresh();
        }
#endif

        private void Update()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (!gameObject.scene.IsValid()) return; // prefab asset

            GetViewSize(out int width, out int height);
            RectTransform rt = (RectTransform)transform;
            bool horizontal = width >= height;
            RectTransform slot = horizontal ? _horizontalSlot : _verticalSlot;

            bool sizeChanged = width != _lastWidth || height != _lastHeight;
            if (!sizeChanged && (slot == null || rt.parent == slot)) return;

            _lastWidth = width;
            _lastHeight = height;
            IsHorizontal = horizontal;
            if (slot == null) return;

            if (rt.parent != slot)
            {
                rt.SetParent(slot, false);
            }

            Vector2 center = new Vector2(0.5f, 0.5f);
            rt.anchorMin = center;
            rt.anchorMax = center;
            rt.pivot = center;
            rt.anchoredPosition3D = Vector3.zero;
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
        }

        private static void GetViewSize(out int width, out int height)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Vector2 gameView = UnityEditor.Handles.GetMainGameViewSize();
                width = Mathf.Max(1, Mathf.RoundToInt(gameView.x));
                height = Mathf.Max(1, Mathf.RoundToInt(gameView.y));
                return;
            }
#endif
            width = Mathf.Max(1, Screen.width);
            height = Mathf.Max(1, Screen.height);
        }
    }
}
