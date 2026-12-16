using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>顶部共用参数框和搜索框，下方按注册顺序排列指令按钮。</summary>
internal sealed class GMPanelView : IDisposable
{
    private readonly Font _font;
    private readonly GameObject _overlay;
    private readonly InputField _arguments;
    private readonly InputField _search;
    private readonly ScrollRect _scroll;
    private readonly GameObject[] _buttons = new GameObject[GMCommand.All.Length];
    private readonly Text _result;
    private GMCommand _singleMatch;

    public GMPanelView(GameObject root, Action<GMCommand, string> execute)
    {
        _font = Font.CreateDynamicFontFromOSFont(new[]
        {
            "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "SimHei", "Arial"
        }, 20);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        root.AddComponent<GraphicRaycaster>();

        _overlay = new GameObject("GM", typeof(RectTransform), typeof(Image));
        Stretch(_overlay, root.transform);
        _overlay.GetComponent<Image>().color = new Color32(35, 35, 35, 100);

        _arguments = MakeInput("Arguments", 0, 0.72f, 16, 4);
        _search = MakeInput("Search", 0.72f, 1, 4, 16);
        ((Text)_search.placeholder).text = "搜索指令";

        var viewport = Stretch(new GameObject("Viewport", typeof(RectTransform)), _overlay.transform);
        viewport.offsetMin = new Vector2(16, 16);
        viewport.offsetMax = new Vector2(-16, -72);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Stretch(new GameObject("Commands", typeof(RectTransform)), viewport);
        content.anchorMin = content.pivot = Vector2.up;
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(136, 64);
        grid.spacing = new Vector2(8, 8);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _scroll = _overlay.AddComponent<ScrollRect>();
        _scroll.viewport = viewport;
        _scroll.content = content;
        _scroll.horizontal = false;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 40;

        for (int i = 0; i < _buttons.Length; i++)
        {
            var command = GMCommand.All[i];
            var button = DefaultControls.CreateButton(default);
            button.name = command.Alias;
            button.transform.SetParent(content, false);
            var label = button.GetComponentInChildren<Text>();
            label.font = _font;
            label.fontSize = 20;
            label.color = Color.black;
            label.text = command.Name;
            button.GetComponent<Button>().onClick.AddListener(() => execute(command, _arguments.text));
            _buttons[i] = button;
        }

        _result = DefaultControls.CreateText(default).GetComponent<Text>();
        _result.name = "Result";
        var resultRect = Stretch(_result.gameObject, _overlay.transform);
        resultRect.anchorMax = Vector2.right;
        resultRect.offsetMin = new Vector2(16, 110);
        resultRect.offsetMax = new Vector2(-16, 166);
        _result.font = _font;
        _result.fontSize = 18;
        _result.alignment = TextAnchor.MiddleCenter;
        _result.raycastTarget = false;
        _result.supportRichText = false;
        _result.gameObject.AddComponent<Shadow>();

        _search.onValueChanged.AddListener(Filter);
        _arguments.onEndEdit.AddListener(value =>
        {
            // 共用输入框只能在指令唯一时用回车执行，避免误触其他指令。
            if (_singleMatch != null && !_arguments.wasCanceled &&
                (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                execute(_singleMatch, value);
        });
    }

    public void Show()
    {
        _overlay.SetActive(true);
        _search.SetTextWithoutNotify(string.Empty);
        Filter(string.Empty);
        _arguments.ActivateInputField();
    }

    public void Hide()
    {
        if (_overlay != null)
            _overlay.SetActive(false);
    }

    public void ShowResult(GMCommand.Result result)
    {
        _result.text = result.Message;
        _result.color = result.Success ? Color.white : new Color(1f, 0.83f, 0.48f);
        _result.CrossFadeAlpha(1, 0, true);
        _result.CrossFadeAlpha(0, 4, true);
    }

    private void Filter(string query)
    {
        query = query.Trim();
        int count = 0;
        _singleMatch = null;
        for (int i = 0; i < _buttons.Length; i++)
        {
            var command = GMCommand.All[i];
            bool match = command.Matches(query);
            _buttons[i].SetActive(match);
            if (match)
                _singleMatch = ++count == 1 ? command : null;
        }

        ((Text)_arguments.placeholder).text = _singleMatch == null
            ? "输入参数，多个参数用逗号分隔"
            : $"{_singleMatch.Parameters}    例如 {_singleMatch.Example}";
        _result.text = count == 0 ? "没有匹配的指令" : string.Empty;
        _result.color = Color.white;
        _result.CrossFadeAlpha(1, 0, true);
        _scroll.StopMovement();
        _scroll.content.anchoredPosition = Vector2.zero;
    }

    private InputField MakeInput(string name, float left, float right, int leftInset, int rightInset)
    {
        var input = DefaultControls.CreateInputField(default).GetComponent<InputField>();
        input.name = name;
        var rect = Stretch(input.gameObject, _overlay.transform);
        rect.anchorMin = new Vector2(left, 1);
        rect.anchorMax = new Vector2(right, 1);
        rect.offsetMin = new Vector2(leftInset, -64);
        rect.offsetMax = new Vector2(-rightInset, -16);
        input.characterLimit = 128;
        foreach (var text in input.GetComponentsInChildren<Text>(true))
        {
            text.font = _font;
            text.fontStyle = FontStyle.Normal;
            text.fontSize = 19;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = text == input.textComponent ? Color.black : Color.gray;
        }
        return input;
    }

    private static RectTransform Stretch(GameObject child, Transform parent)
    {
        var rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public void Dispose()
    {
        if (_font != null)
            UnityEngine.Object.Destroy(_font);
    }
}
