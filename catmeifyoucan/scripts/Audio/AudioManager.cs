using Godot;

/// <summary>
/// Gestionnaire central des musiques et effets sonores.
/// script modifié par l'intelligence artifielle, classe provenant des notes de cours
/// @author Micaela Gabrielle Ayang Tetang
/// </summary>
public partial class AudioManager : Node
{
    private const int EffectPoolSize = 8;

    private static readonly StringName MusicBus = "Music";
    private static readonly StringName SfxBus = "SFX";

    public static AudioManager Instance
    {
        get;
        private set;
    } = null!;

    [Export]
    private AudioStreamPlayer _musicPlayer = null!;

    [Export]
    private AudioCue? _initialMusic;

    private AudioPlayerPool _effects = null!;

    public override void _Ready()
    {
        Instance = this;

        ProcessMode = ProcessModeEnum.Always;

        _musicPlayer.Bus = MusicBus;

        _effects = new AudioPlayerPool(
            this,
            SfxBus,
            EffectPoolSize
        );

        PlayMusic(_initialMusic);
    }

    /// <summary>
    /// Joue une musique.
    /// </summary>
    public void PlayMusic(AudioCue? cue)
    {
        if (cue?.Stream is null)
            return;

        _musicPlayer.Stream = cue.Stream;
        _musicPlayer.VolumeDb = cue.VolumeDb;
        _musicPlayer.PitchScale = cue.PitchScale;

        _musicPlayer.Play();
    }

    /// <summary>
    /// Arrête la musique actuelle.
    /// </summary>
    public void StopMusic()
    {
        _musicPlayer.Stop();
    }

    /// <summary>
    /// Joue un effet sonore.
    /// </summary>
    public void PlaySfx(AudioCue? cue)
    {
        _effects.Play(cue);
    }

    /// <summary>
    /// Arrête tous les effets sonores.
    /// </summary>
    public void StopSfx()
    {
        _effects.StopAll();
    }

    /// <summary>
    /// Arrête tous les sons.
    /// </summary>
    public void StopAll()
    {
        StopMusic();
        StopSfx();
    }

    /// <summary>
    /// Modifie le volume général.
    /// </summary>
    public void SetMasterVolume(float volume)
    {
        SetBusVolume("Master", volume);
    }

    /// <summary>
    /// Modifie le volume de la musique.
    /// </summary>
    public void SetMusicVolume(float volume)
    {
        SetBusVolume(MusicBus, volume);
    }

    /// <summary>
    /// Modifie le volume des effets sonores.
    /// </summary>
    public void SetSfxVolume(float volume)
    {
        SetBusVolume(SfxBus, volume);
    }

    private void SetBusVolume(
        StringName bus,
        float volume)
    {
        int index = AudioServer.GetBusIndex(bus);

        if (index == -1)
            return;

        volume = Mathf.Clamp(volume, 0f, 1f);

        AudioServer.SetBusMute(index, volume == 0f);

        AudioServer.SetBusVolumeDb(
            index,
            Mathf.LinearToDb(
                Mathf.Max(volume, 0.0001f)
            )
        );
    }
}