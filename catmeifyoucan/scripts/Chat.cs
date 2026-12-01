using Godot;
using System;

public partial class Chat : CharacterBody3D
{
    [Export] private Node ControllerNode = null!;
    private IMouvementController _controller = null!;

    [Export] public float JumpVelocity { get; set; } = 4.5f;

    // AUDIO
    [ExportGroup("Audio")]
    [Export] private AudioCue? _meowSound;
    [Export] private float _meowIntervalMin = 5f;
    [Export] private float _meowIntervalMax = 12f;

    private double _meowTimer;

    /// <summary>Chat figé (avant le départ, fin de manche...).</summary>
    public bool Gele { get; set; }

    private readonly float _gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();
    private double _pauseRestante;

    public override void _Ready()
    {
        _controller = (IMouvementController)ControllerNode;

        // En réseau, seul le serveur fait réfléchir le chat ;
        // les clients reçoivent sa position.
        SetPhysicsProcess(IsMultiplayerAuthority());

        // AUDIO
        _meowTimer = GD.RandRange(_meowIntervalMin, _meowIntervalMax);
    }

    /// <summary>Immobilise le chat un moment (ex. : il savoure sa prise).</summary>
    public void Pause(double secondes) =>
        _pauseRestante = Math.Max(_pauseRestante, secondes);

    public override void _PhysicsProcess(double delta)
    {
        _pauseRestante -= delta;
        bool immobile = Gele || _pauseRestante > 0;

        Vector3 direction = immobile
            ? Vector3.Zero
            : _controller.GetDirection(this, delta);

        Vector3 velocity = Velocity;

        if (!IsOnFloor())
        {
            velocity.Y -= _gravity * (float)delta;
        }

        velocity.X = direction.X * _controller.Speed;
        velocity.Z = direction.Z * _controller.Speed;

        if (!immobile && _controller.IsJumpRequested() && IsOnFloor())
        {
            velocity.Y = JumpVelocity;
        }

        Velocity = velocity;
        MoveAndSlide();

        // AUDIO
        if (!immobile)
        {
            GererMiaulement(delta);
        }
    }

    /// <summary>
    /// Joue un miaulement à intervalles aléatoires.
    /// </summary>
    private void GererMiaulement(double delta)
    {
        _meowTimer -= delta;

        if (_meowTimer <= 0)
        {
            if (Multiplayer.HasMultiplayerPeer())
            {
                Rpc(MethodName.JouerMiaulement);
            }
            else
            {
                JouerMiaulement();
            }

            _meowTimer = GD.RandRange(
                _meowIntervalMin,
                _meowIntervalMax
            );
        }
    }

    /// <summary>
    /// Joue le miaulement chez tous les joueurs.
    /// </summary>
    [Rpc(
        MultiplayerApi.RpcMode.Authority,
        CallLocal = true,
        TransferMode = MultiplayerPeer.TransferModeEnum.Unreliable
    )]
    private void JouerMiaulement()
    {
        AudioManager.Instance?.PlaySfx(_meowSound);
    }
}