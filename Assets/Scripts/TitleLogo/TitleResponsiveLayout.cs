using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISample.TitleLogo
{
    /// <summary>
    /// Switches between horizontal and vertical title backgrounds using Aspect Envelope (Cover)
    /// scaling, tracks orientation via <see cref="_isHorizontal"/>, and manages SetActive +
    /// scale presets for both segmented and single-image 2D character skeletons.
    /// Runs in edit mode too (against the Game view size) so the editor shows exactly what Play shows.
    /// </summary>
    [ExecuteAlways]
    public sealed class TitleResponsiveLayout : MonoBehaviour
    {
        private const string SegmentedModeLabel = "분할 스켈레톤 (Segmented)";
        private const string SingleModeLabel = "통짜 스켈레톤 (Single)";

        [Header("Scene References")]
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private SpriteRenderer _bgHorizontal;
        [SerializeField] private SpriteRenderer _bgVertical;

        [Header("Character Modes")]
        [SerializeField] private Transform _segmentedCharacter;
        [SerializeField] private Transform _singleCharacter;
        [SerializeField] private bool _useSingleCharacter;

        [Header("Optional Mode Toggle UI")]
        [SerializeField] private Button _modeToggleButton;
        [SerializeField] private TMP_Text _modeToggleLabel;

        [Header("Horizontal Preset (Screen.width >= Screen.height)")]
        [SerializeField] private Vector3 _horizontalCharacterScale = new Vector3(0.36f, 0.36f, 1f);

        [Header("Vertical Preset (Screen.height > Screen.width)")]
        [SerializeField] private Vector3 _verticalCharacterScale = new Vector3(0.30f, 0.30f, 1f);

        private int _lastWidth = -1;
        private int _lastHeight = -1;
        private bool _isHorizontal;
        private bool _hasAppliedLayout;

        public bool IsHorizontal => _isHorizontal;
        public bool HasAppliedLayout => _hasAppliedLayout;
        public bool UseSingleCharacter => _useSingleCharacter;

        private void Awake()
        {
            ResolveCamera();
            if (Application.isPlaying)
            {
                BindModeToggleButton();
            }
            ApplyCharacterMode();
            ApplyLayout();
        }

        private void Start()
        {
            ApplyCharacterMode();
            ApplyLayout();
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            // Update() only runs on scene changes in edit mode; poll so Game view resizes apply immediately.
            if (!Application.isPlaying)
            {
                UnityEditor.EditorApplication.update -= EditorTick;
                UnityEditor.EditorApplication.update += EditorTick;
            }
#endif
            _hasAppliedLayout = false;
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
            // Preset values edited in the inspector are re-applied on the next tick
            // (SetActive is not allowed inside OnValidate).
            _hasAppliedLayout = false;
        }

        private void EditorTick()
        {
            if (this == null || Application.isPlaying)
            {
                UnityEditor.EditorApplication.update -= EditorTick;
                return;
            }
            RefreshIfNeeded();
        }
#endif

        private void OnDestroy()
        {
            if (_modeToggleButton != null)
            {
                _modeToggleButton.onClick.RemoveListener(ToggleCharacterMode);
            }
        }

        private void Update()
        {
            RefreshIfNeeded();
        }

        private void RefreshIfNeeded()
        {
            GetViewSize(out int width, out int height);
            bool nextIsHorizontal = width >= height;

            if (!_hasAppliedLayout || nextIsHorizontal != _isHorizontal || width != _lastWidth || height != _lastHeight)
            {
                ApplyLayout();
            }
        }

        /// <summary>Screen size at runtime; Game view size in edit mode (Screen.* is unreliable there).</summary>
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

        public void ToggleCharacterMode()
        {
            SetCharacterMode(!_useSingleCharacter);
        }

        public void SetCharacterMode(bool useSingle)
        {
            _useSingleCharacter = useSingle;
            ApplyCharacterMode();
            ApplyCharacterScale();
        }

        public void ApplyLayout()
        {
            if (!gameObject.scene.IsValid())
            {
                return; // prefab asset, nothing to lay out
            }

            GetViewSize(out int width, out int height);
            bool nextIsHorizontal = width >= height;

            _lastWidth = width;
            _lastHeight = height;
            _isHorizontal = nextIsHorizontal;
            _hasAppliedLayout = true;

            if (_bgHorizontal != null && _bgHorizontal.gameObject.activeSelf != _isHorizontal)
            {
                _bgHorizontal.gameObject.SetActive(_isHorizontal);
            }

            if (_bgVertical != null && _bgVertical.gameObject.activeSelf == _isHorizontal)
            {
                _bgVertical.gameObject.SetActive(!_isHorizontal);
            }

            SpriteRenderer activeBg = _isHorizontal ? _bgHorizontal : _bgVertical;
            if (activeBg != null)
            {
                FitBackgroundCover(activeBg, width, height);
            }

            ApplyCharacterMode();
            ApplyCharacterScale();
        }

        private void BindModeToggleButton()
        {
            if (_modeToggleButton == null)
            {
                return;
            }

            _modeToggleButton.onClick.RemoveListener(ToggleCharacterMode);
            _modeToggleButton.onClick.AddListener(ToggleCharacterMode);
        }

        private void ApplyCharacterMode()
        {
            if (_segmentedCharacter != null)
            {
                _segmentedCharacter.gameObject.SetActive(!_useSingleCharacter);
            }

            if (_singleCharacter != null)
            {
                _singleCharacter.gameObject.SetActive(_useSingleCharacter);
            }

            if (_modeToggleLabel != null)
            {
                _modeToggleLabel.text = _useSingleCharacter ? SingleModeLabel : SegmentedModeLabel;
            }
        }

        private void ApplyCharacterScale()
        {
            Vector3 targetScale = _isHorizontal ? _horizontalCharacterScale : _verticalCharacterScale;

            if (_segmentedCharacter != null && _segmentedCharacter.localScale != targetScale)
            {
                _segmentedCharacter.localScale = targetScale;
            }

            if (_singleCharacter != null && _singleCharacter.localScale != targetScale)
            {
                _singleCharacter.localScale = targetScale;
            }
        }

        private void ResolveCamera()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }
        }

        private void FitBackgroundCover(SpriteRenderer bgRenderer, int screenWidth, int screenHeight)
        {
            if (bgRenderer == null || bgRenderer.sprite == null)
            {
                return;
            }

            ResolveCamera();
            if (_targetCamera == null || !_targetCamera.orthographic)
            {
                return;
            }

            Vector2 spriteSize = bgRenderer.sprite.bounds.size;
            if (spriteSize.x <= 0.0001f || spriteSize.y <= 0.0001f)
            {
                return;
            }

            float camHeight = _targetCamera.orthographicSize * 2f;
            float aspect = (float)screenWidth / screenHeight;
            float camWidth = camHeight * aspect;

            float coverScale = Mathf.Max(camWidth / spriteSize.x, camHeight / spriteSize.y);

            // Cover is a world-space size; divide out any parent scale so the result is the same
            // wherever the background sits in the hierarchy.
            Transform parent = bgRenderer.transform.parent;
            Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;
            float sx = Mathf.Abs(parentScale.x) > 0.0001f ? coverScale / parentScale.x : coverScale;
            float sy = Mathf.Abs(parentScale.y) > 0.0001f ? coverScale / parentScale.y : coverScale;
            Vector3 targetScale = new Vector3(sx, sy, 1f);
            if (bgRenderer.transform.localScale != targetScale)
            {
                bgRenderer.transform.localScale = targetScale;
            }

            Vector3 camPos = _targetCamera.transform.position;
            Vector3 bgPos = bgRenderer.transform.position;
            Vector3 targetPos = new Vector3(camPos.x, camPos.y, bgPos.z);
            if (bgPos != targetPos)
            {
                bgRenderer.transform.position = targetPos;
            }
        }
    }
}
