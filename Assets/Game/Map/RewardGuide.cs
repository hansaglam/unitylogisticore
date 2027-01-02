using LogistiCore.Localization;
using LogistiCore.UI;
using UnityEngine;

namespace LogistiCore.Map
{
    /// <summary>What the player learns to collect, in the order it comes.</summary>
    public enum RewardLesson
    {
        None = 0,
        Collect = 1,
        Daily = 2,
        Quest = 3
    }

    /// <summary>The button or the part of the screen the strip speaks of.</summary>
    public enum RewardPlace
    {
        None = 0,
        ArrivalButton = 1,
        CompanyTab = 2,
        DailyCard = 3,
        LoginClaim = 4,
        QuestList = 5,
        QuestClaim = 6
    }

    /// <summary>What the guide looks at: the screen, and what the server says waits.</summary>
    public struct RewardGuideFacts
    {
        public bool OnMap;
        public bool OnCompany;

        /// <summary>The arrival strip shows with a button that can be pressed.</summary>
        public bool Arrival;
        public bool Delivered;
        public bool Login;
        public bool Quest;

        /// <summary>The Daily screen is open.</summary>
        public bool DailyOpen;
        public bool LoginButton;
        public bool QuestButton;

        /// <summary>The first login reward has just been collected with the guide: a word about the quests below it.</summary>
        public bool Word;
        public bool KnowsCollect;
        public bool KnowsDaily;
        public bool KnowsQuest;
    }

    /// <summary>
    /// "Collect your reward" (owner, 2 Jan 2027: the player should get used to rewards and quests at the start). Three short
    /// lessons, each once: the pay of the first delivery, the first login reward, the first finished quest. A strip says one
    /// thing and a ring stands round the button; the player's own tap does it. Nothing opens while another panel is there,
    /// "Skip" ends a lesson for good, and a company that has collected such a reward before is not taught it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RewardGuide : GuideStrip
    {
        public const string ObjectName = "RewardGuide";

        /// <summary>A company past this level knows its way.</summary>
        public const int MaxLevel = 3;

        /// <summary>The screen has been clear this long before a lesson opens; the next step on the same screen comes sooner.</summary>
        internal const float CalmSeconds = 0.9f;
        internal const float NextSeconds = 0.3f;

        internal const int LessonCount = 3;
        const string SeenKey = "logisticore.rewardguide.v1.";

        static RewardGuide _open;
        static readonly int[] Seen = new int[LessonCount + 1];
        static float _calm;
        static bool _claimed;
        static bool _word;

        AppTabBar _bar;
        CompanyShell _company;
        RewardLesson _lesson;
        RewardPlace _place;
        int _copyFor = -1;
        string _culture = "";
        string _label = "";
        int _row;

        public static bool AnyOpen => _open != null && _open.gameObject.activeInHierarchy;

        /// <summary>It stands round the arrival strip's button, which stays on the screen for it.</summary>
        internal static bool OnArrival => AnyOpen && _open._place == RewardPlace.ArrivalButton;
        internal static RewardGuide Current => AnyOpen ? _open : null;
        public RewardLesson Lesson => _lesson;
        public RewardPlace Place => _place;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _open = null;
            _calm = 0f;
            _claimed = false;
            _word = false;
            System.Array.Clear(Seen, 0, Seen.Length);
        }

        public static bool Knows(RewardLesson lesson)
        {
            var i = (int)lesson;
            if (Seen[i] == 0)
                Seen[i] = PlayerPrefs.GetInt(SeenKey + i, 0) == 1 ? 1 : -1;
            return Seen[i] == 1;
        }

        internal static void Learn(RewardLesson lesson)
        {
            if (lesson == RewardLesson.None || Knows(lesson))
                return;
            Seen[(int)lesson] = 1;
            PlayerPrefs.SetInt(SeenKey + (int)lesson, 1);
            PlayerPrefs.Save();
        }

        /// <summary>A new company starts over (<see cref="AppTutorial.ResetSeen"/>).</summary>
        internal static void Forgotten()
        {
            for (var i = 1; i <= LessonCount; i++)
            {
                Seen[i] = -1;
                PlayerPrefs.DeleteKey(SeenKey + i);
            }

            _claimed = false;
            _word = false;
        }

