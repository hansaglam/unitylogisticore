using LogistiCore.Map;
using LogistiCore.UI;
using UnityEngine;
using UnityEngine.UI;

namespace LogistiCore.Facility
{
    /// <summary>
    /// The player's company name on the lit board of the warehouse (25 December, owner: "tabelada şirketin adı yazsın").
    /// The board itself is a picture without words; the name is drawn on it by a small canvas standing in the world, so trucks
    /// and trees pass in front of it like any other part of the wall. The name takes the largest letters that fit the board on
    /// one line; without a company the board carries the brand. The name is the server's (<see cref="MapCompanySetup.CompanyName"/>), the demo company's without a
    /// session. One comparison per frame; the text changes only with the name.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FacilityNameSign : MonoBehaviour
    {
        public const string ObjectName = "SignName";

        /// <summary>The brand as the board shows it before there is a company; the same in every language.</summary>
        internal const string Brand = "Logisti<color=#5CD6F5>Core</color>";

        /// <summary>Canvas units per metre of the board: the letters are as sharp as the closest zoom on a phone needs.</summary>
        const float UnitsPerMetre = 56f;

        [SerializeField] Vector2 board = new Vector2(6.6f, 1.65f);

        Text _text;
        string _shown;

        public Text Label => _text;

        /// <summary>The board's corners on a screen of the given size: bottom left, bottom right, top left, top right.</summary>
        internal void ScreenCorners(Camera camera, float width, float height, Vector2[] into)
        {
            for (var i = 0; i < 4; i++)
            {
                var corner = transform.TransformPoint(new Vector3(board.x * ((i & 1) - 0.5f), board.y * ((i >> 1) - 0.5f), 0f));
                into[i] = FacilityHud.Project(camera, corner, width, height);
            }
        }

        /// <summary>Whether a round mark covers part of the board, whose sides stand upright and whose edges slope across the screen.</summary>
        internal static bool Covers(Vector2[] board, Vector2 middle, float radius)
        {
            var left = Mathf.Min(board[0].x, board[1].x);
            var right = Mathf.Max(board[0].x, board[1].x);
            var from = Mathf.Max(left, middle.x - radius);
            var to = Mathf.Min(right, middle.x + radius);
            if (from >= to)
                return false;
            const int steps = 8;
            for (var i = 0; i <= steps; i++)
            {
                var x = Mathf.Lerp(from, to, i / (float)steps);
                var along = Mathf.InverseLerp(board[0].x, board[1].x, x);
                var half = Mathf.Sqrt(Mathf.Max(0f, radius * radius - (x - middle.x) * (x - middle.x)));
                if (middle.y + half > Mathf.Lerp(board[0].y, board[1].y, along) && middle.y - half < Mathf.Lerp(board[2].y, board[3].y, along))
                    return true;
            }

            return false;
        }

        internal void Configure(Vector2 boardSize)
        {
            board = boardSize;
        }

        void Start()
        {
            Sync();
        }

        void LateUpdate()
        {
            Sync();
        }

        /// <summary>Writes the name when it is another one than the board shows.</summary>
        internal void Sync()
        {
            var name = MapCompanySetup.CompanyName;
            if (string.IsNullOrEmpty(name) && MapTopHud.DemoCompany())
                name = MapDispatchDemo.CompanyName;
            Show(name);
        }

        internal void Show(string name)
        {
            name = name ?? "";
            if (_text == null)
                Build();
            if (ReferenceEquals(_shown, name) || _shown == name)
                return;
            _shown = name;
            // The brand is ours and carries colour; a player's name is shown as typed.
            _text.supportRichText = name.Length == 0;
            // Its spaces do not break: on one line even the longest name (20 letters) is larger than on two.
            _text.text = name.Length == 0 ? Brand : name.Trim().Replace(' ', '\u00A0');
        }

        void Build()
        {
            var item = new GameObject("Canvas", typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
            item.transform.SetParent(transform, false);
            item.transform.localScale = Vector3.one / UnitsPerMetre;
            var canvas = item.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)item.transform).sizeDelta = board * UnitsPerMetre;

            _text = UiGlass.Label(item.transform, "Name", UiType.ScreenTitle, 1f);
            var rect = _text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            // Inside the board's lit frame.
            rect.offsetMin = new Vector2(14f, 4f);
            rect.offsetMax = new Vector2(-14f, -4f);
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Truncate;
            _text.resizeTextForBestFit = true;
            _text.resizeTextMinSize = 17;
            _text.resizeTextMaxSize = 68;
            _text.raycastTarget = false;
        }
    }
}
