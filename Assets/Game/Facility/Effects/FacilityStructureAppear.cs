using UnityEngine;

namespace LogistiCore.Facility
{
    /// <summary>
    /// Where a finished structure's appear effect puts its particles: a dust ring around the site and a flash with a few
    /// sparkles over it. <see cref="FacilityEffects"/> implements it with its shared dust and glow systems.
    /// </summary>
    internal interface IFacilityAppearBursts
    {
        /// <summary>A puff of dust from the edges of a footprint centred on <paramref name="center"/> (ground).</summary>
        void AppearDust(Vector3 center, Vector2 halfSize);

        /// <summary>A short flash and sparkles at <paramref name="top"/>, about <paramref name="size"/> metres across.</summary>
        void AppearFlash(Vector3 top, float size);
    }

    /// <summary>
    /// The appear effect's timing and shape, as pure functions of the seconds since the structure was claimed:
    /// <list type="bullet">
    /// <item>The scaffold sinks into the ground and flattens (<see cref="SiteSink"/>) and is gone after
    /// <see cref="SiteDropSeconds"/>.</item>
    /// <item>From <see cref="RiseStart"/> the building rises from the ground over <see cref="RiseSeconds"/>: its height
    /// eases out past full height by about 6 % and settles back (<see cref="ModelHeight"/>), while it widens from
    /// <see cref="StartWidth"/> (<see cref="ModelWidth"/>).</item>
    /// <item>Dust puffs out as it starts to rise (<see cref="DustAt"/>); the flash and sparkles come at the top of the
    /// overshoot (<see cref="FlashAt"/>).</item>
    /// </list>
    /// </summary>
    public static class FacilityAppearCurves
    {
        public const float SiteDropSeconds = 0.35f;
        public const float RiseStart = 0.1f;
        public const float RiseSeconds = 0.65f;
        public const float Duration = RiseStart + RiseSeconds;

        /// <summary>Back-ease constant: 1.3 gives an overshoot of about 6 % of the height.</summary>
        public const float Overshoot = 1.3f;

        /// <summary>The smallest height scale, so a just-started building never collapses to a flat (degenerate) mesh.</summary>
        public const float MinScale = 0.02f;

        /// <summary>Width (x and z scale) the building starts rising at.</summary>
        public const float StartWidth = 0.94f;

        /// <summary>How deep the scaffold sinks while it flattens, as a share of its height.</summary>
        public const float SiteSinkDepth = 0.6f;

        /// <summary>When the dust puffs out: as the building leaves the ground.</summary>
        public const float DustAt = RiseStart;

        /// <summary>Rise progress (0..1) at which the back-ease peaks: 1 − 2c / (3 (c + 1)).</summary>
        public static float PeakProgress => 1f - 2f * Overshoot / (3f * (Overshoot + 1f));

        /// <summary>When the flash comes: at the top of the overshoot.</summary>
        public static float FlashAt => RiseStart + RiseSeconds * PeakProgress;

        /// <summary>The scaffold's sink 0..1 (0 standing, 1 gone): accelerating, so it drops away.</summary>
        public static float SiteSink(float seconds)
        {
            var p = Mathf.Clamp01(seconds / SiteDropSeconds);
            return p * p;
        }

        public static bool SiteGone(float seconds)
        {
            return seconds >= SiteDropSeconds;
        }

        /// <summary>The rise's progress 0..1.</summary>
        public static float RiseProgress(float seconds)
        {
            return Mathf.Clamp01((seconds - RiseStart) / RiseSeconds);
        }

        /// <summary>Back ease-out: 0 at 0, 1 at 1, above 1 in between near the end.</summary>
        public static float BackOut(float p)
        {
            var q = Mathf.Clamp01(p) - 1f;
            return 1f + (Overshoot + 1f) * q * q * q + Overshoot * q * q;
        }

        /// <summary>The building's height scale: <see cref="MinScale"/> before the rise, past 1 at the overshoot, exactly 1 at the end.</summary>
        public static float ModelHeight(float seconds)
        {
            if (seconds >= Duration)
                return 1f;
            return Mathf.Max(MinScale, BackOut(RiseProgress(seconds)));
        }

