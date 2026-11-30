using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;

namespace UISample.TitleLogo
{
    /// <summary>
    /// Controls playback and speed of the 2D character skeleton Animator
    /// and holds optional SortingGroup / SpriteAtlas references with null safety.
    /// </summary>
    public sealed class TitleSkeletonController : MonoBehaviour
    {
        [Header("Skeleton Components")]
        [SerializeField] private Animator _animator;
        [SerializeField] private SortingGroup _sortingGroup;
        [SerializeField] private SpriteAtlas _spriteAtlas;

        [Header("Playback Settings")]
        [SerializeField] [Range(0.1f, 3f)] private float _speedMultiplier = 1f;
        [SerializeField] private bool _playOnStart = true;

        private bool _isPaused;

        public float SpeedMultiplier => _speedMultiplier;
        public bool IsPlaying => !_isPaused && _animator != null && _animator.speed > 0f;
        public SortingGroup SortingGroup => _sortingGroup;
        public SpriteAtlas SpriteAtlas => _spriteAtlas;

        private void Awake()
        {
            CacheComponents();
        }

        private void Start()
        {
            if (_playOnStart)
            {
                Play();
            }
            else
            {
                Pause();
            }
        }

        private void OnValidate()
        {
            CacheComponents();
            if (Application.isPlaying && _animator != null)
            {
                _animator.speed = _isPaused ? 0f : Mathf.Max(0.01f, _speedMultiplier);
            }
        }

        public void Play()
        {
            _isPaused = false;
            ApplyAnimatorSpeed();
        }

        public void Pause()
        {
            _isPaused = true;
            if (_animator != null)
            {
                _animator.speed = 0f;
            }
        }

        public void SetSpeed(float speed)
        {
            _speedMultiplier = Mathf.Clamp(speed, 0.1f, 3f);
            if (!_isPaused)
            {
                ApplyAnimatorSpeed();
            }
        }

        private void CacheComponents()
        {
            if (_animator == null)
            {
                _animator = GetComponent<Animator>();
            }

            if (_sortingGroup == null)
            {
                _sortingGroup = GetComponent<SortingGroup>();
            }
        }

        private void ApplyAnimatorSpeed()
        {
            if (_animator == null || _animator.runtimeAnimatorController == null)
            {
                return;
            }

            _animator.speed = Mathf.Max(0.01f, _speedMultiplier);
        }
    }
}