        /// <summary>The lesson and the place for what the screen shows now; None when there is nothing to show. Pure.</summary>
        public static RewardPlace Next(in RewardGuideFacts f, out RewardLesson lesson)
        {
            lesson = RewardLesson.None;
            if (f.OnMap)
            {
                if (f.Arrival)
                {
                    // Another truck's arrival has the strip's place: no other lesson meanwhile.
                    if (f.Delivered || f.KnowsCollect)
                        return RewardPlace.None;
                    lesson = RewardLesson.Collect;
                    return RewardPlace.ArrivalButton;
                }

                // The login reward and the quests come after the first pay.
                if (!f.Delivered)
                    return RewardPlace.None;
                lesson = f.Login && !f.KnowsDaily ? RewardLesson.Daily : f.Quest && !f.KnowsQuest ? RewardLesson.Quest : RewardLesson.None;
                return lesson == RewardLesson.None ? RewardPlace.None : RewardPlace.CompanyTab;
            }

            if (!f.OnCompany)
                return RewardPlace.None;
            if (f.DailyOpen && f.Word)
            {
                lesson = RewardLesson.Daily;
                return RewardPlace.QuestList;
            }

            lesson = f.Login && !f.KnowsDaily ? RewardLesson.Daily : f.Quest && !f.KnowsQuest ? RewardLesson.Quest : RewardLesson.None;
            if (lesson == RewardLesson.None)
                return RewardPlace.None;
            if (!f.DailyOpen)
                return RewardPlace.DailyCard;
            if (lesson == RewardLesson.Daily ? f.LoginButton : f.QuestButton)
                return lesson == RewardLesson.Daily ? RewardPlace.LoginClaim : RewardPlace.QuestClaim;
            lesson = RewardLesson.None;
            return RewardPlace.None;
        }

        /// <summary>
        /// Every frame on the map and the Company screen (<see cref="AppMoments"/>). <paramref name="clear"/>: nothing else has
        /// the screen. Opens, moves and closes the guide.
        /// </summary>
        internal static void Tick(RectTransform root, AppTabBar bar, CompanyShell company, bool clear, float seconds)
        {
            Notice(company);
            var facts = clear ? Read(bar, company) : default;
            var place = clear ? Next(facts, out var lesson) : Nothing(out lesson);
            var open = Current;
            if (open != null)
            {
                if (place == RewardPlace.None || open._bar != bar)
                    open.Close();
                else
                {
                    open.FollowScreen();
                    open.Show(lesson, place);
                }

                return;
            }

            if (place == RewardPlace.None || root == null)
            {
                _calm = 0f;
                return;
            }

            _calm += seconds;
            if (_calm < (place == RewardPlace.ArrivalButton || place == RewardPlace.CompanyTab ? CalmSeconds : NextSeconds))
                return;
            _calm = 0f;
            Attach(root, bar, company).Show(lesson, place);
        }

        static RewardPlace Nothing(out RewardLesson lesson)
        {
            lesson = RewardLesson.None;
            return RewardPlace.None;
        }

        /// <summary>What the company has done by itself is not taught any more, and the claim that was just taught gets its last word.</summary>
        static void Notice(CompanyShell company)
        {
            if (MapCompanyStore.HasTrusted && MapCompanyStore.Economy.Level > MaxLevel)
            {
                for (var i = 1; i <= LessonCount; i++)
                    Learn((RewardLesson)i);
            }

            if (Delivered())
                Learn(RewardLesson.Collect);
            if (DailyWaiting.QuestKnown)
                Learn(RewardLesson.Quest);
            if (DailyWaiting.LoginKnown)
            {
                Learn(RewardLesson.Daily);
                _word |= _claimed;
                _claimed = false;
            }

            if (_word && (company == null || company.Daily == null || !company.Daily.IsOpen))
                _word = false;
        }

        static bool Delivered()
        {
            var done = MapRoadDeliveryStore.Current.Completed;
            return done != null && done.Length > 0;
        }