        /// <summary>The building's width scale: <see cref="StartWidth"/> widening to exactly 1 at the end.</summary>
        public static float ModelWidth(float seconds)
        {
            if (seconds >= Duration)
                return 1f;
            var p = RiseProgress(seconds);
            var eased = 1f - (1f - p) * (1f - p);
            return Mathf.Lerp(StartWidth, 1f, eased);
        }
    }

    /// <summary>
    /// The client-only "building appears" moment when a construction's completion is claimed (FacilityBuildMode starts it
    /// on the site → built swap of a structure it already shows, never for a structure that is already built when it is
    /// first read): the scaffold drops away, the building rises with a slight overshoot, dust puffs from its edges and a
    /// flash with sparkles marks the top (<see cref="FacilityAppearCurves"/>). Only transforms the build mode owns are
    /// scaled (the structure's model and site); nothing the yard, the trucks or the backend read changes.
    /// <para>
    /// A few fixed slots (<see cref="MaxPlaying"/>), no allocation after construction. The effects quality
    /// (<see cref="FacilityEffectsSettings"/>) is read on each start and every <see cref="SettingsPollSeconds"/> while
    /// something plays: on Low (<see cref="FacilityEffectsLevels.AppearAnimation"/>) nothing plays, the caller swaps at
    /// once, and a change to Low finishes whatever is playing.
    /// </para>
    /// </summary>
    public sealed class FacilityStructureAppear
    {
        public const int MaxPlaying = 4;
        public const float SettingsPollSeconds = 0.5f;

        struct Item
        {
            public bool Active;
            public Transform Model;
            public Transform Site;
            public Vector3 ModelScale;
            public Vector3 SitePosition;
            public Vector3 SiteScale;
            public float SiteHeight;
            public Vector3 Center;
            public Vector2 Half;
            public float Top;
            public float Seconds;
            public bool Dusted;
            public bool Flashed;
        }

        readonly Item[] _items = new Item[MaxPlaying];
        readonly FacilityEffectsSettings _settings;
        IFacilityAppearBursts _bursts;
        float _pollIn;
        int _playing;
        int _started;

        public FacilityStructureAppear(FacilityEffectsSettings settings)
        {
            _settings = settings ?? new FacilityEffectsSettings();
        }

        /// <summary>Where the dust and flash go; null plays the animation without particles.</summary>
        internal IFacilityAppearBursts Bursts
        {
            get => _bursts;
            set => _bursts = value;
        }

        /// <summary>How many structures are appearing now.</summary>
        public int PlayingCount => _playing;

        /// <summary>How many appear effects were started (tests).</summary>
        internal int StartedCount => _started;

        /// <summary>True when the current effects quality animates a structure's appearance.</summary>
        public bool Animates => FacilityEffectsLevels.AppearAnimation(_settings.Current);

        public bool IsPlaying(Transform model)
        {
            return model != null && IndexOf(model) >= 0;
        }

        /// <summary>
        /// Starts the appear effect on a structure that just became built: <paramref name="model"/> (inactive, the finished
        /// building) rises in place of <paramref name="site"/> (the active construction site). <paramref name="center"/> is
        /// the site's centre on the ground, <paramref name="halfSize"/> its half size (metres, x and z) and
        /// <paramref name="top"/> the height of the flash. Returns false when nothing plays (Low quality or no model): the
        /// caller then shows the built structure at once. Does not allocate.
        /// </summary>
        public bool Play(Transform model, Transform site, Vector3 center, Vector2 halfSize, float top)
        {
            if (model == null || !Animates)
                return false;

            var index = IndexOf(model);
            if (index >= 0)
                return true;

            index = FreeSlot();
            ref var item = ref _items[index];
            item.Active = true;
            item.Model = model;
            item.Site = site;
            item.ModelScale = model.localScale;
            item.SitePosition = site != null ? site.localPosition : Vector3.zero;
            item.SiteScale = site != null ? site.localScale : Vector3.one;
            item.SiteHeight = FacilityStructureModels.ScaffoldHeight;
            item.Center = center;
            item.Half = halfSize;
            item.Top = top;
            item.Seconds = 0f;
            item.Dusted = false;
            item.Flashed = false;
            _playing++;
            _started++;
            _pollIn = SettingsPollSeconds;

            if (!model.gameObject.activeSelf)
                model.gameObject.SetActive(true);
            if (site != null && !site.gameObject.activeSelf)
                site.gameObject.SetActive(true);
            Pose(ref item);
            return true;
        }

