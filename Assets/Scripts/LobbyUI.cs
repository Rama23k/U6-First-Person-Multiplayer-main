
using System;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class LobbyUI : MonoBehaviour
{
    public event Action HostClicked;
    public event Action JoinClicked;
    public event Action StartClicked;
    public event Action LeaveClicked;
    public event Action QuitClicked;

    private VisualElement _root;
    public static bool OpenCoopNext;
    private Button _hostBtn;
    private Button _joinBtn;
    private Button _startBtn;
    private Button _leaveBtn;
    private Button _quitBtn;
    private Button _copyBtn;

    private TextField _joinCodeField;
    private Label _statusLabel;

    private string _hostCode = "";

    public string JoinCode =>
        _joinCodeField != null
            ? _joinCodeField.value.Trim()
            : "";

    private void Start()
    {
        VisualElement root =
            GetComponent<UIDocument>().rootVisualElement;

        _root = root;
        OOBViews.Bind(root,"play-btn",()=>ScreenTo("coop-screen"));
        OOBViews.Bind(root,"settings-btn",()=>{OOBViews.RefreshSettings(root); ScreenTo("settings-screen");});
        OOBViews.Bind(root,"info-btn",()=>ScreenTo("info-screen"));
        OOBViews.Bind(root,"coop-back",()=>ScreenTo("main-screen"));
        OOBViews.Bind(root,"settings-back",()=>{GameSettings.Save();ScreenTo("main-screen");});
        OOBViews.Bind(root,"info-back",()=>ScreenTo("main-screen"));
        OOBViews.Bind(root,"advanced-btn",()=>{OOBViews.Advanced(root);ScreenTo("advanced-screen");});
        OOBViews.Bind(root,"advanced-back",()=>{GameSettings.Save();ScreenTo("settings-screen");});
        OOBViews.SetupSettings(root);
        GameSettings.ApplyAll();
        ScreenTo(OpenCoopNext ? "coop-screen" : "main-screen"); OpenCoopNext=false;
        _hostBtn = root.Q<Button>("host-btn");
        _joinBtn = root.Q<Button>("join-btn");
        _startBtn = root.Q<Button>("start-btn");
        _leaveBtn = root.Q<Button>("leave-btn");
        _quitBtn = root.Q<Button>("quit-btn");
        _copyBtn = root.Q<Button>("copy-btn");

        _joinCodeField =
            root.Q<TextField>("join-code-field");

        _statusLabel =
            root.Q<Label>("status-label");

        if (_hostBtn != null)
            _hostBtn.clicked += OnHost;

        if (_joinBtn != null)
            _joinBtn.clicked += OnJoin;

        if (_startBtn != null)
            _startBtn.clicked += OnStart;

        if (_leaveBtn != null)
            _leaveBtn.clicked += OnLeave;

        if (_quitBtn != null)
            _quitBtn.clicked += OnQuit;

        if (_copyBtn != null)
            _copyBtn.clicked += CopyCode;

        SetIdle();
    }

    private void ScreenTo(string screen) { foreach (string name in new[]{"main-screen","coop-screen","settings-screen","info-screen","advanced-screen"}) OOBViews.Show(_root.Q(name),name==screen); }

    private void OnDestroy()
    {
        if (_hostBtn != null)
            _hostBtn.clicked -= OnHost;

        if (_joinBtn != null)
            _joinBtn.clicked -= OnJoin;

        if (_startBtn != null)
            _startBtn.clicked -= OnStart;

        if (_leaveBtn != null)
            _leaveBtn.clicked -= OnLeave;

        if (_quitBtn != null)
            _quitBtn.clicked -= OnQuit;

        if (_copyBtn != null)
            _copyBtn.clicked -= CopyCode;
    }

    private void OnHost()
    {
        OOBMenuAudio.Click();
        HostClicked?.Invoke();
    }

    private void OnJoin()
    {
        OOBMenuAudio.Click();
        JoinClicked?.Invoke();
    }

    private void OnStart()
    {
        OOBMenuAudio.Click();
        StartClicked?.Invoke();
    }

    private void OnLeave()
    {
        OOBMenuAudio.Click();
        LeaveClicked?.Invoke();
    }

    private void OnQuit()
    {
        OOBMenuAudio.Click();
        QuitClicked?.Invoke();
    }

    private void CopyCode()
    {
        OOBMenuAudio.Click();
        if (!string.IsNullOrEmpty(_hostCode))
            GUIUtility.systemCopyBuffer = _hostCode;
    }

    private void Show(VisualElement element)
    {
        if (element != null)
            element.style.display = DisplayStyle.Flex;
    }

    private void Hide(VisualElement element)
    {
        if (element != null)
            element.style.display = DisplayStyle.None;
    }

    public void SetIdle()
    {
        _hostCode = "";
        if (_root != null) _root.Q<Button>("coop-back")?.SetEnabled(true);

        Show(_hostBtn);
        Show(_joinBtn);
        Show(_joinCodeField);
        Show(_quitBtn);

        Hide(_startBtn);
        Hide(_leaveBtn);
        Hide(_copyBtn);

        if (_hostBtn != null)
            _hostBtn.text = "HOST";

        if (_statusLabel != null)
            _statusLabel.text = "Not hosting";
    }

    public void SetHosting(string code)
    {
        _hostCode = code;
        if (_statusLabel != null) _statusLabel.style.top=620;
        _root?.Q<Button>("coop-back")?.SetEnabled(false);

        Show(_hostBtn);
        Show(_startBtn);
        Show(_quitBtn);
        Show(_copyBtn);

        Hide(_joinBtn);
        Hide(_joinCodeField);
        Hide(_leaveBtn);

        if (_hostBtn != null)
            _hostBtn.text = "LEAVE";

        if (_statusLabel != null)
            _statusLabel.text = "Code: " + code;

        SetStartInteractable(false);
    }

    public void SetClient()
    {
        _root?.Q<Button>("coop-back")?.SetEnabled(false);
        Show(_leaveBtn);
        Show(_quitBtn);

        Hide(_hostBtn);
        Hide(_joinBtn);
        Hide(_joinCodeField);
        Hide(_startBtn);
        Hide(_copyBtn);

        if (_statusLabel != null)
            _statusLabel.text = "Connected to host";
    }

    public void SetStartInteractable(bool enabled)
    {
        if (_startBtn != null)
            _startBtn.SetEnabled(enabled);
    }

    public void SetStatus(string message)
    {
        if (_statusLabel != null)
            _statusLabel.text = message;
    }
}
