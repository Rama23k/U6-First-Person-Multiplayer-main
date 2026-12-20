using UnityEngine;
using UnityEngine.Audio;

public class OOBMenuAudio : MonoBehaviour
{
    [SerializeField] private AudioClip clickClip;
    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private AudioMixerGroup musicGroup, sfxGroup;
    private AudioSource click, music;
    private AudioClip generated;
    private static OOBMenuAudio instance;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        click = gameObject.AddComponent<AudioSource>();
        music = gameObject.AddComponent<AudioSource>();
        click.playOnAwake = music.playOnAwake = false;
        click.spatialBlend = music.spatialBlend = 0;
        click.outputAudioMixerGroup = sfxGroup;
        music.outputAudioMixerGroup = musicGroup;
        music.loop = true;
        if (clickClip == null)
        {
            const int rate = 22050;
            float[] data = new float[1323];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate;
                data[i] = 0.22f * Mathf.Sin(2 * Mathf.PI * (1050 * t - 2300 * t * t)) * Mathf.Exp(-75 * t) * Mathf.Min(1, i / 25f);
            }
            generated = AudioClip.Create("OOB Click", data.Length, 1, rate, false);
            generated.SetData(data, 0);
            clickClip = generated;
        }
        GameManager.OnGameStarted += StopMusic;
    }
    private void Start()
    {
        Refresh();
        if (menuMusic != null) { music.clip = menuMusic; music.Play(); }
    }
    private void StopMusic() { if (music != null) music.Stop(); }
    private void OnDestroy()
    {
        GameManager.OnGameStarted -= StopMusic;
        if (instance == this) instance = null;
        if (generated != null) Destroy(generated);
    }
    public static void Click()
    {
        if (instance == null) new GameObject("OOB UI Audio").AddComponent<OOBMenuAudio>();
        if (instance != null && instance.click != null)
        { Refresh(); instance.click.PlayOneShot(instance.clickClip); }
    }
    public static void Refresh()
    {
        if (instance == null || instance.click == null) return;
        var a = instance;
        bool musicMixed = a.mixer != null && a.mixer.SetFloat("MusicVolume", Db(GameSettings.MusicVolume));
        bool sfxMixed = a.mixer != null && a.mixer.SetFloat("SFXVolume", Db(GameSettings.SFXVolume));
        a.click.volume = sfxMixed && a.sfxGroup != null ? 1 : GameSettings.SFXVolume;
        a.music.volume = musicMixed && a.musicGroup != null ? 1 : GameSettings.MusicVolume;
    }
    private static float Db(float v) => v <= 0.0001f ? -80 : 20 * Mathf.Log10(v);
}
