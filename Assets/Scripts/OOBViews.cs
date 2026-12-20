using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public static class OOBViews
{
    public static void Show(VisualElement e, bool show)
    { if (e != null) e.style.display = show ? DisplayStyle.Flex : DisplayStyle.None; }
    public static void Bind(VisualElement root, string name, Action action)
    {
        var b = root.Q<Button>(name);
        if (b == null) { Debug.LogWarning("OOB missing button: " + name); return; }
        b.clicked += () => { OOBMenuAudio.Click(); action(); };
    }
    private static void Slider(VisualElement root, string name, float v, Action<float> change)
    {
        var slider = root.Q<Slider>(name);
        if (slider == null) return;
        slider.SetValueWithoutNotify(v);
        slider.RegisterValueChangedCallback(e => change(e.newValue));
    }
    public static void RefreshSettings(VisualElement root)
    {
        root.Q<Slider>("master")?.SetValueWithoutNotify(GameSettings.MasterVolume);
        root.Q<Slider>("music")?.SetValueWithoutNotify(GameSettings.MusicVolume);
        root.Q<Slider>("sfx")?.SetValueWithoutNotify(GameSettings.SFXVolume);
    }
    public static void SetupSettings(VisualElement root)
    {
        Slider(root,"master",GameSettings.MasterVolume,v=>GameSettings.MasterVolume=v);
        Slider(root,"music",GameSettings.MusicVolume,v=>GameSettings.MusicVolume=v);
        Slider(root,"sfx",GameSettings.SFXVolume,v=>GameSettings.SFXVolume=v);
    }
    public static void Advanced(VisualElement root)
    {
        var list = root.Q<ScrollView>("advanced-list");
        if (list == null) return;
        list.Clear();
        AddSlider(list,"Voice volume",0,1,GameSettings.VoiceOutputVolume,v=>GameSettings.VoiceOutputVolume=v);
        AddSlider(list,"Microphone",0,1,GameSettings.MicVolume,v=>GameSettings.MicVolume=v);
        AddToggle(list,"Mute microphone",GameSettings.MicMuted,v=>GameSettings.MicMuted=v);
        AddSlider(list,"Mouse sensitivity",0.1f,3,GameSettings.MouseSensitivity,v=>GameSettings.MouseSensitivity=v);
        AddToggle(list,"Fullscreen",GameSettings.Fullscreen,v=>GameSettings.Fullscreen=v);
        if (QualitySettings.names.Length > 0)
        {
            var q = new DropdownField(new List<string>(QualitySettings.names), Mathf.Clamp(GameSettings.Quality,0,QualitySettings.names.Length-1));
            q.RegisterValueChangedCallback(_=>GameSettings.Quality=q.index);
            Row(list,"Quality",q);
        }
    }
    private static void Row(VisualElement list,string text,VisualElement control)
    {
        var row = new VisualElement(); row.AddToClassList("oob-row");
        row.Add(new Label(text)); control.style.flexGrow=1; row.Add(control); list.Add(row);
    }
    private static void AddSlider(VisualElement list,string label,float min,float max,float v,Action<float> change)
    {
        var s = new Slider(min,max){value=v}; s.RegisterValueChangedCallback(e=>change(e.newValue)); Row(list,label,s);
    }
    private static void AddToggle(VisualElement list,string label,bool v,Action<bool> change)
    {
        var t = new Toggle{value=v}; t.RegisterValueChangedCallback(e=>change(e.newValue)); Row(list,label,t);
    }
}
