using UnityEngine;

public static class GameAudio
{
    public enum Channel { Main, Sfx, Music }
    private static AudioSource music, effects;
    private static AudioClip click, shot;
    private static float nextPreview;

    public static void Initialize(AudioClip loop, AudioClip buttonSound, AudioClip weaponSound)
    {
        if (music)
        {
            if (loop && music.clip != loop)
            {
                music.clip = loop;
                music.Play();
            }
            return;
        }
        var root = new GameObject("Game Audio");
        Object.DontDestroyOnLoad(root);
        music = root.AddComponent<AudioSource>();
        effects = root.AddComponent<AudioSource>();
        music.loop = true;
        music.clip = loop;
        click = buttonSound;
        shot = weaponSound;
        nextPreview = 0f;
        AudioListener.volume = GetVolume(Channel.Main) / 100f;
        effects.volume = GetVolume(Channel.Sfx) / 100f;
        music.volume = GetVolume(Channel.Music) / 100f;
        if (loop) music.Play();
    }

    public static int GetVolume(Channel channel) =>
        PlayerPrefs.GetInt("Audio." + channel, channel == Channel.Music ? 50 : 80);

    public static void SetVolume(Channel channel, float percent)
    {
        int level = Mathf.Clamp(Mathf.RoundToInt(percent), 0, 100);
        PlayerPrefs.SetInt("Audio." + channel, level);
        float gain = level / 100f;
        switch (channel)
        {
            case Channel.Main: AudioListener.volume = gain; break;
            case Channel.Music: music.volume = gain; break;
            case Channel.Sfx:
                effects.volume = gain;
                if (Time.unscaledTime >= nextPreview)
                {
                    Click();
                    nextPreview = Time.unscaledTime + 0.12f;
                }
                break;
        }
    }

    public static void Click()
    {
        if (effects) effects.PlayOneShot(click);
    }

    public static float SfxGain => effects ? effects.volume : GetVolume(Channel.Sfx) / 100f;

    public static void Shoot(AudioClip clip)
    {
        if (effects) effects.PlayOneShot(clip ? clip : shot, clip ? 0.65f : 1f);
    }
}
