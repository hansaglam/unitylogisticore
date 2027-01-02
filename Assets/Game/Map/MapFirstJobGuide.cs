using System;
using LogistiCore.Facility;
using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Map
{
    /// <summary>The first job, in the order the player does it.</summary>
    public enum FirstJobStep
    {
        OpenJobs = 0,
        Pick = 1,
        Accept = 2,
        Depart = 3,
        Watch = 4,
        Reward = 5
    }

    /// <summary>What the guide looks at, copied from the screen and the reads the game already makes.</summary>
    public struct FirstJobFacts
    {
        public bool JobsOpen;

        /// <summary>A job that can still be taken (or is taken and not on the road) is open beside the list.</summary>
        public bool Chosen;
        public bool Accepted;

        /// <summary>A truck has left since the guide opened (or was on the road before).</summary>
        public bool OnRoad;

        /// <summary>The player has seen it drive.</summary>
        public bool Watched;
    }

    /// <summary>
    /// The first-run guide that is played (owner, 25 Dec): the player takes the first job with their own hands — opens
    /// Jobs, picks one, accepts it, sends the truck off, watches it on the map — while a strip says the next thing and a
    /// ring stands round it. The guide presses nothing and sends nothing: the step comes from what the screen and the
    /// server's reads say (<see cref="Next"/>), so closing the panel, a refusal or a restart only changes the step. Taps
    /// outside the lit part do nothing; "Skip" is always there. Without any job to take the short tour of the tabs
    /// (<see cref="AppTutorial"/>) opens instead; Settings always opens that tour.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapFirstJobGuide : GuideStrip
    {
        public const string ObjectName = "FirstJobGuide";
        public const int StepCount = 6;

        /// <summary>How long the open Jobs screen may stay without one job to take before the tour takes over.</summary>
        internal const float NoJobSeconds = 10f;

        static MapFirstJobGuide _open;

        MapCommandShell _shell;
        AppTabBar _bar;
        FirstJobStep _step;
        int _copyFor = -1;
        string _culture = "";
        string _label = "";
        bool _onRoad;
        bool _watched;
        bool _revealed;
        float _noJob;
        float _poll;
        MapCameraRig _rig;
        readonly Vector2[] _points = new Vector2[3];

        public static bool AnyOpen => _open != null && _open.gameObject.activeInHierarchy;
        public FirstJobStep Step => _step;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOpen()
        {
            _open = null;
        }

        /// <summary>The next thing to do. Pure.</summary>
        public static FirstJobStep Next(in FirstJobFacts f)
        {
            if (f.OnRoad)
                return f.Watched ? FirstJobStep.Reward : FirstJobStep.Watch;
            if (!f.JobsOpen)
                return FirstJobStep.OpenJobs;
            if (!f.Chosen)
                return FirstJobStep.Pick;
            return f.Accepted ? FirstJobStep.Depart : FirstJobStep.Accept;
        }

        /// <summary>Whether there is a job to learn with: one on offer or taken, a truck on the road, or a read still on its way.</summary>
        internal static bool CanTeach()
        {
            var jobs = MapDispatch.Jobs;
            return jobs.Status == MapJobsStatus.Loading || MapJobsContractsRead.InFlight || HasJob(jobs) || AnyOnRoad();
        }

        /// <summary>A company that has collected a delivery knows the way: a new phone does not teach it again.</summary>
        static bool Experienced()
        {
            var done = MapDispatch.Road.Completed;
            return done != null && done.Length > 0;
        }

        static bool HasJob(MapJobsSnapshot jobs)
        {
            if (jobs.Status != MapJobsStatus.Ready || jobs.Items == null)
                return false;
            for (var i = 0; i < jobs.Items.Length; i++)
            {
                if (Open(jobs.Items[i]))
                    return true;
            }

            return false;
        }

        static bool Open(MapJobsItem item)
        {
            return !item.Expired && (item.ContractStatus == MapJobContractStatus.Offered || item.ContractStatus == MapJobContractStatus.Accepted);
        }

        static bool AnyOnRoad()
        {
            return MapDispatch.TrucksOnRoad > 0;
        }

        /// <summary>Opens the guide over the map's screen; null when there is nothing to teach with.</summary>
        public static MapFirstJobGuide Open(RectTransform root, AppTabBar bar)
        {
            if (root == null || bar == null || AppTutorial.AnyOpen || Experienced() || !CanTeach())
                return null;
            var shell = MapCommandShell.Find(bar.gameObject.scene);
            if (shell == null || shell.Management == null)
                return null;
            var found = root.Find(ObjectName);
            var guide = found != null ? found.GetComponent<MapFirstJobGuide>() : null;
            if (guide == null)
            {
                var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
                item.transform.SetParent(root, false);
                guide = item.AddComponent<MapFirstJobGuide>();
            }

            guide.Begin(shell, bar);
            return guide;
        }

        void Begin(MapCommandShell shell, AppTabBar bar)
        {
            _shell = shell;
            _bar = bar;
            _open = this;
            _onRoad = false;
            _watched = false;
            _revealed = false;
            _left = 0f;
            _near = 0f;
            _noJob = 0f;
            _copyFor = -1;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            Apply(Screen.width, Screen.height, Screen.safeArea);
            Refresh();
            // Owner, 28 Dec: the first step shows the headquarters where the strip leaves the map free.
            if (_open == this && _step == FirstJobStep.OpenJobs)
                MapGuideFocus.ShowHeadquarters(gameObject.scene, _stripBox);
            AppAnalytics.Events.TutorialStep((int)_step, StepCount, TabOf(_step), false, AnalyticsEvents.FirstJobFlow);
        }

        void OnDisable()
        {
            // The Company tab was pressed: the last thing the guide asked for.
            if (_open == this && _step == FirstJobStep.Reward)
                Finish(false);
        }

        void OnDestroy()
        {
            if (_open == this)
                _open = null;
        }

        void LateUpdate()
        {
            if (_open != this || !Application.isPlaying)
                return;
            if (Screen.width != (int)_screen.x || Screen.height != (int)_screen.y || Screen.safeArea != _safe)
                Apply(Screen.width, Screen.height, Screen.safeArea);
            Refresh();
            if (_open != this)
                return;
            Breathe();
            _poll += Time.unscaledDeltaTime;
            if (_poll < 0.25f)
                return;
            _poll = 0f;
            LeaveJobs(0.25f);
            ShowTruck(0.25f);
            WatchForJobs(0.25f);
        }

        /// <summary>Nothing to take for a while: the tour of the tabs instead of a guide that waits.</summary>
        internal void WatchForJobs(float seconds)
        {
            // The deliveries were read after the guide had opened.
            if ((_step == FirstJobStep.OpenJobs || _step == FirstJobStep.Pick) && Experienced())
            {
                AppTutorial.MarkSeen();
                Close();
                return;
            }

            if (_step != FirstJobStep.Pick || HasJob(MapDispatch.Jobs))
            {
                _noJob = 0f;
                return;
            }

            _noJob += seconds;
            if (_noJob < NoJobSeconds)
                return;
            var root = (RectTransform)transform.parent;
            Close();
            if (_shell != null)
                _shell.CloseContext();
            var tour = AppTutorial.Attach(root);
            if (tour != null)
                tour.Open();
        }

        FirstJobFacts Facts()
        {
            _onRoad |= AnyOnRoad();
            var open = _shell != null && _shell.ActiveModule == MapModule.Jobs;
            var view = open ? _shell.Management.Jobs : null;
            var facts = new FirstJobFacts { JobsOpen = open, OnRoad = _onRoad, Watched = _watched };
            if (view != null && view.BoardOpen)
            {
                // The trucks' screen always has a job on the desk: the player's own tap on a postcard is the choice.
                if (view.Board.JobId.Length > 0 && MapDispatch.Jobs.TryGet(view.Board.JobId, out var shown) && Open(shown))
                {
                    facts.Accepted = shown.ContractStatus == MapJobContractStatus.Accepted;
                    facts.Chosen = view.Board.Picked || facts.Accepted;
                }

                return facts;
            }

            if (view != null && view.DetailVisible && MapDispatch.Jobs.TryGet(view.SelectedId, out var item) && Open(item))
            {
                facts.Chosen = true;
                facts.Accepted = item.ContractStatus == MapJobContractStatus.Accepted;
            }

            return facts;
        }

        /// <summary>The step, its words and the lit part for what the screen shows now (tests call it).</summary>
        internal void Refresh()
        {
            // The jobs are being read again: the screen stays as it is, and so does the step.
            if (_copyFor >= 0 && OnBoard && _shell.Management.Jobs.Board != null && _shell.Management.Jobs.Board.Stays)
                return;
            var step = Next(Facts());
            if (step != _step && _copyFor >= 0)
                AppAnalytics.Events.TutorialStep((int)step, StepCount, TabOf(step), false, AnalyticsEvents.FirstJobFlow);
            _step = step;
            if (step != FirstJobStep.Watch)
                WatchTruck(string.Empty);
            // 2 Jan 2027: a truck that has arrived is not "on the road" any more. This guide is done; the next one
            // (RewardGuide) shows where the reward is collected.
            if ((step == FirstJobStep.Reward && _bar.Active != AppTab.WorldMap)
                || ((step == FirstJobStep.Watch || step == FirstJobStep.Reward) && OnMap && MapDeliveryClaim.Count > 0))
            {
                Finish(false);
                return;
            }

            // A list row is as wide as its panel: the ring lies on the row's own edge.
            Light(Part(), Button(), _step == FirstJobStep.Pick ? 0f : RingGrow);
            Present();
        }

        /// <summary>The tab an analytics step belongs to.</summary>
        static AppTab TabOf(FirstJobStep step)
        {
            return step == FirstJobStep.Watch ? AppTab.WorldMap : step == FirstJobStep.Reward ? AppTab.Company : AppTab.Contracts;
        }

        bool OnMap => _shell != null && !_shell.ManagementOpen;

        /// <summary>The tab the step points at; None when it points into the Jobs screen or at nothing.</summary>
        AppTab PointedTab()
        {
            switch (_step)
            {
                case FirstJobStep.OpenJobs:
                    return AppTab.Contracts;
                case FirstJobStep.Watch:
                    return OnMap ? AppTab.None : AppTab.WorldMap;
                case FirstJobStep.Reward:
                    return AppTab.Company;
                default:
                    return AppTab.None;
            }
        }

        /// <summary>What stays lit and takes taps: a tab, or the whole Jobs screen. Null: everything (the map is watched).</summary>
        RectTransform Part()
        {
            var tab = PointedTab();
            if (tab != AppTab.None)
                return Rect(_bar.TabButton(tab));
            return _step == FirstJobStep.Watch ? null : _shell.Management.PanelRect;
        }

        /// <summary>What the ring stands round.</summary>
        RectTransform Button()
        {
            var tab = PointedTab();
            if (tab != AppTab.None)
                return Rect(_bar.TabButton(tab));
            var view = _shell != null && _shell.Management != null ? _shell.Management.Jobs : null;
            if (view == null)
                return null;
            if (view.BoardOpen)
                return _step == FirstJobStep.Pick ? Rect(view.Board.JobRect(0)) : Rect(view.Board.DepartButton);
            switch (_step)
            {
                case FirstJobStep.Pick:
                    return view.ActiveRowCount > 0 ? view.RowRect(0) : null;
                case FirstJobStep.Accept:
                    return view.AcceptInteractable ? Rect(view.AcceptButton) : null;
                case FirstJobStep.Depart:
                    return view.RouteCard != null && view.RouteCard.DepartInteractable ? Rect(view.RouteCard.DepartButton) : null;
                default:
                    return null;
            }
        }

        /// <summary>How long the Jobs screen still shows the job that left, before the map takes over.</summary>
        internal const float LeaveSeconds = 1.2f;

        float _left;

        /// <summary>
        /// First minutes (31 Dec): the player's first truck drove away under the Jobs screen. Once it is on the road the
        /// screen closes by itself, one time, and the map shows it; a player who opens it again keeps it.
        /// </summary>
        internal void LeaveJobs(float seconds)
        {
            if (_left < 0f || _step != FirstJobStep.Watch || _shell == null)
                return;
            if (OnMap)
            {
                _left = -1f;
                return;
            }

            if (_shell.ActiveModule != MapModule.Jobs)
                return;
            _left += seconds;
            if (_left < LeaveSeconds)
                return;
            _left = -1f;
            _shell.CloseContext();
        }

        /// <summary>How long the camera stays by the truck before it shows where the truck goes.</summary>
        internal const float NearSeconds = 3f;

        /// <summary>What shows on each side of the truck then, as a share of the country's width.</summary>
        const float NearShare = 0.045f;

        float _near;
        float _nearAt;

        /// <summary>
        /// The first trip, once, when the player looks at the map (31 Dec: from the country's view the truck was a dot):
        /// the camera goes to the truck as it leaves, then back until the whole trip shows. A player who moves the map
        /// keeps their own view.
        /// </summary>
        void ShowTruck(float seconds)
        {
            if (_revealed || _step != FirstJobStep.Watch || !OnMap)
                return;
            var layer = MapRouteLayer.Current;
            var items = MapDispatch.Road.Items;
            if (layer == null || items == null)
                return;
            for (var i = 0; i < items.Length; i++)
            {
                if (items[i].Lifecycle != MapRoadLifecycle.Active || !layer.TryVehicle(items[i].DeliveryId, out var vehicle))
                    continue;
                if (_rig == null)
                    _rig = FindAnyObjectByType<MapCameraRig>();
                if (_rig == null)
                    return;
                var edge = 40f * _point;
                MapPlayArea.Chrome(_screen.x, _screen.y, _safe, _point, out var top, out _);
                var low = Box(_strip).yMax + edge;
                var window = UnityEngine.Rect.MinMaxRect(_safe.xMin + edge, low, _safe.xMax - edge, Mathf.Max(low + 1f, top.yMin - edge));
                WatchTruck(items[i].DeliveryId);
                if (_near <= 0f)
                {
                    MapFrames.Turkey(out var min, out var max);
                    var around = Vector2.one * ((max.x - min.x) * NearShare);
                    _points[0] = vehicle - around;
                    _points[1] = vehicle + around;
                    _rig.FramePoints(_points, 2, window, true);
                    _near = seconds;
                    _nearAt = Time.unscaledTime;
                    return;
                }

                _near += seconds;
                if (_near < NearSeconds)
                    return;
                _revealed = true;
                if (_rig.LastPlayerMove > _nearAt)
                    return;
                _points[0] = vehicle;
                var count = 1;
                if (MapCities.TryGet(items[i].OriginCityId, out var origin))
                    _points[count++] = MapProjection.Project(origin.Latitude, origin.Longitude);
                if (MapCities.TryGet(items[i].DestinationCityId, out var city))
                    _points[count++] = MapProjection.Project(city.Latitude, city.Longitude);
                _rig.FramePoints(_points, count, window, true);
                return;
            }
        }

        /// <summary>City names step aside for this truck while the guide shows it; empty: for none.</summary>
        static void WatchTruck(string deliveryId)
        {
            var layer = MapRouteLayer.Current;
            if (layer != null)
                layer.Watched = deliveryId ?? string.Empty;
        }

        // ---------------------------------------------------------------- The end

        protected override void Skip()
        {
            AppAnalytics.Events.TutorialSkip((int)_step, StepCount, false, AnalyticsEvents.FirstJobFlow);
            Finish(true);
        }

        /// <summary>"Continue" on the map: the truck was seen.</summary>
        protected override void Go()
        {
            _watched = true;
            Refresh();
        }

        void Finish(bool skipped)
        {
            if (_open != this)
                return;
            if (!skipped)
                AppAnalytics.Events.TutorialComplete(StepCount, false, AnalyticsEvents.FirstJobFlow);
            AppTutorial.MarkSeen();
            Close();
        }

        void Close()
        {
            _open = null;
            WatchTruck(string.Empty);
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- Words

        /// <summary>The Jobs screen that starts from the trucks is open.</summary>
        bool OnBoard => _shell != null && _shell.Management != null && _shell.Management.Jobs != null && _shell.Management.Jobs.BoardOpen;

        /// <summary>There the job is taken and sent off with one tap, so the guide has one step fewer.</summary>
        static bool OneTap => (MapJobsBoard.Possible() || MapJobsBoard.Coming()) && !MapJobsView.BoardOff;

        /// <summary>The number the step shows: with one tap, "accept" and "depart" are the same step. Pure.</summary>
        internal static int Number(FirstJobStep step, bool oneTap)
        {
            return (int)step + (oneTap && step >= FirstJobStep.Depart ? 0 : 1);
        }

        void Present()
        {
            var watching = _step == FirstJobStep.Watch && OnMap;
            var tab = PointedTab();
            var label = tab != AppTab.None ? _bar.Label(tab)
                : _step != FirstJobStep.Accept && _step != FirstJobStep.Depart ? ""
                // While the truck is being sent the button says "Sending…": the strip keeps naming the button that was tapped.
                : OnBoard ? (MapJobsDeparture.Busy || MapDispatch.Busy) && _label.Length > 0 ? _label : _shell.Management.Jobs.Board.DepartText
                : _step == FirstJobStep.Accept ? _shell.Management.Jobs.AcceptText
                : Line(OpsContent.RouteDepart);
            var copy = (int)_step * 2 + (watching ? 1 : 0);
            var culture = LocaleService.CurrentCode;
            if (copy == _copyFor && culture == _culture && label == _label && _title.text.Length > 0)
                return;
            _copyFor = copy;
            _culture = culture;
            _label = label;
            Keys(_step, watching, out var titleKey, out var bodyKey, out var icon);
            if (_step == FirstJobStep.Pick && OnBoard)
                bodyKey = OpsContent.FirstJobPickCardBody;
            var hq = MapCities.TryGet(MapCityStore.HeadquartersOrFallback, out var city) ? MapCities.Name(city, culture) : "";
            Say(icon, titleKey, OverlayWidgets.Format(Line(bodyKey), label, hq),
                OverlayWidgets.Format(Line(OpsContent.TutorialStep), Number(_step, OneTap).ToString(LocaleService.CurrentCulture), (OneTap ? StepCount - 1 : StepCount).ToString(LocaleService.CurrentCulture)),
                watching ? OpsContent.ResultContinue : null);
        }

        /// <summary>In the tab bar's place while the Jobs screen is used: its list and buttons stay free.</summary>
        protected override bool InTabBar => _step == FirstJobStep.Pick || _step == FirstJobStep.Accept || _step == FirstJobStep.Depart;

        protected override void Forget()
        {
            _copyFor = -1;
        }

        internal static void Keys(FirstJobStep step, bool watching, out string title, out string body, out string icon)
        {
            switch (step)
            {
                case FirstJobStep.OpenJobs:
                    title = OpsContent.FirstJobOpenTitle;
                    body = OpsContent.FirstJobOpenBody;
                    icon = UiIcons.Contracts;
                    return;
                case FirstJobStep.Pick:
                    title = OpsContent.FirstJobPickTitle;
                    body = OpsContent.FirstJobPickBody;
                    icon = UiIcons.Contracts;
                    return;
                case FirstJobStep.Accept:
                    title = OpsContent.FirstJobAcceptTitle;
                    body = OpsContent.FirstJobAcceptBody;
                    icon = UiIcons.Map;
                    return;
                case FirstJobStep.Depart:
                    title = OpsContent.FirstJobDepartTitle;
                    body = OpsContent.FirstJobDepartBody;
                    icon = UiIcons.Truck;
                    return;
                case FirstJobStep.Watch:
                    title = OpsContent.FirstJobWatchTitle;
                    body = watching ? OpsContent.FirstJobWatchBody : OpsContent.FirstJobRoadBody;
                    icon = UiIcons.Truck;
                    return;
                default:
                    title = OpsContent.FirstJobRewardTitle;
                    body = OpsContent.FirstJobRewardBody;
                    icon = UiIcons.Daily;
                    return;
            }
        }
    }
}
