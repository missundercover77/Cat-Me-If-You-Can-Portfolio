using Godot;

/// <summary>
/// Gère un ensemble de lecteurs d'effets sonores.
/// fichier généré par l'intelligence artificielle
/// </summary>
public class AudioPlayerPool
{
    private readonly AudioStreamPlayer[] _players;

    private int _nextPlayer;

    public AudioPlayerPool(
        Node parent,
        StringName bus,
        int poolSize)
    {
        _players = new AudioStreamPlayer[poolSize];

        for (int i = 0; i < poolSize; i++)
        {
            var player = new AudioStreamPlayer
            {
                Bus = bus,
                Name = $"SfxPlayer{i}"
            };

            parent.AddChild(player);

            _players[i] = player;
        }
    }

    /// <summary>
    /// Joue un effet sonore.
    /// </summary>
    public void Play(AudioCue? cue)
    {
        if (cue?.Stream is null)
            return;

        AudioStreamPlayer? player = null;

        foreach (var audioPlayer in _players)
        {
            if (!audioPlayer.Playing)
            {
                player = audioPlayer;
                break;
            }
        }

        // Si tous les lecteurs sont occupés,
        // réutiliser un lecteur existant.
        if (player == null)
        {
            player = _players[_nextPlayer];

            _nextPlayer =
                (_nextPlayer + 1) % _players.Length;

            player.Stop();
        }

        player.Stream = cue.Stream;
        player.VolumeDb = cue.VolumeDb;
        player.PitchScale = cue.PitchScale;

        player.Play();
    }

    /// <summary>
    /// Arrête tous les effets sonores.
    /// </summary>
    public void StopAll()
    {
        foreach (var player in _players)
        {
            player.Stop();
        }
    }
}