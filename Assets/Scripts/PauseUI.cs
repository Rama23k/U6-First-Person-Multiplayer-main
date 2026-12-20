using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Vivox;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

using Cursor = UnityEngine.Cursor;

[RequireComponent(typeof(UIDocument))]
public class PauseUI : MonoBehaviour
{
    public static bool IsPaused { get; private set; }
    public static PauseUI Instance { get; private set; }
    private VisualElement root;
    private string screen;
    private bool playing, dead, won, leaving;
    private float checkpointUntil;
    private ObjectiveUI objectives;
    private void Awake() { Instance=this; IsPaused=false; }
    private void Start()
    {
        root=GetComponent<UIDocument>().rootVisualElement;
        objectives=new ObjectiveUI(root);
        OOBViews.SetupSettings(root);
        OOBViews.Bind(root,"resume-btn",Resume);
        OOBViews.Bind(root,"pause-settings-btn",()=>{OOBViews.RefreshSettings(root); Show("settings-screen");});
        OOBViews.Bind(root,"pause-info-btn",()=>Show("info-screen"));
        OOBViews.Bind(root,"settings-back",Back);
        OOBViews.Bind(root,"info-back",Back);
        OOBViews.Bind(root,"advanced-btn",()=>{OOBViews.Advanced(root);Show("advanced-screen");});
        OOBViews.Bind(root,"advanced-back",()=>{GameSettings.Save();Show("settings-screen");});
        OOBViews.Bind(root,"voice-btn",()=>{RefreshPlayers();Show("voice-screen");});
        OOBViews.Bind(root,"voice-back",Back);
        OOBViews.Bind(root,"pause-leave-btn",()=>Leave(false));
        OOBViews.Bind(root,"failed-menu-btn",()=>Leave(false));
        OOBViews.Bind(root,"success-menu-btn",()=>Leave(false));
        OOBViews.Bind(root,"play-again-btn",()=>Leave(true));
        OOBViews.Bind(root,"retry-btn",()=>HealthUI.Instance?.RequestRespawn());
        Show(null);
        GameManager.OnGameStarted += Started;
        GameManager.OnGameWon += Won;
        if (GameManager.Instance != null)
        {
            if (GameManager.Instance.CurrentState.Value==GameState.Playing) Started();
            if (GameManager.Instance.CurrentState.Value==GameState.Won) Won();
        }
        if(dead && !won) Show("failed-screen");
    }
    private void OnDestroy()
    {
        if(Instance==this){ Instance=null;IsPaused=false; }
        GameManager.OnGameStarted-=Started; GameManager.OnGameWon-=Won;
        try { VivoxService.Instance.ParticipantAddedToChannel-=ParticipantChanged; VivoxService.Instance.ParticipantRemovedFromChannel-=ParticipantChanged; } catch {}
    }
    private void Started()
    {
        playing=true;

        // Start() hides the HUD while in the lobby. Restore the aiming
        // reticle when gameplay begins, unless another screen owns the HUD.
        if(root!=null && screen==null && !dead && !won && !leaving && !IsPaused)
            OOBViews.Show(root.Q("crosshair"), true);

        GameSettings.ApplyVoice();
        try
        {
            VivoxService.Instance.ParticipantAddedToChannel-=ParticipantChanged;
            VivoxService.Instance.ParticipantRemovedFromChannel-=ParticipantChanged;
            VivoxService.Instance.ParticipantAddedToChannel+=ParticipantChanged;
            VivoxService.Instance.ParticipantRemovedFromChannel+=ParticipantChanged;
        } catch {}
    }
    private void ParticipantChanged(VivoxParticipant p){if(screen=="voice-screen")RefreshPlayers();}
    private void Show(string next)
    {
        screen=next;
        if(root==null)return;
        foreach(var n in new[]{"pause-panel","settings-screen","info-screen","advanced-screen","voice-screen","failed-screen","success-screen","objectives-screen"})
            OOBViews.Show(root.Q(n),n==next);
        OOBViews.Show(root.Q("crosshair"), next==null && playing);
    }
    private void CursorForMenu(bool open)
    {
        IsPaused=open;
        Cursor.lockState=open?CursorLockMode.None:CursorLockMode.Locked;
        Cursor.visible=open;
    }
    private void Update()
    {
        if(checkpointUntil>0 && Time.unscaledTime>=checkpointUntil)
        { checkpointUntil=0; if(root!=null) OOBViews.Show(root.Q("checkpoint-label"),false); }
        if(!playing || dead || won || leaving || Keyboard.current==null) return;

        var keyboard=Keyboard.current;
        if(screen=="objectives-screen")
        {
            if(keyboard.tabKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)
                Resume();
            else
                objectives?.Refresh();
            return;
        }
        if(keyboard.tabKey.wasPressedThisFrame && screen==null && !IsPaused &&
            Cursor.lockState==CursorLockMode.Locked && !ArrowCodePuzzle.IsSolving &&
            GameManager.Instance!=null && GameManager.Instance.IsSpawned &&
            GameManager.Instance.CurrentState.Value==GameState.Playing &&
            objectives!=null && objectives.IsReady)
        {
            objectives.Refresh(true);
            CursorForMenu(true);
            Show("objectives-screen");
            return;
        }
        if(!keyboard.escapeKey.wasPressedThisFrame) return;
        if(screen=="advanced-screen"){GameSettings.Save();Show("settings-screen");}
        else if(screen!=null && screen!="pause-panel")Back();
        else if(IsPaused)Resume();
        else {CursorForMenu(true);Show("pause-panel");}
    }
    private void Resume(){if(dead||won||leaving)return;GameSettings.Save();Show(null);CursorForMenu(false);}
    private void Back(){GameSettings.Save();Show("pause-panel");}
    public void Defeat(bool show)
    {
        dead=show;
        if(won)return;
        if(show){CursorForMenu(true);Show("failed-screen");}
        else {Show(null); if(playing)CursorForMenu(false);}
    }
    private void Won()
    {
        won=true;playing=false;CursorForMenu(true);Show("success-screen");
        HealthUI.Instance?.HideHud();
        var local=NetworkManager.Singleton != null ? NetworkManager.Singleton.LocalClient?.PlayerObject : null;
        if(local!=null){var input=local.GetComponent<PlayerInput>(); if(input!=null)input.enabled=false;}
    }
    public void Checkpoint(int order)
    {
        if(root==null||!playing||dead||won)return;
        var l=root.Q<Label>("checkpoint-label");if(l==null)return;
        l.text="Checkpoint "+order+" saved";OOBViews.Show(l,true);checkpointUntil=Time.unscaledTime+3;
    }
    private void RefreshPlayers()
    {
        var list=root?.Q<ScrollView>("player-list");if(list==null)return;list.Clear();
        try
        {
            foreach(var channel in VivoxService.Instance.ActiveChannels)
                foreach(var p in channel.Value)
                {
                    if(p.IsSelf)continue;
                    var row=new VisualElement();row.AddToClassList("oob-row");row.Add(new Label(p.DisplayName));
                    var b=new Button{ text=p.IsMuted?"Unmute":"Mute" };b.AddToClassList("oob-btn");b.AddToClassList("oob-small");
                    b.clicked+=()=>{OOBMenuAudio.Click();if(p.IsMuted)p.UnmutePlayerLocally();else p.MutePlayerLocally();b.text=p.IsMuted?"Unmute":"Mute";};
                    row.Add(b);list.Add(row);
                }
        }catch(Exception e){Debug.LogWarning(e.Message);}
        if(list.childCount==0)list.Add(new Label("No other players in voice"));
    }
    private async void Leave(bool newSession)
    {
        if(leaving)return;leaving=true;GameSettings.Save();CursorForMenu(true);
        try
        {
            var relay=FindFirstObjectByType<RelayManager>();
            if(relay!=null)await relay.LeaveAsync();
            var nm=NetworkManager.Singleton;
            if(nm!=null && nm.IsListening && !nm.ShutdownInProgress)nm.Shutdown();
            float start=Time.realtimeSinceStartup;
            while(nm!=null && (nm.IsListening||nm.ShutdownInProgress))
            {
                if(Time.realtimeSinceStartup-start>10f)throw new Exception("Network shutdown timed out.");
                await Task.Yield();
            }
            LobbyUI.OpenCoopNext=newSession;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        catch(Exception e){Debug.LogError(e);leaving=false;}
    }
}