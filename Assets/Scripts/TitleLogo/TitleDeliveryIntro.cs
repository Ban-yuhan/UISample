using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace UISample.TitleLogo
{
    /// <summary>
    /// "택배왔송" title logo intro, built from the layered PNGs (box / truck / scanner / text).
    /// Timeline follows SampleTitle.gif (120 frames x 50ms):
    ///   truck drives in → box drops out of the truck and lands (squash + dust) → scanner pops →
    ///   red scan line sweeps the box → title letters pop one by one with scanner rings →
    ///   truck returns to its slot → idle loop.
    /// All layers share the same parent (logo root) and keep the positions the builder placed them at,
    /// which are captured as "home" values in Awake.
    /// </summary>
    public sealed class TitleDeliveryIntro : MonoBehaviour
    {
        [Header("Layers")]
        [SerializeField] private RectTransform _box;
        [SerializeField] private RectTransform _truck;
        [SerializeField] private CanvasGroup _truckGroup;
        [SerializeField] private RectTransform _scanner;
        [SerializeField] private RectTransform _textRoot;
        [Tooltip("Masked slices of the single title sprite, one per letter (택, 배, 왔, 송).")]
        [SerializeField] private CanvasGroup[] _letters;
        [Tooltip("Un-sliced title image shown after the letters have landed (no slice seams).")]
        [SerializeField] private GameObject _textFull;

        [Header("FX")]
        [SerializeField] private RectTransform _scanLine;
        [SerializeField] private CanvasGroup _scanLineGroup;
        [SerializeField] private CanvasGroup[] _rings;
        [Tooltip("Round-robin pool for truck exhaust / landing dust puffs.")]
        [SerializeField] private CanvasGroup[] _dustPool;

        [Header("Truck Path (logo-local px)")]
        [SerializeField] private Vector2 _truckDropPoint = new Vector2(-20f, 330f);
        [SerializeField] private float _truckDriveScale = 0.8f;
        [SerializeField] private float _truckOffscreenX = 1100f;

        [Header("Options")]
        [Tooltip("Play the intro every time this object becomes active (scene start, panel re-open). " +
                 "Off = jump to the final pose; call Play() yourself.")]
        [SerializeField] private bool _playOnEnable = true;

        private Vector2 _boxHome, _truckHome, _scannerHome, _textHome, _scanLineHome;
        private Vector3 _truckHomeScale;
        private bool _homesCached;
        private int _dustCursor;

        private Sequence _intro;
        private readonly List<Tween> _idle = new List<Tween>();

        private void Awake()
        {
            CacheHomes();
        }

        private void OnEnable()
        {
            // OnDisable kills every tween, so re-entering must restart from a clean state.
            if (_playOnEnable) Play();
            else ShowFinal();
        }

        private void OnDisable()
        {
            KillAll();
        }

        private void CacheHomes()
        {
            if (_homesCached) return;
            _boxHome = _box.anchoredPosition;
            _truckHome = _truck.anchoredPosition;
            _truckHomeScale = _truck.localScale;
            _scannerHome = _scanner.anchoredPosition;
            _textHome = _textRoot.anchoredPosition;
            _scanLineHome = _scanLine.anchoredPosition;
            _homesCached = true;
        }

        [ContextMenu("Replay")]
        public void Replay() => Play();

        public void Play()
        {
            CacheHomes();
            KillAll();
            ResetToStart();

            var s = DOTween.Sequence().SetLink(gameObject);
            _intro = s;

            // 0.30s ─ truck drives in from the left, kicking up exhaust.
            // Start values are given explicitly with From(..., setImmediately: false) so tweens never
            // depend on callback/tween ordering at the same timeline position.
            Vector2 truckFrom = new Vector2(-_truckOffscreenX, _truckDropPoint.y - 20f);
            _truck.anchoredPosition = truckFrom;
            _truck.localScale = _truckHomeScale * _truckDriveScale;
            s.Insert(0.30f, _truckGroup.DOFade(1f, 0.15f));
            s.Insert(0.30f, _truck.DOAnchorPos(_truckDropPoint, 0.70f).From(truckFrom, false, false).SetEase(Ease.OutQuad));
            s.Insert(0.30f, TruckBounce(0.70f));
            for (float t = 0.35f; t < 1.0f; t += 0.12f) s.InsertCallback(t, EmitTruckDust);

            // 1.00s ─ box pops out of the truck, grows and falls to its slot; truck leaves to the right.
            Vector2 boxFrom = _truckDropPoint + new Vector2(0f, -120f);
            s.InsertCallback(1.00f, () => _box.gameObject.SetActive(true));
            s.Insert(1.00f, _box.DOAnchorPos(_boxHome, 0.40f).From(boxFrom, true, false).SetEase(Ease.InQuad));
            s.Insert(1.00f, _box.DOScale(1f, 0.40f).From(Vector3.one * 0.25f, true, false).SetEase(Ease.OutQuad));
            s.Insert(1.00f, _box.DOLocalRotate(Vector3.zero, 0.40f).From(new Vector3(0f, 0f, 14f), true, false).SetEase(Ease.OutQuad));
            s.Insert(1.05f, _truck.DOAnchorPosX(_truckOffscreenX, 0.55f).SetEase(Ease.InQuad));
            s.Insert(1.35f, _truckGroup.DOFade(0f, 0.20f));

            // 1.40s ─ landing: squash, stretch back, dust on both sides.
            s.Insert(1.40f, _box.DOScale(new Vector3(1.14f, 0.84f, 1f), 0.07f).SetEase(Ease.OutQuad));
            s.Insert(1.47f, _box.DOScale(new Vector3(0.96f, 1.05f, 1f), 0.10f).SetEase(Ease.OutQuad));
            s.Insert(1.57f, _box.DOScale(1f, 0.20f).SetEase(Ease.OutBack));
            s.InsertCallback(1.42f, EmitLandingDust);

            // 1.75s ─ scanner pops in.
            s.InsertCallback(1.75f, () => _scanner.gameObject.SetActive(true));
            s.Insert(1.75f, _scanner.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2.6f));
            s.Insert(1.75f, _scanner.DOLocalRotate(Vector3.zero, 0.35f).SetEase(Ease.OutBack));

            // 2.10s ─ red scan line sweeps the box from top to bottom.
            float boxTop = _boxHome.y + _box.rect.height * 0.92f;
            float boxBottom = _boxHome.y + _box.rect.height * 0.08f;
            s.Insert(2.10f, _scanLineGroup.DOFade(1f, 0.10f));
            s.Insert(2.10f, _scanLine.DOAnchorPos(new Vector2(_scanLineHome.x, boxBottom), 0.75f)
                .From(new Vector2(_scanLineHome.x, boxTop), true, false).SetEase(Ease.InOutSine));
            s.Insert(2.70f, _scanLineGroup.DOFade(0f, 0.15f));

            // 2.95s ─ scanner "beep": kick + rings, then letters pop left to right.
            s.Insert(2.95f, _scanner.DOPunchScale(Vector3.one * 0.12f, 0.30f, 6, 0.6f));
            for (int i = 0; i < _rings.Length; i++) s.Insert(2.95f + i * 0.16f, RingPulse(_rings[i]));

            const float letterStart = 3.00f;
            const float letterGap = 0.11f;
            for (int i = 0; i < _letters.Length; i++)
            {
                var letter = _letters[i];
                var rt = (RectTransform)letter.transform;
                float t = letterStart + i * letterGap;
                s.Insert(t, letter.DOFade(1f, 0.12f));
                s.Insert(t, rt.DOScale(1f, 0.30f).From(Vector3.one * 1.45f, true, false).SetEase(Ease.OutBack, 2.2f));
            }

            float lettersDone = letterStart + (_letters.Length - 1) * letterGap + 0.30f;
            s.InsertCallback(lettersDone, SwapToFullText);
            s.Insert(lettersDone, _textRoot.DOPunchScale(Vector3.one * 0.05f, 0.25f, 4, 0.5f));

            // 3.75s ─ truck comes back to its final slot.
            s.InsertCallback(3.75f, () => _truck.localScale = _truckHomeScale);
            s.Insert(3.75f, _truckGroup.DOFade(1f, 0.15f));
            s.Insert(3.75f, _truck.DOAnchorPos(_truckHome, 0.45f)
                .From(_truckHome + new Vector2(-520f, 0f), false, false).SetEase(Ease.OutBack, 1.4f));
            s.InsertCallback(3.80f, EmitTruckDust);
            s.InsertCallback(3.95f, EmitTruckDust);

            s.OnComplete(StartIdle);
        }

        /// <summary>Jumps straight to the end state (useful for skip buttons / editor preview).</summary>
        public void ShowFinal()
        {
            CacheHomes();
            KillAll();
            ResetToStart();

            _box.gameObject.SetActive(true);
            _box.localScale = Vector3.one;
            _box.anchoredPosition = _boxHome;
            _scanner.gameObject.SetActive(true);
            _scanner.localScale = Vector3.one;
            _scanner.localEulerAngles = Vector3.zero;
            SwapToFullText();
            _truck.anchoredPosition = _truckHome;
            _truck.localScale = _truckHomeScale;
            _truckGroup.alpha = 1f;
            StartIdle();
        }

        private void ResetToStart()
        {
            _box.gameObject.SetActive(false);
            _box.anchoredPosition = _boxHome;
            _box.localScale = Vector3.one;
            _box.localEulerAngles = Vector3.zero;

            _truck.anchoredPosition = _truckHome;
            _truck.localScale = _truckHomeScale;
            _truck.localEulerAngles = Vector3.zero;
            _truckGroup.alpha = 0f;

            _scanner.gameObject.SetActive(false);
            _scanner.anchoredPosition = _scannerHome;
            _scanner.localScale = Vector3.zero;
            _scanner.localEulerAngles = new Vector3(0f, 0f, -25f);

            _textRoot.anchoredPosition = _textHome;
            _textRoot.localScale = Vector3.one;
            _textFull.SetActive(false);
            foreach (var letter in _letters)
            {
                letter.gameObject.SetActive(true);
                letter.alpha = 0f;
                letter.transform.localScale = Vector3.one;
            }

            _scanLine.anchoredPosition = _scanLineHome;
            _scanLineGroup.alpha = 0f;
            foreach (var ring in _rings) ring.alpha = 0f;
            foreach (var dust in _dustPool) dust.alpha = 0f;
        }

        private void SwapToFullText()
        {
            foreach (var letter in _letters)
            {
                letter.DOKill();
                letter.transform.DOKill();
                letter.gameObject.SetActive(false);
            }
            _textFull.SetActive(true);
        }

        private void StartIdle()
        {
            // Truck idles with a small engine hop and a puff of exhaust.
            var hop = DOTween.Sequence().SetLink(gameObject)
                .Append(_truck.DOAnchorPosY(_truckHome.y + 9f, 0.14f).SetEase(Ease.OutQuad))
                .Append(_truck.DOAnchorPosY(_truckHome.y, 0.14f).SetEase(Ease.InQuad))
                .AppendCallback(EmitTruckDust)
                .AppendInterval(0.55f)
                .SetLoops(-1);
            _idle.Add(hop);

            _idle.Add(_textRoot.DOScale(1.025f, 1.1f).SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo).SetLink(gameObject));

            _scanner.localEulerAngles = new Vector3(0f, 0f, -4f);
            _idle.Add(_scanner.DOLocalRotate(new Vector3(0f, 0f, 4f), 0.9f).SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo).SetLink(gameObject));
        }

        // ------------------------------------------------------------------ helpers

        private Tween TruckBounce(float duration)
        {
            int hops = Mathf.Max(1, Mathf.RoundToInt(duration / 0.14f));
            return _truck.DOLocalRotate(new Vector3(0f, 0f, 2.5f), duration / hops)
                .From(new Vector3(0f, 0f, -1.5f))
                .SetEase(Ease.InOutSine)
                .SetLoops(hops, LoopType.Yoyo)
                .OnComplete(() => _truck.localEulerAngles = Vector3.zero);
        }

        private Tween RingPulse(CanvasGroup ring)
        {
            var rt = (RectTransform)ring.transform;
            return DOTween.Sequence()
                .Append(rt.DOScale(1.6f, 0.60f).From(Vector3.one * 0.35f, false, false).SetEase(Ease.OutQuad))
                .Join(ring.DOFade(0f, 0.60f).From(0.9f, false, false).SetEase(Ease.InQuad));
        }

        private void EmitTruckDust()
        {
            // Exhaust leaves from the truck's rear-bottom corner and drifts backwards (left).
            Vector2 size = _truck.rect.size * _truck.localScale.x;
            Vector2 rear = _truck.anchoredPosition + new Vector2(-size.x * 0.46f, -size.y * 0.30f);
            EmitDust(rear, new Vector2(-70f, Random.Range(-6f, 18f)), Random.Range(0.45f, 0.7f));
        }

        private void EmitLandingDust()
        {
            float halfWidth = _box.rect.width * 0.42f;
            float y = _boxHome.y + 40f;
            EmitDust(new Vector2(_boxHome.x - halfWidth, y), new Vector2(-110f, 25f), 1.0f);
            EmitDust(new Vector2(_boxHome.x + halfWidth, y), new Vector2(110f, 25f), 1.0f);
            EmitDust(new Vector2(_boxHome.x - halfWidth * 0.75f, y - 10f), new Vector2(-60f, 50f), 0.7f);
            EmitDust(new Vector2(_boxHome.x + halfWidth * 0.75f, y - 10f), new Vector2(60f, 50f), 0.7f);
        }

        private void EmitDust(Vector2 position, Vector2 drift, float size)
        {
            if (_dustPool == null || _dustPool.Length == 0) return;
            var dust = _dustPool[_dustCursor];
            _dustCursor = (_dustCursor + 1) % _dustPool.Length;

            var rt = (RectTransform)dust.transform;
            rt.DOKill();
            dust.DOKill();
            rt.anchoredPosition = position;
            rt.localScale = Vector3.one * (0.35f * size);
            dust.alpha = 0.95f;

            rt.DOScale(size, 0.45f).SetEase(Ease.OutQuad).SetLink(gameObject);
            rt.DOAnchorPos(position + drift, 0.50f).SetEase(Ease.OutQuad).SetLink(gameObject);
            dust.DOFade(0f, 0.30f).SetDelay(0.20f).SetLink(gameObject);
        }

        private void KillAll()
        {
            _intro?.Kill();
            _intro = null;
            foreach (var t in _idle) t?.Kill();
            _idle.Clear();

            KillTarget(_box);
            KillTarget(_truck);
            KillTarget(_truckGroup);
            KillTarget(_scanner);
            KillTarget(_textRoot);
            KillTarget(_scanLine);
            KillTarget(_scanLineGroup);
            if (_letters != null)
                foreach (var l in _letters) { KillTarget(l); KillTarget(l != null ? l.transform : null); }
            if (_rings != null)
                foreach (var r in _rings) { KillTarget(r); KillTarget(r != null ? r.transform : null); }
            if (_dustPool != null)
                foreach (var d in _dustPool) { KillTarget(d); KillTarget(d != null ? d.transform : null); }
        }

        private static void KillTarget(Object target)
        {
            if (target != null) DOTween.Kill(target);
        }
    }
}