        static RewardGuideFacts Read(AppTabBar bar, CompanyShell company)
        {
            var strip = MapArrivalStrip.Shown;
            var facts = new RewardGuideFacts
            {
                OnMap = bar.Active == AppTab.WorldMap,
                OnCompany = bar.Active == AppTab.Company && company != null,
                Arrival = strip != null,
                Delivered = Delivered(),
                Login = DailyWaiting.Login,
                Quest = DailyWaiting.Quests > 0,
                Word = _word,
                KnowsCollect = Knows(RewardLesson.Collect),
                KnowsDaily = Knows(RewardLesson.Daily),
                KnowsQuest = Knows(RewardLesson.Quest)
            };
            if (!facts.OnCompany || company.Daily == null)
                return facts;
            facts.DailyOpen = company.Daily.IsOpen;
            facts.LoginButton = company.Daily.ClaimInteractable && DailyWaiting.Login;
            facts.QuestButton = QuestRow(company.Daily) >= 0;
            return facts;
        }

        static int QuestRow(DailyPanel daily)
        {
            for (var i = 0; i < daily.RowsShown; i++)
            {
                if (daily.RowInteractable(i))
                    return i;
            }

            return -1;
        }

        internal static RewardGuide Attach(RectTransform root, AppTabBar bar, CompanyShell company)
        {
            var found = root.Find(ObjectName);
            var guide = found != null ? found.GetComponent<RewardGuide>() : null;
            if (guide == null)
            {
                var item = new GameObject(ObjectName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
                item.transform.SetParent(root, false);
                guide = item.AddComponent<RewardGuide>();
            }

            guide._bar = bar;
            guide._company = company;
            guide._lesson = RewardLesson.None;
            guide._place = RewardPlace.None;
            guide._copyFor = -1;
            _open = guide;
            guide.gameObject.SetActive(true);
            guide.transform.SetAsLastSibling();
            guide.Apply(Screen.width, Screen.height, Screen.safeArea);
            return guide;
        }

        /// <summary>The strip's words, the lit part and the ring for this place (tests call it).</summary>
        internal void Show(RewardLesson lesson, RewardPlace place)
        {
            if (lesson != _lesson)
                AppAnalytics.Events.TutorialStep((int)lesson - 1, LessonCount, _bar.Active, false, AnalyticsEvents.RewardFlow);
            // The Daily screen came up over the guide when its card was tapped: the next place is on that screen.
            if (place != _place)
                transform.SetAsLastSibling();
            _lesson = lesson;
            _place = place;
            // The first claim taught here: once the server has it, the quests get their word.
            _claimed = place == RewardPlace.LoginClaim;
            Present();
            if (place == RewardPlace.QuestList)
                Light(true, QuestRows(), false, default, 0f);
            else
                Light(Part(), Ring());
        }

        /// <summary>The quest rows on the Daily screen, as one part.</summary>
        Rect QuestRows()
        {
            var daily = _company.Daily;
            var box = Box(daily.PanelRect);
            for (var i = 0; i < daily.RowsShown; i++)
            {
                var row = Box(daily.RowRect(i));
                box = i == 0 ? row : UnityEngine.Rect.MinMaxRect(Mathf.Min(box.xMin, row.xMin), Mathf.Min(box.yMin, row.yMin), Mathf.Max(box.xMax, row.xMax), Mathf.Max(box.yMax, row.yMax));
            }

            return box;
        }

        void LateUpdate()
        {
            // The screen was switched off with the guide on it (another tab): it is not there when the screen comes back.
            if (_open != this)
                gameObject.SetActive(false);
            else
                Breathe();
        }

        void OnDisable()
        {
            if (_open == this)
                _open = null;
        }

        void OnDestroy()
        {
            if (_open == this)
                _open = null;
        }

        internal void Close()
        {
            if (_open == this)
                _open = null;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- The lit part

        /// <summary>The part that keeps its taps.</summary>
        RectTransform Part()
        {
            if (_place == RewardPlace.ArrivalButton)
                return MapArrivalStrip.Shown != null ? MapArrivalStrip.Shown.CardRect : null;
            return Ring();
        }

        RectTransform Ring()
        {
            switch (_place)
            {
                case RewardPlace.ArrivalButton:
                    return MapArrivalStrip.Shown != null ? Rect(MapArrivalStrip.Shown.ActionButton) : null;
                case RewardPlace.CompanyTab:
                    return Rect(_bar.TabButton(AppTab.Company));
                case RewardPlace.DailyCard:
                    return Rect(_company.DailyButton);
                case RewardPlace.LoginClaim:
                    return Rect(_company.Daily.ClaimButton);
                case RewardPlace.QuestClaim:
                    _row = QuestRow(_company.Daily);
                    return _row >= 0 ? _company.Daily.RowButtonRect(_row) : null;
                default:
                    return null;
            }
        }

        // ---------------------------------------------------------------- Where the strip stands

        /// <summary>In the tab bar's place on the Company screen: above it the strip would lie across the company's figures.</summary>
        protected override bool InTabBar => _place != RewardPlace.ArrivalButton && _place != RewardPlace.CompanyTab;

        /// <summary>The arrival's card is a panel, the other parts are cards, rows and buttons.</summary>
        protected override float HoleRadius => _place == RewardPlace.ArrivalButton ? UiMetrics.RadiusPanel : base.HoleRadius;

        protected override float Floor => _place == RewardPlace.ArrivalButton && MapArrivalStrip.Shown != null ? Box(MapArrivalStrip.Shown.CardRect).yMax : 0f;

        protected override void Forget()
        {
            _copyFor = -1;
        }

        // ---------------------------------------------------------------- Taps

        protected override void Skip()
        {
            AppAnalytics.Events.TutorialSkip((int)_lesson - 1, LessonCount, false, AnalyticsEvents.RewardFlow);
            Learn(_lesson);
            _claimed = false;
            Close();
        }

        protected override void Go()
        {
            _word = false;
            Close();
        }

        // ---------------------------------------------------------------- Words

        void Present()
        {
            var culture = LocaleService.CurrentCulture;
            var name = culture != null ? culture.Name : "";
            var label = Word();
            var copy = (int)_lesson * 16 + (int)_place;
            if (copy == _copyFor && name == _culture && label == _label && _title.text.Length > 0)
                return;
            _copyFor = copy;
            _culture = name;
            _label = label;
            string title, body;
            var icon = UiIcons.Daily;
            switch (_place)
            {
                case RewardPlace.ArrivalButton:
                    title = OpsContent.RewardGuidePayTitle;
                    body = OpsContent.RewardGuidePayBody;
                    icon = UiIcons.Destination;
                    break;
                case RewardPlace.LoginClaim:
                    title = OpsContent.RewardGuideLoginTitle;
                    body = OpsContent.RewardGuideLoginBody;
                    break;
                case RewardPlace.QuestList:
                    title = OpsContent.RewardGuideQuestsTitle;
                    body = OpsContent.RewardGuideQuestsBody;
                    icon = UiIcons.Picked;
                    break;
                case RewardPlace.QuestClaim:
                    title = OpsContent.RewardGuideQuestTitle;
                    body = OpsContent.RewardGuideTapBody;
                    icon = UiIcons.Picked;
                    break;
                default:
                    title = _lesson == RewardLesson.Quest ? OpsContent.RewardGuideQuestTitle : OpsContent.RewardGuideDailyTitle;
                    body = _place == RewardPlace.CompanyTab ? OpsContent.RewardGuideOpenBody : OpsContent.RewardGuideTapBody;
                    icon = _lesson == RewardLesson.Quest ? UiIcons.Picked : UiIcons.Daily;
                    break;
            }

            Say(icon, title, OverlayWidgets.Format(Line(body), label), "", _place == RewardPlace.QuestList ? OpsContent.ResultContinue : null);
        }

        /// <summary>The name of the tab, card or button the strip speaks of, as the screen writes it.</summary>
        string Word()
        {
            switch (_place)
            {
                case RewardPlace.ArrivalButton:
                    return Line(OpsContent.ClaimCollect);
                case RewardPlace.CompanyTab:
                    return _bar.Label(AppTab.Company);
                case RewardPlace.DailyCard:
                    return Line(OpsContent.CompanyDaily);
                case RewardPlace.QuestClaim:
                    return Line(OpsContent.DailyClaim);
                default:
                    return "";
            }
        }
    }
}
