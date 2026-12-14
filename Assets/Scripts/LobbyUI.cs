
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
        HostClicked?.Invoke();
    }

    private void OnJoin()
    {
        JoinClicked?.Invoke();
    }

    private void OnStart()
    {
        StartClicked?.Invoke();
    }

    private void OnLeave()
    {
        LeaveClicked?.Invoke();
    }

    private void OnQuit()
    {
        QuitClicked?.Invoke();
    }

    private void CopyCode()
    {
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