        /// <summary>Advances every playing effect. Negative, NaN and infinite steps are ignored. Does not allocate.</summary>
        public void Tick(float deltaSeconds)
        {
            if (_playing == 0 || !(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds))
                return;

            _pollIn -= deltaSeconds;
            if (_pollIn <= 0f)
            {
                _pollIn = SettingsPollSeconds;
                if (!Animates)
                {
                    FinishAll();
                    return;
                }
            }

            for (var i = 0; i < _items.Length; i++)
            {
                ref var item = ref _items[i];
                if (!item.Active)
                    continue;
                if (item.Model == null)
                {
                    // The structure was removed by a newer read.
                    Release(ref item);
                    continue;
                }

                item.Seconds += deltaSeconds;
                if (!item.Dusted && item.Seconds >= FacilityAppearCurves.DustAt)
                {
                    item.Dusted = true;
                    _bursts?.AppearDust(item.Center, item.Half);
                }

                if (!item.Flashed && item.Seconds >= FacilityAppearCurves.FlashAt)
                {
                    item.Flashed = true;
                    _bursts?.AppearFlash(item.Center + Vector3.up * item.Top, Mathf.Max(item.Half.x, item.Half.y) * 2f);
                }

                if (item.Seconds >= FacilityAppearCurves.Duration)
                {
                    End(ref item);
                    continue;
                }

                Pose(ref item);
            }
        }

        /// <summary>Ends the effect on <paramref name="model"/> at once (the built pose); false when it was not playing.</summary>
        public bool Finish(Transform model)
        {
            var index = model != null ? IndexOf(model) : -1;
            if (index < 0)
                return false;
            End(ref _items[index]);
            return true;
        }

        /// <summary>Ends every playing effect at once, in the built pose (quality switched to Low, build mode disabled).</summary>
        public void FinishAll()
        {
            for (var i = 0; i < _items.Length; i++)
            {
                if (_items[i].Active)
                    End(ref _items[i]);
            }
        }

        void Pose(ref Item item)
        {
            var t = item.Seconds;
            var width = FacilityAppearCurves.ModelWidth(t);
            var height = FacilityAppearCurves.ModelHeight(t);
            var s = item.ModelScale;
            item.Model.localScale = new Vector3(s.x * width, s.y * height, s.z * width);

            var site = item.Site;
            if (site == null)
                return;
            if (FacilityAppearCurves.SiteGone(t))
            {
                if (site.gameObject.activeSelf)
                {
                    RestoreSite(ref item);
                    site.gameObject.SetActive(false);
                }

                return;
            }

            var sink = FacilityAppearCurves.SiteSink(t);
            var scale = item.SiteScale;
            site.localScale = new Vector3(scale.x, scale.y * Mathf.Max(FacilityAppearCurves.MinScale, 1f - sink), scale.z);
            site.localPosition = item.SitePosition + Vector3.down * (sink * FacilityAppearCurves.SiteSinkDepth * item.SiteHeight);
        }

        void End(ref Item item)
        {
            if (item.Model != null)
            {
                item.Model.localScale = item.ModelScale;
                if (!item.Model.gameObject.activeSelf)
                    item.Model.gameObject.SetActive(true);
            }

            if (item.Site != null)
            {
                RestoreSite(ref item);
                if (item.Site.gameObject.activeSelf)
                    item.Site.gameObject.SetActive(false);
            }

            Release(ref item);
        }

        static void RestoreSite(ref Item item)
        {
            item.Site.localPosition = item.SitePosition;
            item.Site.localScale = item.SiteScale;
        }

        void Release(ref Item item)
        {
            item.Active = false;
            item.Model = null;
            item.Site = null;
            _playing--;
        }

        int IndexOf(Transform model)
        {
            for (var i = 0; i < _items.Length; i++)
            {
                if (_items[i].Active && _items[i].Model == model)
                    return i;
            }

            return -1;
        }

        /// <summary>A free slot; when all are busy the one furthest along ends first.</summary>
        int FreeSlot()
        {
            var oldest = 0;
            for (var i = 0; i < _items.Length; i++)
            {
                if (!_items[i].Active)
                    return i;
                if (_items[i].Seconds > _items[oldest].Seconds)
                    oldest = i;
            }

            End(ref _items[oldest]);
            return oldest;
        }
    }
}
