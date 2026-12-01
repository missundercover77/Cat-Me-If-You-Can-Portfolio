using Godot;

/// <summary>
/// Représente une ressource audio configurable.
/// </summary>
[GlobalClass]
public partial class AudioCue : Resource
{
    [Export]
    public AudioStream? Stream { get; set; }

    [Export(PropertyHint.Range, "-40,6,0.5")]
    public float VolumeDb { get; set; } = 0f;

    [Export(PropertyHint.Range, "0.5,2,0.05")]
    public float PitchScale { get; set; } = 1f;
}