using LogistiCore.Facility;
using LogistiCore.Map;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.UI
{
    /// <summary>
    /// Coins (and XP marks) that fly from a confirmed reward to the top bar: from the reward card's amount to
    /// the LGC slot (<see cref="MapTopHud.BalanceRootName"/>) and the level badge
    /// (<see cref="MapTopHud.LevelRootName"/>), along fanned curves. While they fly the slot keeps its old number;
    /// when the first one lands the slot pulses and counts up to the backend's new value
    /// (<see cref="MapTopHudMotion"/>). Pure presentation: it carries no amount and changes no game state.
    /// <para>
    /// One layer per screen canvas, built lazily with a fixed pool of <see cref="MaxPieces"/> images; flying
    /// moves them without allocating. Effects quality Low launches nothing (the number just changes);
    /// Medium sends about half the pieces.
    /// </para>
    /// <para>
    /// The coins' sound (<see cref="UiSoundCue.CoinsLand"/>) plays when the first coin lands, or at once when
    /// nothing flies (Low, or the slot is off screen).
    /// </para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RewardFly : MonoBehaviour
    {
        public const string ObjectName = "RewardFly";
        public const int MaxPieces = UiFeel.HighCoins + UiFeel.HighXpPieces;
        public const float FlightSeconds = 0.62f;
        public const float StaggerSeconds = 0.045f;
        public const float MinPieceSize = 18f;
        public const float MaxPieceSize = 44f;

        static readonly Color CoinInk = new Color(0.96f, 0.78f, 0.34f, 1f);

        readonly RectTransform[] _pieces = new RectTransform[MaxPieces];
        readonly Image[] _images = new Image[MaxPieces];
        readonly Vector2[] _start = new Vector2[MaxPieces];
        readonly Vector2[] _control = new Vector2[MaxPieces];
        readonly Vector2[] _end = new Vector2[MaxPieces];
        readonly float[] _delay = new float[MaxPieces];
        readonly bool[] _money = new bool[MaxPieces];
        readonly bool[] _live = new bool[MaxPieces];
        RectTransform _rect;
        int _count;
        float _elapsed;
        bool _flying;
        bool _moneyLanded;
        bool _xpLanded;
        MapTopHudMotion _moneyMotion;
        MapTopHudMotion _xpMotion;
        FacilityEffectsSettings _effects;
        bool _built;

        public bool Flying => _flying;
        public int PieceCount => _count;

        /// <summary>Tests pick the Effects quality.</summary>
        internal FacilityEffectsSettings EffectsSettings
        {
            get => _effects;
            set => _effects = value;
        }

        internal Vector2 PieceStart(int index) => _start[index];
        internal Vector2 PieceEnd(int index) => _end[index];
        internal bool PieceIsMoney(int index) => _money[index];

        internal Vector2 PiecePosition(int index)
        {
            return _pieces[index] != null ? _pieces[index].anchoredPosition : Vector2.zero;
        }

        internal bool PieceVisible(int index)
        {
            return _pieces[index] != null && _pieces[index].gameObject.activeSelf;
        }

        /// <summary>The fly layer of the canvas <paramref name="anywhere"/> is on (its root canvas), created once.</summary>
        public static RewardFly For(Component anywhere)
        {
            if (anywhere == null)
                return null;
            var canvas = anywhere.GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            return Attach(root);
        }

        public static RewardFly Attach(RectTransform root)
        {
            if (root == null)
                return null;

            var existing = root.Find(ObjectName);
            if (existing != null && existing.TryGetComponent<RewardFly>(out var found))
                return found;

            var item = new GameObject(ObjectName, typeof(RectTransform));
            ShellWidgets.Mark(item);
            item.transform.SetParent(root, false);
            var fly = item.AddComponent<RewardFly>();
            fly.Build();
            fly.enabled = false;
            return fly;
        }

        /// <summary>
        /// Sends coins from <paramref name="source"/> to the LGC slot when <paramref name="money"/>, and XP marks to
        /// the level badge when <paramref name="xp"/> (each only if its slot is on screen). Returns the pieces sent;
        /// 0 on Effects quality Low, where the slots simply show the new values. <paramref name="xpSource"/>: where the XP marks
        /// start when the card shows them on their own.
        /// </summary>
        public int Launch(RectTransform source, bool money, bool xp, bool gold = false, RectTransform xpSource = null)
        {
            Build();
            var quality = UiFeel.Read(ref _effects);
            var root = transform.parent;
            var moneySlot = money ? FindSlot(root, MapTopHud.BalanceRootName) : null;
            var levelSlot = xp ? FindSlot(root, MapTopHud.LevelRootName) : null;
            var moneyTarget = Target(moneySlot, null);
            var xpTarget = Target(levelSlot, "LevelBadge");
            var coins = moneyTarget != null ? UiFeel.Coins(quality) : 0;
            var marks = xpTarget != null ? UiFeel.XpPieces(quality) : 0;
            // Gold bars fly in the XP marks' share of the pool: a purchase brings no XP.
            var goldTarget = gold && marks == 0 ? Target(FindSlot(root, MapTopHud.GoldRootName), null) : null;
            var bars = goldTarget != null ? UiFeel.XpPieces(quality) : 0;
            if (source == null || coins + marks + bars == 0)
            {
                if (money)
                    UiSoundPlayer.Play(this, UiSoundCue.CoinsLand);
                return 0;
            }

            Stop();
            transform.SetAsLastSibling();
            var from = LocalCenter(source);
            _moneyMotion = coins > 0 ? moneySlot.GetComponent<MapTopHudMotion>() : null;
            _xpMotion = marks > 0 ? levelSlot.GetComponent<MapTopHudMotion>() : null;
            _count = 0;
            if (coins > 0)
                AddPieces(from, moneyTarget, coins, true);
            if (marks > 0)
                AddPieces(xpSource != null ? LocalCenter(xpSource) : from, xpTarget, marks, false);
            if (bars > 0)
                AddPieces(from, goldTarget, bars, false, true);

            var seconds = FlightSeconds + StaggerSeconds * _count + 0.15f;
            if (_moneyMotion != null)
                _moneyMotion.Hold(seconds);
            if (_xpMotion != null)
                _xpMotion.Hold(seconds);
            _elapsed = 0f;
            _flying = true;
            _moneyLanded = coins == 0;
            _xpLanded = marks == 0;
            enabled = true;
            Step(0f);
            return _count;
        }

        /// <summary>Hides every piece and lets held numbers count at once.</summary>
        public void Stop()
        {
            for (var i = 0; i < MaxPieces; i++)
            {
                _live[i] = false;
                if (_pieces[i] != null && _pieces[i].gameObject.activeSelf)
                    _pieces[i].gameObject.SetActive(false);
            }

            if (_flying)
            {
                if (!_moneyLanded && _moneyMotion != null)
                    _moneyMotion.Land();
                if (!_xpLanded && _xpMotion != null)
                    _xpMotion.Land();
            }

            _flying = false;
            _count = 0;
        }

        void Update()
        {
            if (!Application.isPlaying)
                return;
            if (_flying)
                Step(Time.unscaledDeltaTime);
            else
                enabled = false;
        }

        void OnDisable()
        {
            if (_flying)
                Stop();
        }

        /// <summary>Advances the flight by <paramref name="seconds"/> (tests drive it directly).</summary>
        internal void Step(float seconds)
        {
            if (!_flying)
                return;

            _elapsed += Mathf.Max(0f, seconds);
            var live = 0;
            for (var i = 0; i < _count; i++)
            {
                if (!_live[i])
                    continue;

                var t = (_elapsed - _delay[i]) / FlightSeconds;
                var piece = _pieces[i];
                if (t >= 1f)
                {
                    piece.anchoredPosition = _end[i];
                    piece.gameObject.SetActive(false);
                    _live[i] = false;
                    Landed(_money[i]);
                    continue;
                }

                live++;
                if (t <= 0f)
                {
                    piece.localScale = Vector3.zero;
                    piece.anchoredPosition = _start[i];
                    continue;
                }

                // Leaves quickly, then speeds into the slot.
                var eased = UiFeel.EaseInOutCubic(t);
                piece.anchoredPosition = UiFeel.Bezier(_start[i], _control[i], _end[i], eased);
                var pop = t < 0.18f ? UiFeel.EaseOutBack(t / 0.18f) : 1f - 0.4f * Mathf.Clamp01((t - 0.7f) / 0.3f);
                piece.localScale = new Vector3(pop, pop, 1f);
            }

            if (live == 0)
            {
                _flying = false;
                _count = 0;
            }
        }

        void Landed(bool money)
        {
            if (money && !_moneyLanded)
            {
                _moneyLanded = true;
                UiSoundPlayer.Play(this, UiSoundCue.CoinsLand);
                if (_moneyMotion != null)
                    _moneyMotion.Land();
            }
            else if (!money && !_xpLanded)
            {
                _xpLanded = true;
                if (_xpMotion != null)
                    _xpMotion.Land();
            }
        }

        void AddPieces(Vector2 from, RectTransform target, int count, bool money, bool gold = false)
        {
            var end = LocalCenter(target);
            var size = PieceSize(target);
            var sprite = gold ? GoldBar : UiIcons.Get(money ? UiIcons.Gold : UiIcons.Score);
            var ink = gold ? Color.white : money ? CoinInk : ShellPalette.Accent;
            for (var n = 0; n < count && _count < MaxPieces; n++)
            {
                var i = _count++;
                _start[i] = from + UiFeel.Scatter(i, size * 1.4f);
                _end[i] = end;
                _control[i] = UiFeel.FlyControl(_start[i], end, n, count);
                _delay[i] = n * StaggerSeconds + (money ? 0f : StaggerSeconds * 0.5f);
                _money[i] = money;
                _live[i] = true;
                var piece = _pieces[i];
                piece.sizeDelta = new Vector2(size, size);
                piece.anchoredPosition = _start[i];
                piece.localScale = Vector3.zero;
                _images[i].sprite = sprite;
                _images[i].color = ink;
                piece.gameObject.SetActive(true);
            }
        }

        static Sprite _goldBar;

        /// <summary>The one Gold sign as a piece.</summary>
        static Sprite GoldBar
        {
            get
            {
                var texture = MapPackPictures.Gold;
                if (_goldBar == null && texture != null)
                {
                    _goldBar = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    _goldBar.hideFlags = HideFlags.HideAndDontSave;
                }

                return _goldBar;
            }
        }

        /// <summary>Where a piece aimed at <paramref name="slot"/> lands, in this layer's coordinates.</summary>
        internal Vector2 LandingPoint(RectTransform slot)
        {
            return slot != null ? LocalCenter(slot) : Vector2.zero;
        }

        Vector2 LocalCenter(RectTransform target)
        {
            if (_rect == null)
                _rect = (RectTransform)transform;
            var world = target.TransformPoint(target.rect.center);
            var local = (Vector2)_rect.InverseTransformPoint(world);
            // Pieces are anchored at the layer's centre.
            return local - _rect.rect.center;
        }

        float PieceSize(RectTransform target)
        {
            var height = target.rect.height;
            var ratio = _rect.lossyScale.y > 0.0001f ? target.lossyScale.y / _rect.lossyScale.y : 1f;
            return Mathf.Clamp(height * ratio * 0.85f, MinPieceSize, MaxPieceSize);
        }

        /// <summary>The slot (or its child <paramref name="child"/>) when it is on screen; else null.</summary>
        static RectTransform Target(RectTransform slot, string child)
        {
            if (slot == null || !slot.gameObject.activeInHierarchy)
                return null;
            if (!string.IsNullOrEmpty(child))
            {
                var inner = slot.Find(child) as RectTransform;
                if (inner != null && inner.gameObject.activeInHierarchy)
                    return inner;
            }

            return slot;
        }

        /// <summary>The first descendant of <paramref name="root"/> named <paramref name="name"/> (once per launch, never per frame).</summary>
        internal static RectTransform FindSlot(Transform root, string name)
        {
            if (root == null)
                return null;
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                if (child.name == name)
                    return child as RectTransform;
                var deeper = FindSlot(child, name);
                if (deeper != null)
                    return deeper;
            }

            return null;
        }

        void Build()
        {
            if (_built)
                return;

            _built = true;
            _rect = (RectTransform)transform;
            _rect.anchorMin = Vector2.zero;
            _rect.anchorMax = Vector2.one;
            _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
            for (var i = 0; i < MaxPieces; i++)
            {
                var item = new GameObject("Piece" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                ShellWidgets.Mark(item);
                var rect = (RectTransform)item.transform;
                rect.SetParent(_rect, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                var image = item.GetComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;
                _pieces[i] = rect;
                _images[i] = image;
                item.SetActive(false);
            }
        }
    }
}
