using UnityEngine;
using UnityEngine.UI;

internal sealed class MatrixMenu
{
    internal const int Space = -1, View = -2, Look = -3, Reset = -4;
    internal const int Diagnostics = 3, Rows = 7;
    internal static readonly int[,] Pages =
    {
        { Space, View, Look, 0, 3, 10, 11 },
        { 1, 2, 6, 7, 8, 9, 12 },
        { 4, 5, 13, 14, 15, 16, Reset }
    };
    private static readonly string[] Titles = { "РЕЖИМ", "ПОТОКИ", "СИСТЕМА", "ДАННЫЕ" };
    private static readonly Color Mint = new Color32(101, 255, 166, 255);
    private static readonly Color White = new Color32(223, 255, 238, 255);
    private static readonly Color Muted = new Color32(143, 191, 170, 255);
    private static readonly Color Dark = new Color32(4, 17, 15, 248);
    private static readonly Color Line = new Color32(30, 70, 56, 255);
    private readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    private readonly RectTransform root, panel, hint;
    private readonly Text status, footer;
    private readonly Text[] tabs = new Text[4], labels = new Text[Rows], values = new Text[Rows];
    private readonly Image[] markers = new Image[4], cards = new Image[Rows], bars = new Image[Rows];
    private readonly Image selection;

    internal MatrixMenu(Transform parent, Camera camera)
    {
        var canvas = new GameObject("Matrix console", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = camera;
        canvas.sortingOrder = 20;
        root = (RectTransform)canvas.transform;
        root.SetParent(parent, false);
        root.sizeDelta = new Vector2(1360, 1000);
        root.localScale = Vector3.one * .00068f;
        panel = Box(root, 0, 0, 1360, 1000, Dark).rectTransform;
        Box(panel, 0, 0, 1360, 4, Mint);
        for (var i = 0; i < 4; i++)
        {
            var height = i % 2 == 0 ? 44 : 27;
            Box(panel, 48 + i * 14, 37 + i * 5, 8, height, Mint);
            Box(panel, 48 + i * 14, 43 + height + i * 5, 8, 7, White);
        }
        Label(panel, 127, 22, 415, 86, 51, "MATRIX MR", White, true);
        status = Label(panel, 540, 27, 766, 78, 35, "", Mint, false, true);
        Box(panel, 44, 197, 1272, 2, Line);
        for (var i = 0; i < tabs.Length; i++)
        {
            var x = 44 + i * 318;
            tabs[i] = Label(panel, x, 120, 310, 72, 32, $"0{i + 1}   {Titles[i]}", Muted, true);
            markers[i] = Box(panel, x, 194, 273, 6, Mint);
        }
        for (var i = 0; i < Rows; i++)
        {
            var y = 225 + i * 91;
            cards[i] = Box(panel, 44, y, 1272, 82, Line);
            labels[i] = Label(panel, 78, y, 592, 82, 39, "", White);
            values[i] = Label(panel, 675, y, 605, 82, 39, "", Mint, true, true);
            var track = Box(panel, 688, y + 37, 365, 9, Line);
            bars[i] = Box(track.rectTransform, 0, 0, 365, 9, Mint);
        }
        selection = Box(panel, 44, 225, 7, 82, Mint);
        Box(panel, 44, 880, 1272, 2, Line);
        footer = Label(panel, 50, 889, 1260, 53, 30, "", White);
        Label(panel, 50, 939, 1260, 46, 28, "B   раздел       X   закрыть       R3   MR / VR       Y   обычный вид", Muted);
        hint = Box(root, 82, 769, 1196, 112, Dark).rectTransform;
        Box(hint, 0, 0, 6, 112, Mint);
        Label(hint, 37, 0, 1140, 112, 36, "A   Neo Vision      X   меню      R3   VR-зал      Y   обычный вид", Mint, true);
        Hide();
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static Image Box(Transform parent, int x, int y, int w, int h, Color color)
    {
        var image = Rect(parent, "Panel", x, y, w, h).gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.color = color;
        return image;
    }

    private Text Label(Transform parent, int x, int y, int w, int h, int size, string text, Color color,
        bool bold = false, bool right = false)
    {
        var label = Rect(parent, "Label", x, y, w, h).gameObject.AddComponent<Text>();
        label.raycastTarget = false;
        label.font = font;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 23;
        label.resizeTextMaxSize = size;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.color = color;
        label.text = text;
        return label;
    }

    internal void Hide() => root.gameObject.SetActive(false);

    internal void Show(Transform head, bool intro)
    {
        var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
        if (forward == Vector3.zero) forward = Vector3.forward;
        root.SetPositionAndRotation(head.position + forward * 1.17f - Vector3.up * .05f, Quaternion.LookRotation(forward));
        panel.gameObject.SetActive(!intro);
        hint.gameObject.SetActive(intro);
        root.gameObject.SetActive(true);
    }

    internal void Header(int page, int selected, string title, string help)
    {
        status.text = title;
        footer.text = help;
        for (var i = 0; i < tabs.Length; i++)
        {
            tabs[i].color = page == i ? Mint : Muted;
            markers[i].enabled = page == i;
        }
        selection.enabled = page != Diagnostics;
        selection.rectTransform.anchoredPosition = new Vector2(44, -225 - selected * 91);
        for (var i = 0; i < Rows; i++)
        {
            var focus = page != Diagnostics && selected == i;
            cards[i].color = focus ? new Color32(10, 67, 45, 255) : new Color32(10, 32, 27, 255);
            labels[i].color = focus ? Mint : White;
            values[i].color = focus ? White : Mint;
        }
    }

    internal void Row(int row, string label, string value, float bar = -1, Color? color = null)
    {
        labels[row].text = label;
        values[row].text = value;
        var fill = bars[row];
        fill.transform.parent.gameObject.SetActive(bar >= 0);
        if (bar < 0) return;
        fill.rectTransform.sizeDelta = new Vector2(365 * bar, 9);
        fill.color = color ?? Mint;
    }
}
